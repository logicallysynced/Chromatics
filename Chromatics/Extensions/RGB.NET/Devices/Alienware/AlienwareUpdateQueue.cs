using Chromatics.Core;
using Chromatics.Extensions.RGB.NET.Devices.Alienware.Protocol;
using Chromatics.Helpers;
using HidSharp;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace Chromatics.Extensions.RGB.NET.Devices.Alienware
{
    /// <summary>
    /// Sends the lights that changed, in the dialect of the device. AlienFX cannot
    /// tell which effect the lights showed before, so none is put back.
    /// </summary>
    public class AlienwareUpdateQueue : OwnUpdateQueue
    {
        private readonly AlienwareClientDefinition _def;
        private readonly HidStream _stream;
        private readonly IHidControl _control;
        private readonly Lock _lock = new();
        private readonly int _featureLength;
        private readonly Dictionary<LedId, int> _indexes = [];

        // The lights under each LED. Wide laptop keys have several.
        private readonly byte[][] _lights;

        // The colours the lights should show, and which of them are not sent yet.
        private readonly byte[] _leds;
        private readonly bool[] _unsent;

        private readonly List<(byte Light, byte R, byte G, byte B)> _dirty = [];
        private readonly Dictionary<uint, List<byte>> _v4ByColor = [];

        /// <param name="control">For zones. Without it their commands go through <paramref name="stream"/>.</param>
        public AlienwareUpdateQueue(DeviceUpdateLoop loop, AlienwareClientDefinition def, HidStream stream, IHidControl control = null)
            : base(loop)
        {
            _def = def;
            _stream = stream;
            _control = control;

            // Windows refuses a feature report that is shorter than the longest one of the interface.
            _featureLength = Math.Max(AlienwarePerKeyV5Protocol.ReportLength, stream.Device.GetMaxFeatureReportLength());

            // The same LEDs as in AlienwareDevice.
            (LedId Id, byte[] Lights)[] leds = def.ApiVersion is AlienwareApiVersion.PerKeyV5 or AlienwareApiVersion.PerKeyV8
                ? [.. AlienwareDefaultKeymap.Build(def).Select(key => (key.LedId, key.Lights))]
                : [.. Enumerable.Range(0, Math.Max(1, def.LightCount)).Select(i => (LedId.Custom1 + i, new[] { (byte)i }))];

            _lights = [.. leds.Select(led => led.Lights)];
            for (var i = 0; i < leds.Length; i++) _indexes[leds[i].Id] = i;
            _leds = new byte[leds.Length * 3];
            _unsent = new bool[leds.Length];
            Array.Fill(_unsent, true);
        }

        // The lights still show what Chromatics or another app painted last, also those that start black.
        protected override void ResetCache()
        {
            lock (_lock) Array.Fill(_unsent, true);
        }

        protected override bool Paint(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            lock (_lock)
            {
                if (IsSilent) return true;

                foreach (var (key, color) in changed)
                {
                    if (!_indexes.TryGetValue(key, out var index)) continue;

                    ToRgb255(color, out var r, out var g, out var b);
                    var led = _leds.AsSpan(index * 3, 3);
                    if (led[0] == r && led[1] == g && led[2] == b) continue;

                    (led[0], led[1], led[2]) = (r, g, b);
                    _unsent[index] = true;
                }

                _dirty.Clear();
                for (var i = 0; i < _unsent.Length; i++)
                    if (_unsent[i])
                        foreach (var light in _lights[i]) _dirty.Add((light, _leds[i * 3], _leds[i * 3 + 1], _leds[i * 3 + 2]));
                if (_dirty.Count == 0) return true;

                try
                {
                    switch (_def.ApiVersion)
                    {
                        case AlienwareApiVersion.PerKeyV5: SendV5Frame(_dirty); break;
                        case AlienwareApiVersion.PerKeyV8: SendV8Frame(_dirty); break;
                        case AlienwareApiVersion.ZoneV4: SendV4Frame(_dirty); break;
                    }
                }
                catch (Exception ex) when (ex is IOException or ObjectDisposedException or TimeoutException)
                {
                    Logger.WriteVerbose($"[Alienware] {_def.Product}: write failed ({ex.Message}).");
                    if (ex is not TimeoutException) LoseConnection();
                    return false;
                }

                Array.Clear(_unsent);
                return true;
            }
        }

        private void SendV5Frame(List<(byte, byte, byte, byte)> dirty)
        {
            var buffer = new byte[_featureLength];

            AlienwarePerKeyV5Protocol.BuildReset(buffer);
            _stream.SetFeature(buffer);

            // alienfx-tools reads the status after every reset. What it says does not matter.
            AlienwarePerKeyV5Protocol.BuildStatus(buffer);
            _stream.SetFeature(buffer);
            Array.Clear(buffer);
            buffer[0] = AlienwarePerKeyV5Protocol.ReportId;
            try { _stream.GetFeature(buffer); }
            catch (Exception ex) when (ex is IOException or TimeoutException) { System.Diagnostics.Debug.WriteLine($"[Alienware] no status: {ex.Message}"); }

            var lights = CollectionsMarshal.AsSpan(dirty);
            for (var start = 0; start < lights.Length; start += AlienwarePerKeyV5Protocol.MaxLightsPerReport)
            {
                AlienwarePerKeyV5Protocol.BuildColorSet(buffer, lights.Slice(start, Math.Min(AlienwarePerKeyV5Protocol.MaxLightsPerReport, lights.Length - start)));
                _stream.SetFeature(buffer);
            }

            // Without the loop marker the firmware drops the frame.
            AlienwarePerKeyV5Protocol.BuildLoop(buffer);
            _stream.SetFeature(buffer);
            AlienwarePerKeyV5Protocol.BuildUpdate(buffer);
            _stream.SetFeature(buffer);
        }

        private void SendV8Frame(List<(byte, byte, byte, byte)> dirty)
        {
            var buffer = new byte[_def.ReportLength > 0 ? _def.ReportLength : AlienwarePerKeyV8Protocol.ReportLength];

            // alienfx-tools waits before and after it says how many lights follow.
            Thread.Sleep(4);
            AlienwarePerKeyV8Protocol.BuildAnnounceBatch(buffer, (byte)dirty.Count);
            _stream.SetFeature(buffer);
            Thread.Sleep(6);

            byte packet = 1;
            var lights = CollectionsMarshal.AsSpan(dirty);
            for (var start = 0; start < lights.Length; start += AlienwarePerKeyV8Protocol.MaxLightsPerPacket)
            {
                AlienwarePerKeyV8Protocol.BuildDataPacket(buffer, packet++, lights.Slice(start, Math.Min(AlienwarePerKeyV8Protocol.MaxLightsPerPacket, lights.Length - start)));
                _stream.Write(buffer);
            }
        }

        private void SendV4Frame(List<(byte Light, byte R, byte G, byte B)> dirty)
        {
            // Lights that share a colour go out in one command.
            _v4ByColor.Clear();
            foreach (var (light, r, g, b) in dirty)
            {
                var packed = (uint)((r << 16) | (g << 8) | b);
                if (!_v4ByColor.TryGetValue(packed, out var list)) _v4ByColor[packed] = list = [];
                list.Add(light);
            }

            var buffer = new byte[AlienwareZoneV4Protocol.ReportLength];
            StartV4Sequence(buffer);
            foreach (var (color, lights) in _v4ByColor)
            {
                var ids = CollectionsMarshal.AsSpan(lights);
                for (var start = 0; start < ids.Length; start += AlienwareZoneV4Protocol.MaxLightsPerReport)
                {
                    // alienfx-tools starts a new sequence if a colour needs more than one command.
                    if (start > 0)
                    {
                        AlienwareZoneV4Protocol.BuildCommit(buffer);
                        WriteV4(buffer);
                        StartV4Sequence(buffer);
                    }

                    AlienwareZoneV4Protocol.BuildSetColor(buffer, (byte)(color >> 16), (byte)(color >> 8), (byte)color,
                        ids.Slice(start, Math.Min(AlienwareZoneV4Protocol.MaxLightsPerReport, ids.Length - start)));
                    WriteV4(buffer);
                }
            }

            AlienwareZoneV4Protocol.BuildCommit(buffer);
            WriteV4(buffer);
        }

        // Without a new sequence the colours are added to the last one.
        private void StartV4Sequence(byte[] buffer)
        {
            WaitUntilV4IsReady(buffer);
            AlienwareZoneV4Protocol.BuildReset_Remove(buffer);
            WriteV4(buffer);
            AlienwareZoneV4Protocol.BuildReset_Start(buffer);
            WriteV4(buffer);
        }

        // Commands sent while the hardware is busy are lost.
        private void WaitUntilV4IsReady(byte[] buffer)
        {
            if (_control == null) return;

            for (var start = Environment.TickCount64; ; Thread.Sleep(20))
            {
                Array.Clear(buffer);
                if (!_control.TryGetInputReport(buffer) || buffer[2] != AlienwareZoneV4Protocol.StatusBusy) return;
                if (Environment.TickCount64 - start > 1000) throw new TimeoutException("still busy after a second");
            }
        }

        private void WriteV4(byte[] buffer)
        {
            if (_control != null) _control.SetOutputReport(buffer);
            else _stream.Write(buffer);
        }
    }
}
