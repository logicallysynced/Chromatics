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
        private NanoleafOriginalState _original;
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
        private long _lastWatchdogMs;

        public NanoleafUpdateQueue(DeviceUpdateLoop loop, NanoleafClientDefinition def, IReadOnlyList<int> panelOrder, IReadOnlyCollection<int> livePanelIds, Func<UdpClient> udpFactory = null)
            : base(loop)
        {
            _def = def;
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

        // Capture device-owned state, then enter streaming mode. A
        // persisted-disabled device gets its state captured for a later
        // enable but is otherwise left alone: no power-on AND no streaming
        // handshake, because entering extControl stops whatever scene the
        // controller is showing - exactly the "never touch it" contract the
        // Mapping-tab disable promises.
        public async Task CaptureAndStartAsync(bool turnOnIfOff = true, CancellationToken ct = default)
        {
            NanoleafState state = null;
            for (int attempt = 0; attempt < 3 && state == null; attempt++)
            {
                state = await _rest.GetStateAsync(ct).ConfigureAwait(false);
                if (state == null && attempt < 2) await Task.Delay(300 * (attempt + 1), ct).ConfigureAwait(false);
            }

            if (state == null)
            {
                Logger.WriteConsole(LoggerTypes.Devices, $"[Nanoleaf] {_def.Label}: could not read state to capture; restore on close will be skipped.", forwardToSentry: false);
                return;
            }

            _original = new NanoleafOriginalState
            {
                On = state.On,
                Brightness = state.Brightness,
                SelectedEffect = state.SelectedEffect,
            };

            if (!turnOnIfOff) return;

            if (!state.On)
                await _rest.SetOnAsync(true, ct).ConfigureAwait(false);

            await EnterStreamingAsync(ct).ConfigureAwait(false);
        }

        // Re-enable path (Mapping tab): power the controller on and
        // re-negotiate extControl. Always re-runs the handshake - after a
        // disable the restore re-selected the user's scene, which exits
        // streaming, so a stale _streamEndpoint would mean UDP frames the
        // firmware ignores.
        public async Task EnsureStreamingAsync(CancellationToken ct = default)
        {
            if (IsSilent) return;
            await _rest.SetOnAsync(true, ct).ConfigureAwait(false);
            await EnterStreamingAsync(ct).ConfigureAwait(false);
        }

        private async Task EnterStreamingAsync(CancellationToken ct)
        {
            try
            {
                var info = await _rest.EnableStreamingAsync(ct).ConfigureAwait(false);
                if (info == null)
                {
                    Logger.WriteConsole(LoggerTypes.Devices, $"[Nanoleaf] {_def.Label}: could not enter streaming mode (controller unreachable or refused).", forwardToSentry: false);
                    return;
                }
                if (!IPAddress.TryParse(info.Host, out var addr))
                    addr = _def.Endpoint.Address;

                lock (_lock)
                {
                    _streamEndpoint = new IPEndPoint(addr, info.Port);
                    _udp ??= _udpFactory();
                }

                // Frames from before this went nowhere.
                ResetCache();
                RequestResend();
            }
            catch (Exception ex)
            {
                Logger.WriteConsole(LoggerTypes.Devices, $"[Nanoleaf] {_def.Label}: failed to enter streaming mode ({ex.Message}).", forwardToSentry: false);
            }
        }

        protected override bool Paint(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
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
                _lastFrame = NanoleafStreamProtocol.EncodeFrame(_frameLive);
                udp.Send(_lastFrame, _lastFrame.Length, endpoint);
                _hasLastInput = true;
            }

            CheckStreamNowAndThen();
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
            if (nowMs - _lastWatchdogMs < 30_000 || _watchdogInFlight) return;

            _lastWatchdogMs = nowMs;
            _watchdogInFlight = true;
            _ = WatchdogCheckAsync();
        }

        private async Task WatchdogCheckAsync()
        {
            try
            {
                if (IsSilent) return;
                bool streaming = await _rest.IsStreamingAsync().ConfigureAwait(false);
                if (!streaming && !IsSilent)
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

        // Restore device-owned state on close / disable. Re-selecting the
        // captured scene by name exits extControl; brightness and power are
        // re-asserted with retry, then the power state is verify-repaired
        // (the Hue shape). Two capture shapes can't fully restore: a scene
        // name of "*ExtControl*" means another app owned the panels when we
        // captured (their live stream is unrecoverable), and an empty name
        // has no scene to select back - both fall through to the
        // brightness/power re-assert, which is the best available.
        public async Task RestoreOriginalStateAsync(CancellationToken ct = default)
        {
            if (_original == null) return;
            try
            {
                if (!string.IsNullOrEmpty(_original.SelectedEffect) &&
                    !string.Equals(_original.SelectedEffect, "*ExtControl*", StringComparison.OrdinalIgnoreCase))
                {
                    await _rest.SelectEffectAsync(_original.SelectedEffect, ct).ConfigureAwait(false);
                }

                await Task.Delay(100, ct).ConfigureAwait(false);
                await _rest.SetBrightnessAsync(_original.Brightness, ct).ConfigureAwait(false);

                await Task.Delay(100, ct).ConfigureAwait(false);
                await _rest.SetOnAsync(_original.On, ct).ConfigureAwait(false);

                // Verify + repair: re-assert power if the controller
                // acknowledged without applying.
                await Task.Delay(250, ct).ConfigureAwait(false);
                var live = await _rest.GetOnAsync(ct).ConfigureAwait(false);
                if (live != null && live != _original.On)
                    await _rest.SetOnAsync(_original.On, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Logger.WriteConsole(LoggerTypes.Devices, $"[Nanoleaf] {_def.Label}: failed to restore original state ({ex.Message}).", forwardToSentry: false);
            }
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
