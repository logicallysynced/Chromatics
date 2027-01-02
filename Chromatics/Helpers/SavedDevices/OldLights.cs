#nullable enable
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Helpers.SavedDevices
{
    /// <summary>What moving from RGB.NET 3.2 to 4.0 changes in one device's layers.</summary>
    /// <param name="Changed">Old light id to new. Ids that are not listed stay as they are.</param>
    /// <param name="PanelOrder">The Nanoleaf panel each light id means from now on.</param>
    public sealed record DeviceChange(RGBDeviceType OldType, RGBDeviceType Type, IReadOnlyDictionary<LedId, LedId> Changed, IReadOnlyList<int>? PanelOrder = null);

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
        /// <returns>Null if the lights do not fit the device, in which case leave its layers alone.</returns>
        public static DeviceChange? Describe(FoundDevice device, IReadOnlyList<LedId> lights)
        {
            var oldType = OldNames.OldType(device);
            if (device.Provider == "Nanoleaf")
            {
                if (device.Panels.Count != lights.Count) return null;
                var (moved, order) = Nanoleaf(device.SavedPanels, device.Panels);
                return new DeviceChange(oldType, device.DeviceType, moved, order);
            }

            IReadOnlyDictionary<LedId, LedId> changed = device.Provider switch
            {
                "PlayStation" => Shift(lights, LedId.Custom1, LedId.GameController1),
                "Asus" when device.DeviceType == OldNames.Chassis => Shift(lights, LedId.Unknown1, Chassis1),
                // 3.2 kept these three keys at the start of its numbered ones.
                "Asus" when device.DeviceType == RGBDeviceType.Keyboard =>
                    Shift([.. lights.Where(light => light is >= F13 and <= F13 + 2)], LedId.Keyboard_Custom1, F13),
                "OpenRGB" => OpenRgb(oldType, lights),
                _ when device.IsDynamicLightingKeyboard => device.MovedKeys,
                _ => new Dictionary<LedId, LedId>()
            };
            return new DeviceChange(oldType, device.DeviceType, changed);
        }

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
        private static (Dictionary<LedId, LedId> Moved, int[] Order) Nanoleaf(IReadOnlyList<int> savedPanels, IReadOnlyList<int> panels)
        {
            var connected = panels.ToHashSet();
            // With no panel in common this is another wall taking over the
            // layers, and the nth panel takes over from the nth.
            if (!savedPanels.Any(connected.Contains)) return ([], [.. connected.Order()]);

            int[] saved = [.. savedPanels, .. connected.Except(savedPanels).Order()];
            int[] now = [.. connected.Order(), .. saved.Where(panel => !connected.Contains(panel))];

            var moved = new Dictionary<LedId, LedId>();
            for (var i = 0; i < saved.Length; i++)
            {
                var place = Array.IndexOf(now, saved[i]);
                if (place != i) moved[LedId.Custom1 + i] = LedId.Custom1 + place;
            }
            return (moved, now);
        }
    }
}
