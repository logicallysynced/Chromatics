using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.Nanoleaf.Protocol;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Color = RGB.NET.Core.Color;

namespace Chromatics.Extensions.RGB.NET.Devices.Nanoleaf
{
    // Per-controller update queue. Streams extControl v2 frames over UDP,
    // captures/restores device-owned state via REST, and self-heals the
    // streaming session with a periodic watchdog. Structured after
    // LifxUpdateQueue: fire-and-forget data plane, retrying control plane,
    // and the shared pause and shutdown gates.
    public class NanoleafUpdateQueue : OwnUpdateQueue
    {
        private readonly NanoleafClientDefinition _def;
        private readonly NanoleafRestClient _rest;
        private readonly Func<UdpClient> _udpFactory;
        // Slot table: index n -> panelId at LedId.Custom(n+1). May contain
        // tombstones (panels that were removed from the wall) - those slots
        // keep their LedId reserved but are skipped when building frames.
        private readonly IReadOnlyList<int> _panelOrder;
        private readonly bool[] _slotLive;

        // Guards the _streamEndpoint/_udp handoff between the watchdog's
        // re-entry (thread pool) and Update's per-tick snapshot (trigger
        // thread). Everything else on the hot path is update-thread-only.
        private readonly Lock _lock = new();
        private volatile bool _watchdogInFlight;

        private UdpClient _udp;
        private IPEndPoint _streamEndpoint;
        private readonly NanoleafState _original;
        // Hot-path scratch, allocated once: Update runs at up to 20Hz per
        // controller, so per-tick Dictionary/List/byte[] churn adds up.
        // _lastInput doubles as the dirty check; _lastFrame is the encoded
        // buffer the keep-alive resends. _hasLastInput is volatile so
        // ResetCache (UI thread, on re-enable) can force a full send
        // without taking a lock on the update thread's path.
        private readonly Color[] _colors;
        private readonly (int panelId, byte r, byte g, byte b)[] _lastInput;
        private readonly (int panelId, byte r, byte g, byte b)[] _frameLive;
        private volatile bool _hasLastInput;
        private byte[] _lastFrame;
        private long _lastWatchdogMs = Environment.TickCount64;
        private volatile bool _checkNow;

        /// <summary>How often to ask the controller whether it still takes frames.</summary>
        public TimeSpan CheckEvery { get; init; } = TimeSpan.FromSeconds(30);

        /// <param name="original">What the panels showed before Chromatics.</param>
        public NanoleafUpdateQueue(DeviceUpdateLoop loop, NanoleafClientDefinition def, NanoleafState original, IReadOnlyList<int> panelOrder, IReadOnlyCollection<int> livePanelIds, Func<UdpClient> udpFactory = null)
            : base(loop)
        {
            _def = def;
            _original = original;
            _panelOrder = panelOrder;
            _rest = new NanoleafRestClient(def.Endpoint.Address.ToString(), def.Endpoint.Port, def.AuthToken);
            _udpFactory = udpFactory ?? (() => new UdpClient(0));

            var live = livePanelIds as ISet<int> ?? new HashSet<int>(livePanelIds);
            _slotLive = new bool[panelOrder.Count];
            int liveCount = 0;
            for (int i = 0; i < panelOrder.Count; i++)
            {
                _slotLive[i] = live.Contains(panelOrder[i]);
                if (_slotLive[i]) liveCount++;
            }

            _colors = new Color[panelOrder.Count];
            _lastInput = new (int, byte, byte, byte)[panelOrder.Count];
            _frameLive = new (int, byte, byte, byte)[liveCount];
        }

        // Drop the dirty cache so the next Update sends a full frame even
        // when the colours match what was on the panels before a disable.
        protected override void ResetCache()
        {
            _hasLastInput = false;
            _lastFrame = null;
        }

        // Putting the panels back leaves streaming mode, and until they enter it
        // they ignore our frames. It also stops the scene they show, so panels
        // the user disabled never get here.
        protected override async Task SwitchOnAsync()
        {
            await _rest.SetOnAsync(true).ConfigureAwait(false);
            _checkNow = !await EnterStreamingAsync(default).ConfigureAwait(false);
        }

        private async Task<bool> EnterStreamingAsync(CancellationToken ct)
        {
            try
            {
                var info = await _rest.EnableStreamingAsync(ct).ConfigureAwait(false);
                if (info == null)
                {
                    Logger.WriteConsole(LoggerTypes.Devices, $"[Nanoleaf] {_def.Label}: could not enter streaming mode (controller unreachable or refused).", forwardToSentry: false);
                    return false;
                }
                if (!IPAddress.TryParse(info.Host, out var addr))
                    addr = _def.Endpoint.Address;

                lock (_lock)
                {
                    _streamEndpoint = new IPEndPoint(addr, info.Port);
                    _udp ??= _udpFactory();
                }

                // Frames from before this went nowhere.
                Repaint();
                return true;
            }
            catch (Exception ex)
            {
                Logger.WriteConsole(LoggerTypes.Devices, $"[Nanoleaf] {_def.Label}: failed to enter streaming mode ({ex.Message}).", forwardToSentry: false);
                return false;
            }
        }

        protected override bool Paint(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            CheckStreamNowAndThen();
            if (!TryGetStream(out var udp, out var endpoint)) return true;

            // A frame carries every panel, so the others keep their last colour here.
            foreach (var (key, color) in changed)
            {
                int slot = (int)key - (int)LedId.Custom1;
                if (slot >= 0 && slot < _colors.Length) _colors[slot] = color;
            }

            bool isNew = !_hasLastInput;
            int liveIdx = 0;
            for (int i = 0; i < _colors.Length; i++)
            {
                if (!_slotLive[i]) continue;
                ToRgb255(_colors[i], out byte r, out byte g, out byte b);
                var entry = (_panelOrder[i], r, g, b);
                if (_lastInput[i] != entry)
                {
                    isNew = true;
                    _lastInput[i] = entry;
                }
                _frameLive[liveIdx++] = entry;
            }

            if (isNew)
            {
                var frame = NanoleafStreamProtocol.EncodeFrame(_frameLive);
                udp.Send(frame, frame.Length, endpoint);
                _lastFrame = frame;
                _hasLastInput = true;
            }
            return true;
        }

        // The controller drops out of streaming mode when it hears nothing for a while.
        protected override void KeepAlive()
        {
            var frame = _lastFrame;
            if (frame != null && TryGetStream(out var udp, out var endpoint))
            {
                try { udp.Send(frame, frame.Length, endpoint); }
                catch (Exception ex) { Debug.WriteLine($"[Nanoleaf] keep-alive failed: {ex.Message}"); }
            }
            CheckStreamNowAndThen();
        }

        private bool TryGetStream(out UdpClient udp, out IPEndPoint endpoint)
        {
            lock (_lock)
            {
                udp = _udp;
                endpoint = _streamEndpoint;
            }
            return udp != null && endpoint != null;
        }

        private void CheckStreamNowAndThen()
        {
            long nowMs = Environment.TickCount64;
            if (_watchdogInFlight || (!_checkNow && nowMs - _lastWatchdogMs < CheckEvery.TotalMilliseconds)) return;

            _checkNow = false;
            _lastWatchdogMs = nowMs;
            _watchdogInFlight = true;
            _ = WatchdogCheckAsync();
        }

        private async Task WatchdogCheckAsync()
        {
            try
            {
                if (IsSilent) return;
                var streaming = await _rest.IsStreamingAsync().ConfigureAwait(false);
                if (streaming == null)
                {
                    await Task.Delay(CheckEvery / 6).ConfigureAwait(false);
                    streaming = await _rest.IsStreamingAsync().ConfigureAwait(false);
                }
                if (IsSilent) return;

                // The next frame fails, so the provider closes the panels and looks for them again.
                if (streaming == null)
                {
                    LoseConnection();
                    RequestResend();
                }
                else if (streaming == false)
                {
                    Logger.WriteConsole(LoggerTypes.Devices, $"[Nanoleaf] {_def.Label}: streaming stopped (reboot or app conflict); re-entering.", forwardToSentry: false);
                    await EnterStreamingAsync(default).ConfigureAwait(false);
                }
            }
            catch { /* best-effort */ }
            finally
            {
                _watchdogInFlight = false;
            }
        }

        protected override async Task<bool> ShowOriginalAsync()
        {
            try
            {
                await ShowOriginalColoursAsync().ConfigureAwait(false);

                await Task.Delay(100).ConfigureAwait(false);
                if (!IsSilent) return false;
                await _rest.SetBrightnessAsync(_original.Brightness).ConfigureAwait(false);

                await Task.Delay(100).ConfigureAwait(false);
                if (!IsSilent) return false;
                await _rest.SetOnAsync(_original.On).ConfigureAwait(false);

                // A controller can accept this and not act on it.
                await Task.Delay(250).ConfigureAwait(false);
                if (!IsSilent) return false;
                if (await _rest.GetOnAsync().ConfigureAwait(false) is { } isOn && isOn != _original.On)
                    await _rest.SetOnAsync(_original.On).ConfigureAwait(false);
                return true;
            }
            catch (Exception ex)
            {
                Logger.WriteConsole(LoggerTypes.Devices, $"[Nanoleaf] {_def.Label}: failed to restore original state ({ex.Message}).", forwardToSentry: false);
                return false;
            }
        }

        // Either one ends streaming mode. A name between stars is no scene, and
        // the controller refuses to select it. "*ExtControl*" means that another
        // app was painting, and only that app can do so again.
        private async Task ShowOriginalColoursAsync()
        {
            var effect = _original.SelectedEffect ?? "";
            if (effect.Equals("*ExtControl*", StringComparison.OrdinalIgnoreCase)) return;

            if (effect.Length > 0 && effect[0] != '*') await _rest.SelectEffectAsync(effect).ConfigureAwait(false);
            else if (_original.ColorMode == "ct") await _rest.SetColorTemperatureAsync(_original.ColorTemperature).ConfigureAwait(false);
            else await _rest.SetColorAsync(_original.Hue, _original.Saturation).ConfigureAwait(false);
        }

        public void CloseStream()
        {
            lock (_lock)
            {
                try { _udp?.Close(); } catch { }
                try { _udp?.Dispose(); } catch { }
                _udp = null;
                _streamEndpoint = null;
            }
        }
    }
}
