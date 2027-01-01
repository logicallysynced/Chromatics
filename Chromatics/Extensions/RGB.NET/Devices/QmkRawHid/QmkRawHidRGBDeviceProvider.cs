using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.QmkRawHid.Protocol;
using Chromatics.Localization;
using HidSharp;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Chromatics.Extensions.RGB.NET.Devices.QmkRawHid
{
    // Custom RGB.NET device provider for QMK Raw HID keyboards — covers
    // NovelKeys, KBDFans, Drop, GMMK, Glorious and anything else running
    // QMK firmware with Raw HID enabled. Talks to two protocols on the
    // same HID interface:
    //   - VIA (universal, exposes only RGB matrix mode + base hue/sat/val)
    //   - OpenRGB-QMK firmware module (per-key control via direct mode)
    //
    // Protocol is decided per device at handshake. VIA-only keyboards
    // get a synthetic ANSI-104 layout built from KeyLocalization.QWERTY_Grid
    // — every LedId.Keyboard_* maps to firmware index 0 because VIA can't
    // address individual keys. Chromatics keyboard layers paint the keys
    // normally; the UpdateQueue picks one representative colour per frame
    // and sends it as the RGB matrix base colour. OpenRGB-QMK keyboards
    // get a full per-key keyboard with semantic LedId.Keyboard_* IDs when
    // a VIA keymap is fetchable from www.caniusevia.com (Custom1..N
    // fallback otherwise).
    //
    // Hot-plug parity with PlayStationControllerRGBDeviceProvider —
    // DeviceList.Local.Changed reconciles the open set on USB connect /
    // disconnect events. Adoption picker UX parity with LIFX/Hue —
    // ClientDefinitions is hydrated from SettingsModel before LoadDevices
    // runs; an empty list short-circuits the load so users explicitly opt
    // in to which boards Chromatics drives.
    public class QmkRawHidRGBDeviceProvider() : UsbDeviceProvider<QmkRawHidDevice>("QMK")
    {
        /// <summary>The keyboards the user chose to control.</summary>
        public List<QmkRawHidAdoptedDeviceFilter> AdoptedDevices { get; } = [];

#pragma warning disable CS1998 // the base class searches asynchronously, USB does not need to
        protected override async IAsyncEnumerable<QmkRawHidDevice> OpenNewUsbDevicesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
#pragma warning restore CS1998
        {
            if (AdoptedDevices.Count == 0) yield break;

            var candidates = QmkRawHidDiscovery.Discover();
            if (candidates.Count == 0 && IsFirstSearch)
                Core.Logger.WriteConsole(LoggerTypes.Devices,
                    "[QMK] No QMK Raw HID keyboards detected on the USB bus. " +
                    "Make sure your keyboard's firmware has Raw HID enabled (it's the default for most VIA-compatible builds) " +
                    "and that no other app (VIA, Vial, OpenRGB) is holding the Raw HID interface exclusively.",
                    forwardToSentry: false);

            foreach (var candidate in candidates)
                if (IsAdopted(candidate) && !IsOpen(candidate.Hid.DevicePath) && Open(candidate) is { } device) yield return device;
        }

        private QmkRawHidDevice Open(QmkRawHidDiscovery.Candidate c)
        {
            try
            {
                if (!c.Hid.TryOpen(out HidStream stream))
                {
                    if (IsFirstSearch)
                        Core.Logger.WriteConsole(LoggerTypes.Error,
                            $"[QMK] Could not open {SafeProductName(c.Hid)} ({c.Hid.VendorID:X4}:{c.Hid.ProductID:X4}). " +
                            "Another app may be holding the Raw HID interface exclusively (VIA, Vial, OpenRGB).",
                            forwardToSentry: false);
                    return null;
                }
                stream.ReadTimeout = QmkRawHidConstants.ResponseTimeoutMs;
                stream.WriteTimeout = QmkRawHidConstants.ResponseTimeoutMs;

                var layout = BuildLayoutForCandidate(stream, c);
                var def = new QmkRawHidClientDefinition(
                    vendorId: c.Hid.VendorID,
                    productId: c.Hid.ProductID,
                    manufacturer: SafeManufacturer(c.Hid),
                    product: SafeProductName(c.Hid),
                    firmwareDeviceName: c.FirmwareDeviceName,
                    ledCount: layout.Count == 0 ? 1 : layout.Count,
                    protocol: c.Protocol == QmkRawHidDiscovery.ProtocolSupport.OpenRgbQmk
                              ? QmkRawHidProtocolMode.OpenRgbQmk
                              : QmkRawHidProtocolMode.ViaOnly,
                    matrixColumns: c.MatrixColumns,
                    matrixRows: c.MatrixRows,
                    viaKeymapKey: string.Empty,
                    layout: layout,
                    inputReportByteLength: c.InputReportByteLength,
                    outputReportByteLength: c.OutputReportByteLength);

                // Faster than 30 a second drops packets on keyboards with many keys.
                var loop = GetUpdateLoop();
                loop.MinUpdateInterval = TimeSpan.FromSeconds(1.0 / 30.0);

                var info = new QmkRawHidDeviceInfo(def);
                var device = new QmkRawHidDevice(MakeId(def.VendorId, def.ProductId, info.DeviceName), info, new QmkRawHidUpdateQueue(loop, def, stream), def, stream, c.Hid.DevicePath);
                PauseIfDisabled(device);
                return device;
            }
            catch (Exception ex)
            {
                Core.Logger.WriteConsole(LoggerTypes.Error, $"[QMK] Failed to set up {SafeProductName(c.Hid)}: {ex.Message}", forwardToSentry: false);
                return null;
            }
        }

        // For VIA-only:
        //   - Keyboards (HasKeyboardSibling): synthetic ANSI-104 layout
        //     from KeyLocalization.QWERTY_Grid. VIA's protocol only
        //     exposes a single RGB-matrix base colour + effect mode (not
        //     per-key addressing), but Chromatics's keyboard layers paint
        //     individual LedId.Keyboard_* LEDs — and a device that only
        //     owns Custom1 never receives those paints, so the firmware
        //     would never see a frame. Exposing the full key set lets
        //     keyboard processors paint normally; the UpdateQueue picks
        //     one representative colour from the dataset and sends it as
        //     the matrix colour. Every entry maps to firmware index 0.
        //   - Non-keyboards (macropads, knob boards, etc.): single Custom1
        //     entry. Keyboard layers would paint nonsense onto these so
        //     we don't expose phantom keyboard keys.
        //   Both paths include a Custom1 slot so saved layer configs from
        //   pre-4.2.34 builds (when every VIA-only device was a single
        //   Custom1 LED) keep painting after upgrade.
        // For OpenRGB-QMK: enumerate the firmware's LED records (paged via
        //   Cmd_GetLedInfo), then merge against the optional VIA keymap to
        //   produce the semantic LedId list.
        private static IReadOnlyList<QmkLedLayoutEntry> BuildLayoutForCandidate(
            HidStream stream,
            QmkRawHidDiscovery.Candidate candidate)
        {
            if (candidate.Protocol == QmkRawHidDiscovery.ProtocolSupport.ViaOnly)
            {
                if (!candidate.HasKeyboardSibling)
                {
                    return new[]
                    {
                        new QmkLedLayoutEntry(0, 0, 0, LedId.Custom1, new Point(0, 0), new Size(60, 60)),
                    };
                }

                const float Cell = 19f;
                var grid = KeyLocalization.QWERTY_Grid;
                var list = new List<QmkLedLayoutEntry>(grid.Count + 1);
                foreach (var (ledId, rowCol) in grid)
                {
                    int row = rowCol[0];
                    int col = rowCol[1];
                    list.Add(new QmkLedLayoutEntry(
                        firmwareIndex: 0,
                        matrixCol: (byte)col,
                        matrixRow: (byte)row,
                        preferredLedId: ledId,
                        location: new Point(col * Cell, row * Cell),
                        size: new Size(Cell, Cell)));
                }
                // Backward-compat Custom1 slot: layers.chromatics4 entries
                // generated against the original single-Custom1 layout keep
                // painting after upgrade. Off-grid position so it doesn't
                // show up alongside the keyboard layout in the Mappings tab.
                list.Add(new QmkLedLayoutEntry(
                    firmwareIndex: 0,
                    matrixCol: 0, matrixRow: 0,
                    preferredLedId: LedId.Custom1,
                    location: new Point(-1000, -1000),
                    size: new Size(0, 0)));
                return list;
            }

            var raw = FetchAllLedRecords(stream, candidate);
            if (raw.Count == 0)
            {
                // OpenRGB-QMK responded to GetDeviceInfo but failed to return
                // LED records — degrade to a synthetic grid sized by LedCount
                // so the device still appears for the user to position
                // manually in the Mapping tab.
                return SyntheticGrid(candidate.LedCount, candidate.MatrixColumns);
            }

            return BuildLayoutFromKeycodes(raw);
        }

        // Pulls the firmware's per-LED records via Cmd_GetLedInfo. Each record
        // is 7 bytes: x | y | flags | r | g | b | keycode. The keycode byte
        // is the HID usage ID for the keymap[0][row][col] entry at the
        // matrix position this LED occupies — QmkKeycodeMap.FromKeycodeByte
        // resolves that to LedId.Keyboard_* directly, skipping the lossy
        // x/y → col/row binning the previous implementation used.
        private static List<(int firmwareIndex, byte x, byte y, byte keycode)> FetchAllLedRecords(HidStream stream, QmkRawHidDiscovery.Candidate candidate)
        {
            int outLen = candidate.OutputReportByteLength > 0 ? candidate.OutputReportByteLength : 33;
            int inLen  = candidate.InputReportByteLength  > 0 ? candidate.InputReportByteLength  : 33;
            int payloadOut = outLen - 1;

            int recordsPerPacket = OpenRgbQmkProtocol.MaxLedRecordsPerGetLedInfo(payloadOut);
            if (recordsPerPacket <= 0) recordsPerPacket = 1;

            byte[] outBuf = new byte[outLen];
            byte[] inBuf  = new byte[inLen];

            int totalLeds = candidate.LedCount;
            var raw = new List<(int idx, byte x, byte y, byte keycode)>(totalLeds);

            int next = 0;
            while (next < totalLeds)
            {
                int wantCount = Math.Min(recordsPerPacket, totalLeds - next);
                Array.Clear(outBuf, 0, outBuf.Length);
                OpenRgbQmkProtocol.BuildGetLedInfo(
                    new Span<byte>(outBuf, 1, payloadOut),
                    (byte)next, (byte)wantCount);
                try
                {
                    stream.Write(outBuf);
                    int n = stream.Read(inBuf, 0, inBuf.Length);
                    if (n <= 1) break;
                }
                catch { break; }

                var reply = new ReadOnlySpan<byte>(inBuf, 1, inBuf.Length - 1);
                bool gotAny = false;
                for (int i = 0; i < wantCount; i++)
                {
                    if (!OpenRgbQmkProtocol.TryParseLedInfoRecord(reply, i, out byte x, out byte y, out byte flags, out byte keycode))
                        break;
                    // Firmware writes OPENRGB_FAILURE (25) into the flags slot
                    // when the LED index is out of range — bail.
                    if (flags == OpenRgbQmkProtocol.Response_Failure) { gotAny = false; break; }
                    raw.Add((next + i, x, y, keycode));
                    gotAny = true;
                }
                if (!gotAny) break;
                next += wantCount;
            }

            return raw;
        }

        // Maps each LED to a semantic LedId via its firmware-reported keycode.
        // Underglow LEDs and vendor-custom keycodes (Keychron FN, brightness
        // cycle, etc. — usually 0xA0+) return LedId.Invalid from
        // QmkKeycodeMap.FromKeycodeByte and fall back to Custom1+i so they
        // remain individually addressable on the Mappings tab. Position on
        // the rendered keyboard uses the firmware's (x, y) pixel coords
        // (QMK's rgb_matrix coordinate system, x in 0..224, y in 0..64).
        private static IReadOnlyList<QmkLedLayoutEntry> BuildLayoutFromKeycodes(
            IReadOnlyList<(int firmwareIndex, byte x, byte y, byte keycode)> raw)
        {
            const float scale = 4f; // scale 0..224 pixel coords down to a reasonable on-screen footprint
            const float cell = 60f;
            var entries = new List<QmkLedLayoutEntry>(raw.Count);
            var seen = new HashSet<LedId>();
            var diag = new System.Text.StringBuilder();
            diag.Append("[QMK] per-LED resolution (firmwareIndex / keycode / resolved LedId):");

            for (int i = 0; i < raw.Count; i++)
            {
                var rec = raw[i];
                LedId resolved = ResolveKeycodePositionAware(rec.keycode, rec.x, rec.y);
                LedId finalId = resolved;
                string suffix = string.Empty;
                if (finalId == LedId.Invalid)
                {
                    finalId = (LedId)((int)LedId.Custom1 + i);
                    suffix = " (no keycode mapping)";
                }
                else if (!seen.Add(finalId))
                {
                    finalId = (LedId)((int)LedId.Custom1 + i);
                    suffix = $" (collision with earlier {resolved})";
                }

                diag.Append($"\n  #{rec.firmwareIndex} kc=0x{rec.keycode:X2} (x={rec.x},y={rec.y}) -> {finalId}{suffix}");

                var location = new Point(rec.x * scale, rec.y * scale);
                var size = new Size(cell, cell);
                entries.Add(new QmkLedLayoutEntry(rec.firmwareIndex, rec.x, rec.y, finalId, location, size));
            }

            Core.Logger.WriteVerbose(diag.ToString());
            return entries;
        }

        // QMK exposes only the LOW BYTE of the 16-bit keycode in GetLedInfo,
        // so Keychron's QK_KB_0+N customs (KC_MCTRL=0x7E00 → low byte 0x00,
        // KC_LOPTN=0x7E02 → 0x02, KC_LCMMD=0x7E04 → 0x04 collides with KC_A,
        // etc.) can't be distinguished from standard HID usage IDs by the
        // byte alone. The Y coordinate disambiguates: QMK's rgb_matrix
        // coordinate system places the F-row near y=0, the bottom modifier
        // row near y=64, and the alpha keys between roughly y=26 and y=49.
        // We override the standard mapping for the low-byte values that
        // Keychron's c3_pro_8k custom-keycode enum claims, but only when the
        // LED is in the matching row range — alpha keys at y∈[26,49] keep
        // their KC_A..KC_Z mappings.
        private const byte FRowYMax       = 10;
        private const byte ModRowYMin     = 60;

        private static LedId ResolveKeycodePositionAware(byte keycode, byte x, byte y)
        {
            if (y <= FRowYMax)
            {
                // F-row Keychron customs + underglow control keys whose low
                // bytes collide with real keys further down the keyboard.
                // Returning a specific LedId (F3/F4/F5/F6/PrintScreen) gives
                // the F-row LED a semantic slot; returning Invalid sends the
                // LED to Custom_* and lets the real key claim its standard
                // LedId.
                switch (keycode)
                {
                    case 0x00: return LedId.Keyboard_F3;          // KC_MAC_MISSION_CONTROL
                    case 0x01: return LedId.Keyboard_F4;          // KC_MAC_LAUCHPAD
                    case 0x06: return LedId.Invalid;              // KC_MAC_SIRI — collides with KC_C, no LedId target
                    case 0x09: return LedId.Keyboard_PrintScreen; // KC_MAC_SCREEN_SHOT (KC_SNAP)
                    case 0x21: return LedId.Invalid;              // UG_NEXT — collides with KC_4
                    case 0x27: return LedId.Keyboard_F6;          // UG_VALU at the F6 position
                    case 0x28: return LedId.Keyboard_F5;          // UG_VALD at the F5 position
                }
            }
            else if (y >= ModRowYMin)
            {
                // Bottom modifier-row Keychron customs. Same enum, different
                // physical positions.
                switch (keycode)
                {
                    case 0x01: return LedId.Keyboard_Application; // MO(MAC_FN) — FN_MAC at the Right App / Menu position. Low byte is the layer index (1 for MAC_FN).
                    case 0x02: return LedId.Keyboard_LeftAlt;    // KC_LOPTN
                    case 0x03: return LedId.Keyboard_RightAlt;   // KC_ROPTN
                    case 0x04: return LedId.Keyboard_LeftGui;    // KC_LCMMD (overrides KC_A here)
                    case 0x05: return LedId.Keyboard_RightGui;   // KC_RCMMD (overrides KC_B here)
                }
            }
            return QmkKeycodeMap.FromKeycodeByte(keycode);
        }

        private static IReadOnlyList<QmkLedLayoutEntry> SyntheticGrid(int ledCount, byte hintColumns)
        {
            int cols = hintColumns > 0 ? hintColumns : Math.Max(1, (int)Math.Ceiling(Math.Sqrt(ledCount * 4.0 / 3.0)));
            const float cell = 60f;
            var list = new List<QmkLedLayoutEntry>(ledCount);
            for (int i = 0; i < ledCount; i++)
            {
                int col = i % cols;
                int row = i / cols;
                list.Add(new QmkLedLayoutEntry(
                    firmwareIndex: i,
                    matrixCol: (byte)col,
                    matrixRow: (byte)row,
                    preferredLedId: (LedId)((int)LedId.Custom1 + i),
                    location: new Point(col * cell, row * cell),
                    size: new Size(cell, cell)));
            }
            return list;
        }

        // ── Adopted-device matching ───────────────────────────────────

        private bool IsAdopted(QmkRawHidDiscovery.Candidate candidate)
        {
            foreach (var ad in AdoptedDevices)
            {
                if (ad.Matches(candidate.Hid)) return true;
            }
            return false;
        }

        private static string SafeManufacturer(HidDevice hid)
        {
            try { return hid.GetManufacturer() ?? string.Empty; }
            catch { return string.Empty; }
        }
        private static string SafeProductName(HidDevice hid)
        {
            try { return hid.GetProductName() ?? string.Empty; }
            catch { return string.Empty; }
        }
    }

    // Identity filter used by the adopted-set check. Built from the
    // SettingsModel's persisted QmkRawHidAdoptedDevice records so the
    // provider doesn't have to depend on the Models layer for runtime
    // matching.
    public sealed class QmkRawHidAdoptedDeviceFilter
    {
        public int VendorId { get; }
        public int ProductId { get; }
        public string Manufacturer { get; }
        public string Product { get; }

        public QmkRawHidAdoptedDeviceFilter(int vendorId, int productId, string manufacturer, string product)
        {
            VendorId = vendorId;
            ProductId = productId;
            Manufacturer = manufacturer ?? string.Empty;
            Product = product ?? string.Empty;
        }

        public bool Matches(HidDevice hid)
        {
            if (hid.VendorID != VendorId) return false;
            if (hid.ProductID != ProductId) return false;
            string mfg, prod;
            try { mfg = hid.GetManufacturer() ?? string.Empty; } catch { mfg = string.Empty; }
            try { prod = hid.GetProductName() ?? string.Empty; } catch { prod = string.Empty; }
            return string.Equals(mfg, Manufacturer, StringComparison.OrdinalIgnoreCase)
                && string.Equals(prod, Product, StringComparison.OrdinalIgnoreCase);
        }
    }
}
