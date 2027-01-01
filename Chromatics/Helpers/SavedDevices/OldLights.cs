#nullable enable
using RGB.NET.Core;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Helpers.SavedDevices
{
    /// <summary>
    /// Finds which RGB.NET 4.0 light each saved 3.2 light id means. Only the
    /// providers named here changed any ids.
    /// </summary>
    public static class OldLights
    {
        private const LedId Chassis1 = (LedId)0x00F00001;
        // Keyboard_F13 to Keyboard_F24, which 3.2 does not have.
        private const LedId F13 = (LedId)86;
        private const LedId F24 = (LedId)97;

        /// <param name="lights">The device's 4.0 light ids, in the order the device lists them.</param>
        /// <returns>The ids that changed, old to new.</returns>
        public static IReadOnlyDictionary<LedId, LedId> Map(FoundDevice device, IReadOnlyList<LedId> lights) => device.Provider switch
        {
            "PlayStation" => Shift(lights, LedId.Custom1, LedId.GameController1),
            "Asus" when device.DeviceType == OldNames.Chassis => Shift(lights, LedId.Unknown1, Chassis1),
            "OpenRGB" => OpenRgb(OldNames.OldType(device), lights),
            "Nanoleaf" => Nanoleaf(device),
            _ => new Dictionary<LedId, LedId>()
        };

        private static Dictionary<LedId, LedId> Shift(IReadOnlyList<LedId> lights, LedId oldFirst, LedId newFirst) =>
            lights.ToDictionary(light => light - newFirst + oldFirst, light => light);

        // 3.2 numbered every light it had no name for, in order. 4.0 does the
        // same but knows more names, which moves the numbers after them.
        private static Dictionary<LedId, LedId> OpenRgb(RGBDeviceType oldType, IReadOnlyList<LedId> lights)
        {
            var next = FirstNumbered(oldType);
            var changed = new Dictionary<LedId, LedId>();
            foreach (var light in lights)
            {
                if (HadAName(light)) continue;
                if (next != light) changed[next] = light;
                next++;
            }
            return changed;
        }

        private static bool HadAName(LedId light) =>
            light < LedId.Keyboard_Custom1
            && light is not (>= F13 and <= F24)
            && light is not (LedId.Keyboard_MediaVolumeUp or LedId.Keyboard_MediaVolumeDown);

        private static LedId FirstNumbered(RGBDeviceType type) => type switch
        {
            RGBDeviceType.Mouse => LedId.Mouse1,
            RGBDeviceType.Headset => LedId.Headset1,
            RGBDeviceType.Mousepad => LedId.Mousepad1,
            RGBDeviceType.LedStripe => LedId.LedStripe1,
            RGBDeviceType.Mainboard => LedId.Mainboard1,
            RGBDeviceType.GraphicsCard => LedId.GraphicsCard1,
            RGBDeviceType.DRAM => LedId.DRAM1,
            RGBDeviceType.HeadsetStand => LedId.HeadsetStand1,
            RGBDeviceType.Speaker => LedId.Speaker1,
            RGBDeviceType.Cooler => LedId.Cooler1,
            RGBDeviceType.Keyboard => LedId.Keyboard_Custom1,
            _ => LedId.Custom1
        };

        // We kept panels in the order they were first seen. 4.0 sorts them by
        // number. Panels that are missing today go to the end, so their place
        // in a layer never points at another panel.
        private static Dictionary<LedId, LedId> Nanoleaf(FoundDevice device)
        {
            var connected = device.Panels.ToHashSet();
            int[] saved = [.. device.SavedPanels, .. connected.Except(device.SavedPanels).Order()];
            int[] now = [.. connected.Order(), .. saved.Where(panel => !connected.Contains(panel))];

            var changed = new Dictionary<LedId, LedId>();
            for (var i = 0; i < saved.Length; i++)
            {
                var place = System.Array.IndexOf(now, saved[i]);
                if (place != i) changed[LedId.Custom1 + i] = LedId.Custom1 + place;
            }
            return changed;
        }
    }
}
