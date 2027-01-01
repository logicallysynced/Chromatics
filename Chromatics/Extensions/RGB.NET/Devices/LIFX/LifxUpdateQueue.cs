using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.LIFX.Protocol;
using Chromatics.Models;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Color = RGB.NET.Core.Color;

namespace Chromatics.Extensions.RGB.NET.Devices.LIFX
{
    public class LifxUpdateQueue : OwnUpdateQueue
    {
        #region Properties & Fields

        private readonly LifxClientDefinition _def;
        private readonly UdpClient _udp;
        private readonly byte[] _target;
        private readonly uint _source;
        private readonly LifxProductCatalog.ProductInfo _product;
        private readonly Lock _lock = new();
        private byte _seq;

        // Captured at adoption / first-update time so disable / Dispose can
        // restore the bulb to whatever the user had before Chromatics took
        // over. Null until OriginalState() succeeds; if the device is
        // unreachable when we try to capture, we simply don't restore.
        private OriginalState _original;

        // Last-color cache to skip redundant frames. RGB.NET emits a frame on
        // every surface tick even when colour is unchanged for our LEDs;
        // shipping every one of those at 20Hz over UDP burns the bulb's
        // packet budget for no visible benefit. Comparing against the last
        // sent payload lets us silently coalesce.
        private byte[] _lastSinglePayload;

        #endregion

        #region Constructors

        public LifxUpdateQueue(DeviceUpdateLoop loop, LifxClientDefinition def, UdpClient udp, uint source)
            : base(loop)
        {
            _def = def;
            _udp = udp;
            _source = source;
            _target = LifxHeader.TargetFromMac(def.Mac);
            _product = LifxProductCatalog.GetOrDefault(def.ProductId);
        }

        #endregion

        #region Methods

        // Send a stand-alone SetLightPower(on=true) without touching
        // _original. Used by RGBController.AddDevice on per-device re-enable
        // so a bulb that was left powered-off (e.g. honoured at startup
        // via CaptureOriginalStateAsync(turnOnIfOff: false)) actually
        // shows the freshly-painted layers. The previous code path piggy-
        // backed on the recapture's auto-on branch, which had the side
        // effect of overwriting _original.Zones with whatever paint
        // frames had reached the bulb between AddDevice and the
        // recapture query — poisoning the next disable's restore target.
        // Sending power-on directly keeps _original intact.
        public void EnsurePoweredOn(uint durationMs = 300)
        {
            try
            {
                lock (_lock)
                {
                    if (IsSilent) return;
                    SendSetLightPower(on: true, durationMs: durationMs);
                }
            }
            catch { /* best-effort */ }
        }

        // Drop the diff caches so the next Update sends every zone (or every
        // matrix cell) regardless of what the strip cached the last time it
        // was active. Without this, a re-enable after the user toggles the
        // device off-then-on in the Mapping tab can be silently suppressed:
        // _strip's per-zone HSBK still matches the new frame's HSBK because
        // the LedGroups continued painting the same colours during the
        // disabled period, so SendMultizoneFrame would skip every chunk.
        protected override void ResetCache()
        {
            lock (_lock)
            {
                _strip = null;
                _stripZones = 0;
                _lastSinglePayload = null;
                _matrixCells = null;
            }
        }

        // Reads what the bulb shows, so it can be put back later. False if the
        // bulb does not answer. Three attempts, because a single lost datagram
        // used to cost the whole restore.
        public async Task<bool> CaptureOriginalStateAsync(bool turnOnIfOff = true, CancellationToken ct = default)
        {
            int[] timeoutsMs = [500, 750, 1000];
            foreach (var timeoutMs in timeoutsMs)
            {
                var state = await QueryOriginalStateAsync(TimeSpan.FromMilliseconds(timeoutMs), ct).ConfigureAwait(false);
                if (state == null) continue;

                _original = state;
                if (state.Zones != null || _def.ZoneCount <= 1) break;
            }
            if (_original == null) return false;

            // A bulb that is off takes a colour without switching on. One the
            // user disabled in the Mappings tab has to stay off.
            if (turnOnIfOff && !_original.Powered) SendSetLightPower(on: true, durationMs: 300);
            return true;
        }

        // Discovery can lose the zone count, and it has to be known before the
        // device is laid out. 0 if there is no reply, as from a bulb with one zone.
        public static async Task<ushort> ProbeZoneCountAsync(System.Net.IPEndPoint endpoint, string mac, TimeSpan timeout, CancellationToken ct = default)
        {
            var reply = await AskAsync(endpoint, LifxHeader.TargetFromMac(mac), LifxMessageTypes.GetExtendedColorZones, LifxMessageTypes.StateExtendedColorZones, timeout, ct).ConfigureAwait(false);
            return reply is { Length: >= 2 } ? BinaryPrimitives.ReadUInt16LittleEndian(reply) : (ushort)0;
        }

        public async Task RestoreOriginalStateAsync(CancellationToken ct = default)
        {
            if (_original == null) return;
            try
            {
                // The whole colour + power sequence repeats three times.
                // Every restore packet is a single fire-and-forget UDP
                // datagram, so a one-shot send loses the restore whenever
                // one datagram drops - the dominant cause of bulbs keeping
                // the last effect colour after Chromatics closes. The sets
                // are idempotent, so repeats are harmless, and three sends
                // turn a per-packet loss rate of a few percent into
                // effectively zero.
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    // Take _lock so the colour send can't interleave with an
                    // in-flight Update from the update thread. RemoveDevice
                    // pauses the queue before invoking us, so any
                    // queued decorator data that races surface.Detach gets
                    // dropped (no-op Update); the lock here covers the case
                    // where Update was already inside its critical section,
                    // mid-chunk, when the disable fired. Without this, the
                    // restore's per-chunk SetExtendedColorZones packets
                    // interleaved with the decorator's late chunks and
                    // produced "half the strip restored, half left at the
                    // last decorator colour" on chained Beam setups.
                    lock (_lock)
                    {
                        if (IsMultizone && _original.Zones != null && _original.Zones.Length > 0)
                        {
                            SendExtendedColorZones(_original.Zones, _original.Zones.Length, durationMs: 200);
                        }
                        else
                        {
                            SendSetColor(_original.Hue, _original.Saturation, _original.Brightness, _original.Kelvin, durationMs: 200);
                        }
                    }

                    // Brief gap so the bulb finishes the colour transition
                    // before we toggle power. Done outside the lock so
                    // shorter-running calls (a one-shot SetColor on a single
                    // bulb) can release the queue between the colour and
                    // power packets.
                    await Task.Delay(50, ct).ConfigureAwait(false);

                    lock (_lock)
                    {
                        SendSetLightPower(_original.Powered, durationMs: 200);
                    }

                    if (attempt < 2)
                        await Task.Delay(120, ct).ConfigureAwait(false);
                }
            }
            catch { /* swallow — best-effort during teardown */ }
        }

        // A bulb that lost a packet, or its power, shows an old colour until we
        // send another one. So the whole frame goes out again now and then.
        protected override void KeepAlive()
        {
            ResetCache();
            RequestResend();
        }

        // A strip that never said how many zones it has gets one LED, and then
        // the whole strip shows that colour.
        private bool IsMultizone => _def.ZoneCount > 1;

        protected override bool Paint(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            // Multizone extended chunks are collected inside the lock and
            // sent outside it so that ResetCache (called from the Avalonia
            // UI thread on device re-enable) doesn't wait behind the
            // Thread.Sleep(30) pacing that sits between each chunk.
            List<byte[]> deferredChunks = null;
            lock (_lock)
            {
                if (IsSilent) return true;
                if (IsMultizone)
                {
                    // Collect packets inside the lock (patching _strip),
                    // but send them below outside the lock so ResetCache
                    // on the UI thread doesn't block behind the 30ms sleeps.
                    deferredChunks = CollectMultizoneChunks(changed);
                    // Fall through to post-lock send.
                }
                else if (_product.IsMatrix)
                {
                    SendMatrixFrame(changed);
                    return true;
                }
                else
                {
                    SendSingleColorFrame(changed);
                    return true;
                }
            }

            // Send dirty chunks with 30ms inter-chunk pacing outside _lock.
            // Sparse updates (1-2 zones change in starfield) dirty 1 chunk →
            // 1 packet, no sleep. Dense updates (gradient sweep) dirty all
            // chunks → 30ms pacing keeps them under the firmware burst-drop
            // threshold (6ms wasn't enough; 30ms × 3 = 90ms total send time
            // leaves the update thread ~10ms of slack within a 100ms budget).
            if (deferredChunks == null || deferredChunks.Count == 0) return true;

            bool firstSent = true;
            foreach (var chunk in deferredChunks)
            {
                if (!firstSent)
                {
                    if (IsSilent) return true;
                    Thread.Sleep(30);
                }
                firstSent = false;
                if (IsSilent) return true;
                SendPacket(chunk);
            }
            return true;
        }

        private void SendSingleColorFrame(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            // Use the brightest LED's color when several are mapped to a single
            // bulb (uncommon but possible with custom layouts). Falls back to
            // changed[0] which matches simple 1-LED layouts.
            var color = PickRepresentativeColor(changed);
            ToHsbk(color, out ushort h, out ushort s, out ushort b, out ushort k);

            byte[] payload = BuildSetColorPayload(h, s, b, k, durationMs: 150);
            if (PayloadEqual(payload, _lastSinglePayload)) return;
            _lastSinglePayload = payload;

            byte[] packet = BuildPacket(LifxMessageTypes.SetColor, payload);
            SendPacket(packet);
        }

        // RGB.NET's UpdateQueue.OnUpdate only fires our Update() when there's
        // dirty data, AND it passes only the LEDs that changed since last
        // update — NOT the full strip every frame. The changed's `key` is
        // the LedId (or CustomData) the device's GetUpdateData returned,
        // which for our LifxDevice layout is `LedId.Custom1 + zoneIndex`.
        //
        // This means the queue has to maintain its OWN persistent strip
        // state, indexed by zone, and only patch the entries whose LedId
        // shows up in changed. Treating changed as "the full strip
        // contents" — like an early version of this code did — was sending
        // the wrong colours to the wrong zones for sparse decorators
        // (starfield: only the moving sparks land in changed, getting
        // packed into the first N zones rather than their actual zone
        // indices). Beyond just looking wrong it also confined every
        // sparse update to whichever chunk happened to contain the first
        // N zones, which is the "first 23 LEDs respond, rest stale"
        // behaviour from before.
        private const int ChunkSize = 22;
        private const byte ApplyAndCommit = 1;
        private byte[] _strip;       // persistent zone HSBK state, [zoneCount * 8] bytes
        private int _stripZones;     // cached zone count for _strip's allocation

        // Builds the per-chunk packets for a multizone frame and returns them
        // for deferred sending outside _lock. The _strip state is patched
        // here (inside the lock) so the persistent zone cache stays consistent.
        // Returns null when the legacy (non-extended) path is used — legacy
        // packets are sent immediately inside the lock because that path has
        // no inter-chunk sleep.
        private List<byte[]> CollectMultizoneChunks(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            int zones = _def.ZoneCount > 0 ? _def.ZoneCount : 1;
            if (_strip == null || _stripZones != zones)
            {
                _strip = new byte[zones * 8];
                _stripZones = zones;
            }

            int chunkCount = (zones + ChunkSize - 1) / ChunkSize;
            Span<bool> chunkDirty = chunkCount <= 16 ? stackalloc bool[chunkCount] : new bool[chunkCount];

            foreach (var (key, color) in changed)
            {
                int idx = ZoneIndexFromKey(key);
                if (idx < 0 || idx >= zones) continue;

                ToHsbk(color, out ushort h, out ushort s, out ushort b, out ushort k);
                int off = idx * 8;
                ushort prevH = BinaryPrimitives.ReadUInt16LittleEndian(_strip.AsSpan(off + 0, 2));
                ushort prevS = BinaryPrimitives.ReadUInt16LittleEndian(_strip.AsSpan(off + 2, 2));
                ushort prevB = BinaryPrimitives.ReadUInt16LittleEndian(_strip.AsSpan(off + 4, 2));
                ushort prevK = BinaryPrimitives.ReadUInt16LittleEndian(_strip.AsSpan(off + 6, 2));

                if (prevH == h && prevS == s && prevB == b && prevK == k) continue;

                BinaryPrimitives.WriteUInt16LittleEndian(_strip.AsSpan(off + 0, 2), h);
                BinaryPrimitives.WriteUInt16LittleEndian(_strip.AsSpan(off + 2, 2), s);
                BinaryPrimitives.WriteUInt16LittleEndian(_strip.AsSpan(off + 4, 2), b);
                BinaryPrimitives.WriteUInt16LittleEndian(_strip.AsSpan(off + 6, 2), k);

                chunkDirty[idx / ChunkSize] = true;
            }

            // Devices flagged as non-extended in the catalog use legacy
            // SetColorZones (run-length-encoded over the full strip). That
            // path sends multiple small packets without any inter-packet
            // sleep so it can stay inside the lock.
            if (_product.IsMultizone && !_product.IsExtendedMultizone)
            {
                bool anyDirty = false;
                foreach (var d in chunkDirty) if (d) { anyDirty = true; break; }
                if (anyDirty) SendLegacyMultizoneFrame(_strip, zones);
                return null;
            }

            // Build each dirty chunk's packet while we still hold _lock
            // (so _strip can't be reset mid-build). Return the list for
            // paced sending outside _lock in Update().
            var packets = new List<byte[]>(chunkCount);
            for (int c = 0; c < chunkCount; c++)
            {
                if (!chunkDirty[c]) continue;
                int start = c * ChunkSize;
                int count = Math.Min(ChunkSize, zones - start);
                packets.Add(BuildExtendedChunkPacket(_strip, start, count, durationMs: 150));
            }
            return packets;
        }

        private static int ZoneIndexFromKey(LedId key)
        {
            return (int)key - (int)LedId.Custom1;
        }

        private byte[] BuildExtendedChunkPacket(byte[] frame, int start, int count, uint durationMs)
        {
            byte[] payload = new byte[8 + count * 8];
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(0, 4), durationMs);
            payload[4] = ApplyAndCommit;
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(5, 2), (ushort)start);
            payload[7] = (byte)count;
            Array.Copy(frame, start * 8, payload, 8, count * 8);
            return BuildPacket(LifxMessageTypes.SetExtendedColorZones, payload);
        }

        private void SendExtendedChunk(byte[] frame, int start, int count, uint durationMs)
        {
            SendPacket(BuildExtendedChunkPacket(frame, start, count, durationMs));
        }

        // Legacy SetColorZones path: one packet per run of consecutive
        // same-coloured zones. Most decorator output has spatial coherence
        // (gradients, solid blocks, repeating patterns), so this typically
        // collapses 70 zones into a handful of packets. Safe on any LIFX
        // multizone firmware.
        //
        // SetColorZones payload:
        //   start_index (u8) | end_index (u8) | hsbk (8 bytes) | duration (u32) | apply (u8)
        private void SendLegacyMultizoneFrame(byte[] frame, int zones)
        {
            int runStart = 0;
            for (int i = 1; i <= zones; i++)
            {
                bool sameAsPrev = i < zones && SpanEquals(frame.AsSpan(i * 8, 8), frame.AsSpan((i - 1) * 8, 8));
                if (sameAsPrev) continue;

                int runEnd = i - 1;

                byte[] payload = new byte[15];
                payload[0] = (byte)runStart;
                payload[1] = (byte)runEnd;
                Array.Copy(frame, runStart * 8, payload, 2, 8);
                BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(10, 4), 150);
                payload[14] = ApplyAndCommit;

                byte[] packet = BuildPacket(LifxMessageTypes.SetColorZones, payload);
                SendPacket(packet);

                runStart = i;
            }
        }

        private static bool SpanEquals(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // Persistent matrix state, same indexing as multizone: changed
        // contains only changed cells, and we patch them into the saved
        // grid by LedId rather than packing them into the first N cells.
        private byte[] _matrixCells; // [64 * 8] HSBK bytes

        private void SendMatrixFrame(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            int width = _product.HintMatrixWidth > 0 ? _product.HintMatrixWidth : 8;
            int height = _product.HintMatrixHeight > 0 ? _product.HintMatrixHeight : 8;
            int cells = Math.Min(64, width * height);

            if (_matrixCells == null) _matrixCells = new byte[64 * 8];

            bool anyChanged = false;
            foreach (var (key, color) in changed)
            {
                int idx = ZoneIndexFromKey(key);
                if (idx < 0 || idx >= cells) continue;

                ToHsbk(color, out ushort h, out ushort s, out ushort b, out ushort k);
                int off = idx * 8;
                ushort prevH = BinaryPrimitives.ReadUInt16LittleEndian(_matrixCells.AsSpan(off + 0, 2));
                ushort prevS = BinaryPrimitives.ReadUInt16LittleEndian(_matrixCells.AsSpan(off + 2, 2));
                ushort prevB = BinaryPrimitives.ReadUInt16LittleEndian(_matrixCells.AsSpan(off + 4, 2));
                ushort prevK = BinaryPrimitives.ReadUInt16LittleEndian(_matrixCells.AsSpan(off + 6, 2));
                if (prevH == h && prevS == s && prevB == b && prevK == k) continue;

                BinaryPrimitives.WriteUInt16LittleEndian(_matrixCells.AsSpan(off + 0, 2), h);
                BinaryPrimitives.WriteUInt16LittleEndian(_matrixCells.AsSpan(off + 2, 2), s);
                BinaryPrimitives.WriteUInt16LittleEndian(_matrixCells.AsSpan(off + 4, 2), b);
                BinaryPrimitives.WriteUInt16LittleEndian(_matrixCells.AsSpan(off + 6, 2), k);
                anyChanged = true;
            }
            if (!anyChanged) return;

            // SetTileState64 payload:
            //   tile_index (u8) | length (u8) | reserved (u8) | x (u8) | y (u8) | width (u8) | duration (u32) | 64 * HSBK (8b)
            byte[] payload = new byte[10 + 64 * 8];
            payload[0] = 0;             // tile_index
            payload[1] = 1;             // length (single tile)
            payload[2] = 0;             // reserved
            payload[3] = 0;             // x
            payload[4] = 0;             // y
            payload[5] = (byte)width;   // width
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(6, 4), 150);
            Array.Copy(_matrixCells, 0, payload, 10, 64 * 8);

            byte[] packet = BuildPacket(LifxMessageTypes.SetTileState64, payload);
            SendPacket(packet);
        }

        private static Color PickRepresentativeColor(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            if (changed.Length == 1) return changed[0].Color;
            int maxIdx = 0;
            double maxL = -1;
            for (int i = 0; i < changed.Length; i++)
            {
                double l = changed[i].Color.R + changed[i].Color.G + changed[i].Color.B;
                if (l > maxL) { maxL = l; maxIdx = i; }
            }
            return changed[maxIdx].Color;
        }

        // RGB.NET's Color uses 0..1 floats; LIFX HSBK uses 0..65535 for HSB and
        // 1500..9000 for K. Black collapses to brightness 0 (saturation kept
        // at 0 so the bulb cleanly snaps off without going through a coloured
        // off-state). Kelvin is fixed at 3500K — the bulb's xy chromaticity
        // comes from H/S, so K only matters when S=0; 3500K reads as a
        // pleasant neutral white in that edge case.
        private static void ToHsbk(Color rgb, out ushort h, out ushort s, out ushort b, out ushort k)
        {
            double r = Math.Clamp(rgb.R, 0.0, 1.0);
            double g = Math.Clamp(rgb.G, 0.0, 1.0);
            double bb = Math.Clamp(rgb.B, 0.0, 1.0);

            double max = Math.Max(r, Math.Max(g, bb));
            double min = Math.Min(r, Math.Min(g, bb));
            double delta = max - min;

            double hue = 0;
            if (delta > 0)
            {
                if (max == r)      hue = ((g - bb) / delta) % 6;
                else if (max == g) hue = ((bb - r) / delta) + 2;
                else               hue = ((r - g) / delta) + 4;
                hue *= 60;
                if (hue < 0) hue += 360;
            }

            double sat = max == 0 ? 0 : delta / max;
            double bri = max;

            h = (ushort)Math.Round((hue / 360.0) * 65535);
            s = (ushort)Math.Round(sat * 65535);
            b = (ushort)Math.Round(bri * 65535);
            k = 3500;
        }

        private static byte[] BuildSetColorPayload(ushort hue, ushort sat, ushort bri, ushort kelvin, uint durationMs)
        {
            // Layout: reserved (u8) | hue (u16) | sat (u16) | bri (u16) | kelvin (u16) | duration (u32)
            byte[] payload = new byte[13];
            payload[0] = 0;
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(1, 2), hue);
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(3, 2), sat);
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(5, 2), bri);
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(7, 2), kelvin);
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(9, 4), durationMs);
            return payload;
        }

        private void SendSetColor(ushort h, ushort s, ushort b, ushort k, uint durationMs)
        {
            byte[] payload = BuildSetColorPayload(h, s, b, k, durationMs);
            byte[] packet = BuildPacket(LifxMessageTypes.SetColor, payload);
            SendPacket(packet);
        }

        private void SendSetLightPower(bool on, uint durationMs)
        {
            byte[] payload = new byte[6];
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(0, 2), on ? (ushort)65535 : (ushort)0);
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(2, 4), durationMs);
            byte[] packet = BuildPacket(LifxMessageTypes.SetLightPower, payload);
            SendPacket(packet);
        }

        // Restore-time multizone send: chunked SetExtendedColorZones for
        // extended-capable products, run-length-encoded SetColorZones for
        // legacy. Mirrors the active-frame path so a Beam restored on
        // disable behaves the same as a Beam being painted live.
        private void SendExtendedColorZones(HSBK[] zones, int zoneCount, uint durationMs)
        {
            byte[] frame = new byte[zoneCount * 8];
            for (int i = 0; i < zoneCount; i++)
            {
                int off = i * 8;
                BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(off + 0, 2), zones[i].H);
                BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(off + 2, 2), zones[i].S);
                BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(off + 4, 2), zones[i].B);
                BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(off + 6, 2), zones[i].K);
            }

            if (_product.IsMultizone && !_product.IsExtendedMultizone)
            {
                SendLegacyMultizoneFrame(frame, zoneCount);
                return;
            }

            // Restore is a one-shot during Dispose — pace chunks generously
            // (60ms apart) so the LIFX firmware processes each before the
            // next arrives. Total restore time scales linearly with zone
            // count: 61 zones = 3 chunks ≈ 120ms, comfortably within the
            // 1.5s per-device timeout in LifxRGBDeviceProvider.Dispose.
            int chunks = (zoneCount + ChunkSize - 1) / ChunkSize;
            for (int c = 0; c < chunks; c++)
            {
                int start = c * ChunkSize;
                int count = Math.Min(ChunkSize, zoneCount - start);
                SendExtendedChunk(frame, start, count, durationMs);
                if (c < chunks - 1) Thread.Sleep(60);
            }
        }

        private byte[] BuildPacket(ushort messageType, ReadOnlySpan<byte> payload)
        {
            byte seq;
            unchecked { seq = ++_seq; }
            return LifxPacket.Build(messageType, _target, _source, seq, payload);
        }

        private void SendPacket(byte[] packet)
        {
            try
            {
                if (_def.Endpoint != null)
                    _udp.Send(packet, packet.Length, _def.Endpoint);
            }
            catch (ObjectDisposedException) { /* shutdown race */ }
            catch (SocketException) { /* network blip */ }
        }

        private static bool PayloadEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null) return false;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private async Task<OriginalState> QueryOriginalStateAsync(TimeSpan timeout, CancellationToken ct)
        {
            // hue | saturation | brightness | kelvin | reserved | power | label, 2 bytes each up to the label
            var light = await AskAsync(_def.Endpoint, _target, LifxMessageTypes.GetColor, LifxMessageTypes.LightState, timeout, ct).ConfigureAwait(false);
            if (light is not { Length: >= 12 }) return null;

            return new OriginalState
            {
                Hue = BinaryPrimitives.ReadUInt16LittleEndian(light),
                Saturation = BinaryPrimitives.ReadUInt16LittleEndian(light.AsSpan(2)),
                Brightness = BinaryPrimitives.ReadUInt16LittleEndian(light.AsSpan(4)),
                Kelvin = BinaryPrimitives.ReadUInt16LittleEndian(light.AsSpan(6)),
                Powered = BinaryPrimitives.ReadUInt16LittleEndian(light.AsSpan(10)) > 0,
                Zones = _def.ZoneCount > 1 ? await QueryZonesAsync(timeout, ct).ConfigureAwait(false) : null,
            };
        }

        private async Task<HSBK[]> QueryZonesAsync(TimeSpan timeout, CancellationToken ct)
        {
            // zone count (2) | first zone (2) | colour count (1) | colours (8 each)
            var reply = await AskAsync(_def.Endpoint, _target, LifxMessageTypes.GetExtendedColorZones, LifxMessageTypes.StateExtendedColorZones, timeout, ct).ConfigureAwait(false);
            if (reply is not { Length: >= 5 }) return null;

            int count = Math.Min(BinaryPrimitives.ReadUInt16LittleEndian(reply), reply[4]);
            if (count <= 0 || reply.Length < 5 + count * 8) return null;

            var zones = new HSBK[count];
            for (int i = 0; i < count; i++)
            {
                var zone = reply.AsSpan(5 + i * 8, 8);
                zones[i].H = BinaryPrimitives.ReadUInt16LittleEndian(zone);
                zones[i].S = BinaryPrimitives.ReadUInt16LittleEndian(zone[2..]);
                zones[i].B = BinaryPrimitives.ReadUInt16LittleEndian(zone[4..]);
                zones[i].K = BinaryPrimitives.ReadUInt16LittleEndian(zone[6..]);
            }
            return zones;
        }

        // Each question gets a socket of its own, so a late reply to an earlier
        // one cannot be taken for this one. The token is never handed to the
        // socket, because a debugger stops on the exception of every timeout.
        private static async Task<byte[]> AskAsync(System.Net.IPEndPoint endpoint, byte[] target, ushort question, ushort answer, TimeSpan timeout, CancellationToken ct)
        {
            if (endpoint == null) return null;

            using var udp = new UdpClient(0);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(timeout);
            var timedOut = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = deadline.Token.Register(() => timedOut.TrySetResult());

            uint source = (uint)Random.Shared.Next(2, int.MaxValue);
            try
            {
                await udp.SendAsync(LifxPacket.Build(question, target, source, 1, ReadOnlySpan<byte>.Empty), endpoint).ConfigureAwait(false);
                while (true)
                {
                    var receive = udp.ReceiveAsync();
                    if (await Task.WhenAny(receive, timedOut.Task).ConfigureAwait(false) != receive) return null;

                    var packet = (await receive.ConfigureAwait(false)).Buffer;
                    if (LifxPacket.TryReadHeader(packet, out var header) && header.Source == source && header.MessageType == answer)
                        return LifxPacket.Payload(packet).ToArray();
                }
            }
            catch (SocketException)
            {
                // Windows reports a closed port this way.
                return null;
            }
        }

        private struct HSBK { public ushort H, S, B, K; }

        private class OriginalState
        {
            public ushort Hue, Saturation, Brightness, Kelvin;
            public bool Powered;
            public HSBK[] Zones;
        }

        #endregion
    }
}
