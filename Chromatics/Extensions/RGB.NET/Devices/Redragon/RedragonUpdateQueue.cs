using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.Redragon.Protocol;
using HidSharp;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.Threading;
using Color = RGB.NET.Core.Color;

namespace Chromatics.Extensions.RGB.NET.Devices.Redragon
{
    // Single-zone HID-feature-report update queue. All Redragon mice on
    // the OpenRGB protocol family expose exactly one addressable colour,
    // so the queue is simpler than Alienware's per-key path: no dirty
    // index list, no chunked packet packing — just a one-LED diff against
    // the last frame.
    //
    // Per dirty frame we send two HID feature reports:
    //   1. address-write to 0x0449 with [R, G, B]
    //   2. apply (commit)
    //
    // The firmware accepts sustained 30Hz over these two-report frames
    // without dropping. Going faster than that has been seen to cause the
    // firmware to fall back to a stored mode after a few seconds in
    // OpenRGB's own testing.
    public class RedragonUpdateQueue : OwnUpdateQueue
    {
        #region Properties & Fields

        private readonly RedragonClientDefinition _def;
        private readonly HidStream _stream;
        private readonly Lock _lock = new();
        private bool _initialized;

        // Pre-allocated staging buffer for HID feature reports. HidSharp's
        // SetFeature requires a byte[]; we copy the stackalloc span into this
        // buffer instead of allocating a new array on every write.
        private readonly byte[] _featureReportBuffer = new byte[RedragonMouseProtocol.ReportLength];

        // Last frame's RGB triplet. Used to skip the two-report HID write
        // when nothing changed since the previous tick.
        private byte _lastR = 0xFF;
        private byte _lastG = 0xFF;
        private byte _lastB = 0xFF;
        private bool _haveLastColor;

        #endregion

        #region Constructors

        public RedragonUpdateQueue(DeviceUpdateLoop loop, RedragonClientDefinition def, HidStream stream)
            : base(loop)
        {
            _def = def;
            _stream = stream;
        }

        #endregion

        #region Lifecycle

        protected override void ResetCache()
        {
            lock (_lock)
            {
                _haveLastColor = false;
                _initialized = false;
            }
        }

        #endregion

        #region Update

        protected override bool Paint(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            lock (_lock)
            {
                if (IsSilent) return true;
                // Pick the first matching LED's colour. Single-zone
                // hardware — Chromatics paints LedId.Mouse1 (or whatever
                // the device exposes), the firmware shows that one
                // colour everywhere.
                Color? source = null;
                foreach (var (_, color) in changed)
                {
                    source = color;
                    break;
                }
                if (source == null) return true;

                ToRgb255(source.Value, out byte r, out byte g, out byte b);

                if (!_initialized)
                {
                    EnsureInitialized();
                    // Force a write through after init even if the
                    // colour matches what we'd diff against, so the
                    // first frame paints reliably.
                    _haveLastColor = false;
                }

                if (_haveLastColor && r == _lastR && g == _lastG && b == _lastB)
                    return true;

                if (!SendColorFrame(r, g, b))
                    return false;

                _lastR = r; _lastG = g; _lastB = b;
                _haveLastColor = true;
                return true;
            }
        }

        #endregion

        #region HID I/O

        // Pin the mouse to profile 0 + Static mode once. Without the mode
        // write the firmware can stay on a hardware-driven animation
        // (wave, rainbow) and our per-frame colour writes get visibly
        // overridden by the animation loop.
        private void EnsureInitialized()
        {
            Span<byte> buf = stackalloc byte[RedragonMouseProtocol.ReportLength];

            RedragonMouseProtocol.BuildSetProfile(buf, 0);
            if (!SendFeatureReport(buf)) return;
            RedragonMouseProtocol.BuildApply(buf);
            if (!SendFeatureReport(buf)) return;

            RedragonMouseProtocol.BuildSetMode(buf, RedragonMouseProtocol.Mode_Static);
            if (!SendFeatureReport(buf)) return;
            RedragonMouseProtocol.BuildApply(buf);
            if (!SendFeatureReport(buf)) return;

            _initialized = true;
        }

        private bool SendColorFrame(byte r, byte g, byte b)
        {
            Span<byte> buf = stackalloc byte[RedragonMouseProtocol.ReportLength];
            RedragonMouseProtocol.BuildSetColor(buf, r, g, b);
            if (!SendFeatureReport(buf)) return false;
            RedragonMouseProtocol.BuildApply(buf);
            return SendFeatureReport(buf);
        }

        // HidSharp's SetFeature wants a byte[]. Copy into _featureReportBuffer
        // to avoid a heap allocation on every write.
        // Returns false on any I/O failure so the caller can short-circuit
        // the rest of the frame.
        private bool SendFeatureReport(ReadOnlySpan<byte> buf)
        {
            buf.CopyTo(_featureReportBuffer);
            try
            {
                _stream.SetFeature(_featureReportBuffer);
                return true;
            }
            catch (System.IO.IOException ex)
            {
                Logger.WriteVerbose($"[Redragon] {_def.Product}: HID write failed ({ex.Message}).");
                LoseConnection();
                return false;
            }
            catch (ObjectDisposedException)
            {
                LoseConnection();
                return false;
            }
        }

        #endregion

    }
}
