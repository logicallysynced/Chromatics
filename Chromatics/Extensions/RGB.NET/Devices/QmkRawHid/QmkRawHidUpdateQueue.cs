using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.QmkRawHid.Protocol;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Color = RGB.NET.Core.Color;

namespace Chromatics.Extensions.RGB.NET.Devices.QmkRawHid
{
    /// <summary>
    /// Sends colours to one keyboard and puts its own lighting back. Nothing is
    /// saved on the keyboard, so unplugging it also brings its lighting back.
    /// </summary>
    public class QmkRawHidUpdateQueue : OwnUpdateQueue
    {
        private readonly QmkRawHidClientDefinition _def;
        private readonly QmkRawHidLink _link;

        // Every exchange with the keyboard happens inside it, so the restore
        // cannot land in the middle of a frame.
        private readonly Lock _lock = new();

        private Lighting? _original;
        private bool _isReady;

        private (byte Hue, byte Sat, byte Val)? _sentColor;

        // The colours the keyboard should show, and which packets it still needs.
        private readonly byte[] _leds;
        private readonly bool[] _unsent;
        private readonly int _ledsPerPacket;
        private readonly Dictionary<LedId, int> _indexes;

        internal QmkRawHidUpdateQueue(DeviceUpdateLoop loop, QmkRawHidClientDefinition def, QmkRawHidLink link)
            : base(loop)
        {
            _def = def;
            _link = link;
            _ledsPerPacket = Math.Max(1, OpenRgbQmkProtocol.MaxLedsPerSetLeds(link.PayloadBytes));
            _indexes = def.Layout.ToDictionary(led => led.PreferredLedId, led => led.FirmwareIndex);
            _leds = new byte[def.LedCount * 3];
            _unsent = new bool[(def.LedCount + _ledsPerPacket - 1) / _ledsPerPacket];
        }

        /// <summary>Effect, speed and colour as the firmware stores them.</summary>
        private readonly record struct Lighting(byte Mode, byte Speed, byte Hue, byte Sat, byte Val);

        private bool IsPerKey => _def.Protocol == QmkRawHidProtocolMode.OpenRgbQmk;

        /// <summary>Gives the keyboard the effect it had before Chromatics.</summary>
        public Task RestoreAsync() => Task.Run(() =>
        {
            lock (_lock)
            {
                // Turned on again before this ran, so Chromatics is painting.
                if (!IsSilent || _original is not { } original) return;

                if (IsPerKey) SetMode(original);
                else
                {
                    // The effect goes last. 0 turns the lighting off, and then the rest is ignored.
                    _link.Send(payload => ViaProtocol.BuildSetRgbMatrixSpeed(payload, original.Speed));
                    _link.Send(payload => ViaProtocol.BuildSetRgbMatrixColor(payload, original.Hue, original.Sat));
                    _link.Send(payload => ViaProtocol.BuildSetRgbMatrixBrightness(payload, original.Val));
                    _link.Send(payload => ViaProtocol.BuildSetRgbMatrixEffect(payload, original.Mode));
                }

                // The user can change the effect before Chromatics takes over again.
                _original = null;
            }
        });

        protected override void ResetCache()
        {
            lock (_lock)
            {
                _isReady = false;
                _sentColor = null;
            }
        }

        protected override bool Paint(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            lock (_lock)
            {
                if (IsSilent) return true;

                try
                {
                    if (!_isReady) TakeOver();
                    if (IsPerKey) PaintKeys(changed);
                    else PaintWhole(changed[0].Color);
                    return true;
                }
                catch (Exception ex) when (ex is IOException or ObjectDisposedException or TimeoutException)
                {
                    Logger.WriteVerbose($"[QMK] {_def.Product}: write failed ({ex.Message}).");
                    if (ex is not TimeoutException) LoseConnection();
                    return false;
                }
            }
        }

        private void TakeOver()
        {
            try { _original ??= ReadLighting(); }
            catch (TimeoutException) { /* said below */ }
            if (_original == null)
                Logger.WriteConsole(LoggerTypes.Devices,
                    $"[QMK] {_def.Product} did not say which effect it shows. It keeps its last Chromatics colours until you unplug it or change its effect.", forwardToSentry: false);

            if (IsPerKey)
            {
                TurnOnDirectMode();

                // The firmware remembers the colours of the last session, also for keys that start black.
                Array.Fill(_unsent, true);
            }
            _isReady = true;
        }

        private Lighting? ReadLighting()
        {
            if (IsPerKey)
            {
                var reply = _link.Ask(1, OpenRgbQmkProtocol.BuildGetModeInfo);
                return new Lighting(Mode: reply[1], Speed: reply[2], Hue: reply[3], Sat: reply[4], Val: reply[5]);
            }

            if (Read(ViaProtocol.ValueId_RgbMatrixEffect) is { } mode
                && Read(ViaProtocol.ValueId_RgbMatrixEffectSpeed) is { } speed
                && Read(ViaProtocol.ValueId_RgbMatrixColor) is { } color
                && Read(ViaProtocol.ValueId_RgbMatrixBrightness) is { } brightness)
                return new Lighting(mode.First, speed.First, color.First, color.Second, brightness.First);
            return null;

            (byte First, byte Second)? Read(byte valueId)
            {
                var reply = _link.Ask(3, payload => ViaProtocol.BuildGetRgbMatrixValue(payload, valueId));
                return reply.IsEmpty ? null : (reply[3], reply[4]);
            }
        }

        // Keys painted from a PC only show while the firmware runs the effect
        // made for it. OpenRGB expects that at 1. Some builds add it at the end.
        private void TurnOnDirectMode()
        {
            if (TryDirectMode(1)) return;

            byte last = 0;
            try
            {
                foreach (var mode in _link.Ask(1, OpenRgbQmkProtocol.BuildGetEnabledModes)[1..^1])
                {
                    if (mode == 0) break;
                    last = Math.Max(last, mode);
                }
            }
            catch (TimeoutException) { /* said below */ }
            if (last > 0 && TryDirectMode((byte)(last + 1))) return;

            Logger.WriteConsole(LoggerTypes.Devices,
                $"[QMK] {_def.Product} refused the OpenRGB direct effect, so its own effect hides the Chromatics colours. " +
                "Press the RGB mode key on the keyboard until the keys follow Chromatics.", forwardToSentry: false);

            bool TryDirectMode(byte mode)
            {
                try { return SetMode(new Lighting(mode, 0, 0, 0, 255)); }
                catch (TimeoutException) { return false; }
            }
        }

        // The answer is always read, or the next question would find it first.
        private bool SetMode(Lighting lighting)
        {
            var reply = _link.Ask(1, payload => OpenRgbQmkProtocol.BuildSetMode(payload,
                hue: lighting.Hue, sat: lighting.Sat, val: lighting.Val, mode: lighting.Mode, speed: lighting.Speed, save: false));
            return reply[^2] == OpenRgbQmkProtocol.Response_Success;
        }

        private void PaintWhole(Color color)
        {
            ToHsv255(color, out var hue, out var sat, out var val);
            if (_sentColor == (hue, sat, val)) return;

            _sentColor = null;
            _link.Send(payload => ViaProtocol.BuildSetRgbMatrixEffect(payload, ViaProtocol.Effect_SolidColor));
            _link.Send(payload => ViaProtocol.BuildSetRgbMatrixColor(payload, hue, sat));
            _link.Send(payload => ViaProtocol.BuildSetRgbMatrixBrightness(payload, val));
            _sentColor = (hue, sat, val);
        }

        private void PaintKeys(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            foreach (var (key, color) in changed)
            {
                if (!_indexes.TryGetValue(key, out var index)) continue;

                ToRgb255(color, out var r, out var g, out var b);
                var led = _leds.AsSpan(index * 3, 3);
                if (led[0] == r && led[1] == g && led[2] == b) continue;

                (led[0], led[1], led[2]) = (r, g, b);
                _unsent[index / _ledsPerPacket] = true;
            }

            var isFirst = true;
            for (var packet = 0; packet < _unsent.Length; packet++)
            {
                if (!_unsent[packet]) continue;
                if (IsSilent) return;

                // The firmware loses packets that arrive at once.
                if (!isFirst) Thread.Sleep(1);
                isFirst = false;

                var first = packet * _ledsPerPacket;
                var count = Math.Min(_ledsPerPacket, _def.LedCount - first);
                _link.Send(payload => OpenRgbQmkProtocol.BuildDirectModeSetLeds(payload, (byte)first, (byte)count, _leds.AsSpan(first * 3, count * 3)));
                _unsent[packet] = false;
            }
        }

        private static void ToHsv255(Color rgb, out byte hue, out byte sat, out byte val)
        {
            double r = Math.Clamp(rgb.R, 0.0, 1.0);
            double g = Math.Clamp(rgb.G, 0.0, 1.0);
            double bb = Math.Clamp(rgb.B, 0.0, 1.0);

            double max = Math.Max(r, Math.Max(g, bb));
            double min = Math.Min(r, Math.Min(g, bb));
            double delta = max - min;

            double h = 0;
            if (delta > 0)
            {
                if (max == r)      h = ((g - bb) / delta) % 6;
                else if (max == g) h = ((bb - r) / delta) + 2;
                else               h = ((r - g) / delta) + 4;
                h *= 60;
                if (h < 0) h += 360;
            }

            double s = max == 0 ? 0 : delta / max;
            double v = max;

            hue = (byte)Math.Round((h / 360.0) * 255);
            sat = (byte)Math.Round(s * 255);
            val = (byte)Math.Round(v * 255);
        }
    }
}
