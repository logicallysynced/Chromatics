using Chromatics.Core;
using Chromatics.Extensions.RGB.NET.Devices.Alienware.Protocol;
using HidSharp;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.Collections.Generic;
using System.IO;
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
        private readonly Lock _lock = new();
        private readonly Dictionary<LedId, int> _indexes = [];

        // The colours the lights should show, and which of them are not sent yet.
        private readonly byte[] _leds;
        private readonly bool[] _unsent;

        private readonly List<int> _dirty = [];
        private readonly Dictionary<uint, List<byte>> _v4ByColor = [];

        public AlienwareUpdateQueue(DeviceUpdateLoop loop, AlienwareClientDefinition def, HidStream stream)
            : base(loop)
        {
            _def = def;
            _stream = stream;

            var count = Math.Max(1, def.LightCount);
            _leds = new byte[count * 3];
            _unsent = new bool[count];
            Array.Fill(_unsent, true);

            // The same order as in AlienwareDevice.
            var keymap = def.ApiVersion is AlienwareApiVersion.PerKeyV5 or AlienwareApiVersion.PerKeyV8 ? AlienwareDefaultKeymap.BuildAnsi104(count) : null;
            for (var i = 0; i < count; i++) _indexes[keymap?[i].LedId ?? LedId.Custom1 + i] = i;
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
                    if (_unsent[i]) _dirty.Add(i);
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

        private void SendV5Frame(List<int> dirty)
        {
            int reportLen = _def.ReportLength > 0 ? _def.ReportLength : AlienwarePerKeyV5Protocol.ReportLength;
            byte[] buffer = new byte[reportLen];

            // Pack dirty lights into colour-set reports of up to 15 lights
            // each. Each report = one HidStream.SetFeature call.
            int packedThisReport = 0;
            var batch = new (byte, byte, byte, byte)[AlienwarePerKeyV5Protocol.MaxLightsPerReport];

            for (int i = 0; i < dirty.Count; i++)
            {
                int idx = dirty[i];
                int off = idx * 3;
                batch[packedThisReport++] = ((byte)idx, _leds[off], _leds[off + 1], _leds[off + 2]);

                bool isLast = i == dirty.Count - 1;
                if (packedThisReport == AlienwarePerKeyV5Protocol.MaxLightsPerReport || isLast)
                {
                    AlienwarePerKeyV5Protocol.BuildColorSet(buffer, new ReadOnlySpan<(byte, byte, byte, byte)>(batch, 0, packedThisReport));
                    _stream.SetFeature(buffer);
                    packedThisReport = 0;
                }
            }

            // Loop marker (required between SetColor sequence and Update).
            AlienwarePerKeyV5Protocol.BuildLoop(buffer);
            _stream.SetFeature(buffer);

            // Commit.
            AlienwarePerKeyV5Protocol.BuildUpdate(buffer);
            _stream.SetFeature(buffer);
        }

        private void SendV8Frame(List<int> dirty)
        {
            int reportLen = _def.ReportLength > 0 ? _def.ReportLength : AlienwarePerKeyV8Protocol.ReportLength;
            byte[] buffer = new byte[reportLen];

            // Step 1: announce the batch size via feature report. Tells
            // the firmware how many lights to expect in the data packets
            // that follow.
            AlienwarePerKeyV8Protocol.BuildAnnounceBatch(buffer, (byte)dirty.Count);
            _stream.SetFeature(buffer);

            // Step 2: stream up to 4 lights per write report.
            byte packet = 1;
            var batch = new (byte, byte, byte, byte)[AlienwarePerKeyV8Protocol.MaxLightsPerPacket];
            int packedThisPacket = 0;

            for (int i = 0; i < dirty.Count; i++)
            {
                int idx = dirty[i];
                int off = idx * 3;
                batch[packedThisPacket++] = ((byte)idx, _leds[off], _leds[off + 1], _leds[off + 2]);

                bool isLast = i == dirty.Count - 1;
                if (packedThisPacket == AlienwarePerKeyV8Protocol.MaxLightsPerPacket || isLast)
                {
                    AlienwarePerKeyV8Protocol.BuildDataPacket(buffer, packet, new ReadOnlySpan<(byte, byte, byte, byte)>(batch, 0, packedThisPacket));
                    _stream.Write(buffer);
                    packet++;
                    packedThisPacket = 0;
                }
            }
        }

        private void SendV4Frame(List<int> dirty)
        {
            int reportLen = AlienwareZoneV4Protocol.ReportLength;
            byte[] buffer = new byte[reportLen];

            // Reset (Remove + Start) opens a new colour sequence on the
            // device. Required before the first SetColor of every frame —
            // skipping it leaves the device on the previous frame's
            // sequence and the new SetColors get appended rather than
            // overriding.
            AlienwareZoneV4Protocol.BuildReset_Remove(buffer);
            _stream.Write(buffer);
            AlienwareZoneV4Protocol.BuildReset_Start(buffer);
            _stream.Write(buffer);

            // Group dirty lights by colour so lights sharing a colour go
            // out in one HID write rather than N. Common case for static
            // overlays / single-colour layers. Reuse _v4ByColor to avoid
            // per-frame dictionary allocation. _lock keeps frames apart.
            _v4ByColor.Clear();
            foreach (int idx in dirty)
            {
                int off = idx * 3;
                byte r = _leds[off], g = _leds[off + 1], b = _leds[off + 2];
                uint packed = (uint)((r << 16) | (g << 8) | b);
                if (!_v4ByColor.TryGetValue(packed, out var list))
                    _v4ByColor[packed] = list = new List<byte>(dirty.Count);
                list.Add((byte)idx);
            }

            // Each SetColor command packs at most 26 light ids
            // (ReportLength=34 minus 8-byte header). Split colour groups
            // larger than that across multiple writes.
            const int maxIdsPerWrite = 34 - 8;
            foreach (var kvp in _v4ByColor)
            {
                byte r = (byte)((kvp.Key >> 16) & 0xFF);
                byte g = (byte)((kvp.Key >> 8) & 0xFF);
                byte b = (byte)(kvp.Key & 0xFF);
                var ids = kvp.Value;
                var idsSpan = CollectionsMarshal.AsSpan(ids);
                for (int start = 0; start < ids.Count; start += maxIdsPerWrite)
                {
                    int chunk = Math.Min(maxIdsPerWrite, ids.Count - start);
                    AlienwareZoneV4Protocol.BuildSetColor(
                        buffer, r, g, b,
                        idsSpan.Slice(start, chunk));
                    _stream.Write(buffer);
                }
            }

            // Commit (firmware applies the freshly-set sequence).
            AlienwareZoneV4Protocol.BuildCommit(buffer);
            _stream.Write(buffer);
        }
    }
}
