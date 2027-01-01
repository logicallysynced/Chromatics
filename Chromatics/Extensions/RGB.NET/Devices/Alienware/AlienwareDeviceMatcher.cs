using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Extensions.RGB.NET.Devices.Alienware
{
    /// <summary>
    /// Pairs saved devices with the HID interfaces present now. Builds up to
    /// 4.5.1 saved every interface of a keyboard as its own device.
    /// </summary>
    public static class AlienwareDeviceMatcher
    {
        public readonly record struct HidInterface(int VendorId, int ProductId, string Path, bool IsLighting);

        /// <summary>
        /// Returns one index into <paramref name="present"/> per saved device,
        /// or -1. No interface is given out twice, because two devices writing
        /// to one keyboard fight over its lights.
        /// </summary>
        public static int[] Match(IReadOnlyList<AlienwareClientDefinition> saved, IReadOnlyList<HidInterface> present)
        {
            var result = Enumerable.Repeat(-1, saved.Count).ToArray();
            var taken = new HashSet<int>();

            for (int pass = 0; pass < 2; pass++)
            {
                bool exactPath = pass == 0;
                for (int s = 0; s < saved.Count; s++)
                {
                    if (result[s] >= 0) continue;
                    for (int p = 0; p < present.Count; p++)
                    {
                        if (taken.Contains(p) || !present[p].IsLighting || !SameModel(saved[s], present[p])) continue;
                        if (exactPath && !SamePath(saved[s].DevicePath, present[p].Path)) continue;
                        result[s] = p;
                        taken.Add(p);
                        break;
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Puts a fresh scan after the saved devices that are still plugged in.
        /// Device ids depend on this order, and layers are stored by device id.
        /// </summary>
        public static List<AlienwareAdoptedDevice> Merge(
            IEnumerable<AlienwareAdoptedDevice> saved,
            IEnumerable<AlienwareAdoptedDevice> discovered,
            IReadOnlyCollection<string> presentPaths)
        {
            var merged = new List<AlienwareAdoptedDevice>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var present = new HashSet<string>(presentPaths, StringComparer.OrdinalIgnoreCase);

            foreach (var device in (saved ?? []).Where(d => d?.DevicePath != null && present.Contains(d.DevicePath)).Concat(discovered))
                if (seen.Add(device.DevicePath))
                    merged.Add(device);

            return merged;
        }

        public static bool SamePath(string a, string b) =>
            !string.IsNullOrEmpty(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static bool SameModel(AlienwareClientDefinition saved, HidInterface hid) =>
            saved.VendorId == hid.VendorId && saved.ProductId == hid.ProductId;
    }
}
