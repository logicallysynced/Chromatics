using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.QmkRawHid.Protocol;
using HidSharp;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Chromatics.Extensions.RGB.NET.Devices.QmkRawHid
{
    /// <summary>
    /// QMK keyboards with Raw HID, such as NovelKeys, KBDFans, Drop, GMMK and
    /// Keychron. VIA firmware shows one colour on the whole keyboard. Firmware
    /// with the OpenRGB module lights every key.
    /// </summary>
    public class QmkRawHidRGBDeviceProvider(UsbBus bus = null) : UsbDeviceProvider<QmkRawHidDevice>("QMK", bus)
    {
        /// <summary>The keyboards the user chose to control.</summary>
        public List<QmkRawHidAdoptedDeviceFilter> AdoptedDevices { get; } = [];

        // By USB path, and kept while the keyboard stays plugged in. One that is
        // opened again after an error still shows our colours.
        private readonly Dictionary<string, QmkOwnLighting> _ownLighting = new(StringComparer.OrdinalIgnoreCase);

        protected override void OnDisconnected()
        {
            base.OnDisconnected();
            _ownLighting.Clear();
        }

#pragma warning disable CS1998 // the base class searches asynchronously, USB does not need to
        protected override async IAsyncEnumerable<QmkRawHidDevice> OpenNewUsbDevicesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
#pragma warning restore CS1998
        {
            if (AdoptedDevices.Count == 0) yield break;

            ForgetUnplugged();
            var candidates = QmkRawHidDiscovery.Discover(Bus, hid => !IsOpen(hid.DevicePath) && AdoptedDevices.Any(a => a.Matches(hid)), isQuiet: !IsFirstSearch, onSilent: TryAgainLater);
            if (candidates.Count == 0 && IsFirstSearch)
                Core.Logger.WriteConsole(LoggerTypes.Devices,
                    "[QMK] No QMK Raw HID keyboards detected on the USB bus. " +
                    "Make sure your keyboard's firmware has Raw HID enabled (it's the default for most VIA-compatible builds) " +
                    "and that no other app (VIA, Vial, OpenRGB) is holding the Raw HID interface exclusively.",
                    forwardToSentry: false);

            foreach (var candidate in candidates)
                if (Open(candidate) is { } device) yield return device;
        }

        private void ForgetUnplugged()
        {
            if (_ownLighting.Count == 0) return;

            HashSet<string> present;
            try { present = new(Bus.List().Select(hid => hid.DevicePath), StringComparer.OrdinalIgnoreCase); }
            catch { return; }
            foreach (var path in _ownLighting.Keys.Except(present, StringComparer.OrdinalIgnoreCase).ToList()) _ownLighting.Remove(path);
        }

        private QmkRawHidDevice Open(QmkRawHidDiscovery.Candidate c)
        {
            var product = UsbBus.ReadName(c.Hid.GetProductName);
            HidStream stream = null;
            try
            {
                if (!c.Hid.TryOpen(out stream))
                {
                    TryAgainLater();
                    if (IsFirstSearch)
                        Core.Logger.WriteConsole(LoggerTypes.Error,
                            $"[QMK] Could not open {product} ({c.Hid.VendorID:X4}:{c.Hid.ProductID:X4}). " +
                            "Another app may be holding the Raw HID interface exclusively (VIA, Vial, OpenRGB).",
                            forwardToSentry: false);
                    return null;
                }

                var link = new QmkRawHidLink(stream, c.InputReportByteLength, c.OutputReportByteLength);
                var isPerKey = c.Protocol == QmkRawHidDiscovery.ProtocolSupport.OpenRgbQmk;
                var layout = isPerKey ? BuildLayout(link, c) : [];
                var def = new QmkRawHidClientDefinition(
                    vendorId: c.Hid.VendorID,
                    productId: c.Hid.ProductID,
                    manufacturer: UsbBus.ReadName(c.Hid.GetManufacturer),
                    product: product,
                    firmwareDeviceName: c.FirmwareDeviceName,
                    ledCount: layout.Count == 0 ? 1 : layout.Count,
                    protocol: isPerKey ? QmkRawHidProtocolMode.OpenRgbQmk : QmkRawHidProtocolMode.ViaOnly,
                    layout: layout);

                // Faster than 30 a second drops packets on keyboards with many keys.
                var loop = GetUpdateLoop();
                loop.MinUpdateInterval = TimeSpan.FromSeconds(1.0 / 30.0);

                if (!_ownLighting.TryGetValue(c.Hid.DevicePath, out var own)) _ownLighting[c.Hid.DevicePath] = own = new QmkOwnLighting();
                var info = new QmkRawHidDeviceInfo(def);
                var device = new QmkRawHidDevice(MakeId(def.VendorId, def.ProductId, info.DeviceName), info, new QmkRawHidUpdateQueue(loop, def, link, own), def, stream, c.Hid.DevicePath);
                PauseIfDisabled(device);
                return device;
            }
            catch (Exception ex)
            {
                stream?.Dispose();
                ReportFailure($"Failed to set up {product}", ex);
                return null;
            }
        }

        private static IReadOnlyList<QmkLedLayoutEntry> BuildLayout(QmkRawHidLink link, QmkRawHidDiscovery.Candidate candidate)
        {
            var leds = ReadLeds(link, candidate.LedCount);

            // The user can still place the lights by hand in the Mappings tab.
            return leds.Count == 0 ? SyntheticGrid(candidate.LedCount, candidate.MatrixColumns) : BuildLayoutFromKeycodes(leds);
        }

        private static List<(int firmwareIndex, byte x, byte y, byte keycode)> ReadLeds(QmkRawHidLink link, int count)
        {
            var leds = new List<(int firmwareIndex, byte x, byte y, byte keycode)>(count);
            var perPacket = Math.Max(1, OpenRgbQmkProtocol.MaxLedRecordsPerGetLedInfo(link.PayloadBytes));
            while (leds.Count < count)
            {
                var first = leds.Count;
                var asked = Math.Min(perPacket, count - first);

                // Without the whole layout the keys get other ids and lose their
                // layers. A later search tries again.
                if (!TryReadPage(link, first, asked, leds)) throw new TimeoutException("The keyboard stopped answering.");
                if (leds.Count < first + asked) break;
            }
            return leds;
        }

        private static bool TryReadPage(QmkRawHidLink link, int first, int count, List<(int, byte, byte, byte)> leds)
        {
            for (var attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    var reply = link.Ask(1, payload => OpenRgbQmkProtocol.BuildGetLedInfo(payload, (byte)first, (byte)count));
                    for (var i = 0; i < count; i++)
                    {
                        if (!OpenRgbQmkProtocol.TryParseLedInfoRecord(reply, i, out var x, out var y, out var flags, out var keycode)) break;
                        if (flags == OpenRgbQmkProtocol.Response_Failure) break; // no such LED
                        leds.Add((first + i, x, y, keycode));
                    }
                    return true;
                }
                catch (TimeoutException) { /* asked again */ }
            }
            return false;
        }

        // Maps each LED to a semantic LedId via its firmware-reported keycode.
        // Underglow LEDs and vendor-custom keycodes (Keychron FN, brightness
        // cycle, etc. - usually 0xA0+) return LedId.Invalid from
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
                entries.Add(new QmkLedLayoutEntry(rec.firmwareIndex, finalId, location, size));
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
        // LED is in the matching row range - alpha keys at y∈[26,49] keep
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
                    case 0x06: return LedId.Invalid;              // KC_MAC_SIRI - collides with KC_C, no LedId target
                    case 0x09: return LedId.Keyboard_PrintScreen; // KC_MAC_SCREEN_SHOT (KC_SNAP)
                    case 0x21: return LedId.Invalid;              // UG_NEXT - collides with KC_4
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
                    case 0x01: return LedId.Keyboard_Application; // MO(MAC_FN) - FN_MAC at the Right App / Menu position. Low byte is the layer index (1 for MAC_FN).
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
                list.Add(new QmkLedLayoutEntry(i, (LedId)((int)LedId.Custom1 + i), new Point(col * cell, row * cell), new Size(cell, cell)));
            }
            return list;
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
            return string.Equals(UsbBus.ReadName(hid.GetManufacturer), Manufacturer, StringComparison.OrdinalIgnoreCase)
                && string.Equals(UsbBus.ReadName(hid.GetProductName), Product, StringComparison.OrdinalIgnoreCase);
        }
    }
}
