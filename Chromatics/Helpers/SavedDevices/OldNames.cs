#nullable enable
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Chromatics.Helpers.SavedDevices
{
    /// <summary>
    /// Works out the name RGB.NET 3.2 gave a device. Saved layers are stored
    /// under a hash of that name, so a wrong name loses them.
    /// </summary>
    public static class OldNames
    {
        // Only 4.0 has these types.
        public const RGBDeviceType Chassis = (RGBDeviceType)(1 << 17);
        public const RGBDeviceType Art = (RGBDeviceType)(1 << 20);

        private const int MaxUnnumbered = 32;

        // These ids name a slot, not a device. Without the model, a new mouse
        // would take over the old one's layers.
        private static readonly HashSet<string> _slotProviders = ["Razer", "Logitech", "SteelSeries", "Msi"];

        public static SeenDevice Describe(FoundDevice device)
        {
            var id = $"{device.Provider}:{device.HardwareKey}";
            if (_slotProviders.Contains(device.Provider)) id += $"|{device.Model}";
            return new SeenDevice(id, device.Name, device.Manufacturer, OldType(device).ToString(), [.. Names(device).Distinct()]);
        }

        public static RGBDeviceType OldType(FoundDevice device) => device.Provider switch
        {
            "OpenRGB" when device.DeviceType is RGBDeviceType.GameController or RGBDeviceType.Keypad or RGBDeviceType.Monitor or Chassis
                => RGBDeviceType.Unknown,
            "Asus" when device.DeviceType == Chassis => RGBDeviceType.Unknown,
            "Nanoleaf" => device.Panels.Count switch
            {
                > 2 => RGBDeviceType.LedMatrix,
                2 => RGBDeviceType.LedStripe,
                _ => RGBDeviceType.LedController
            },
            _ => device.DeviceType
        };

        private static IEnumerable<string> Names(FoundDevice device) => device.Provider switch
        {
            "OpenRGB" => OpenRgb(device),
            "PlayStation" => [PlayStation(device)],
            "Wooting" or "WootingGrpc" => [$"{device.Name} ({device.Serial})", $"Wooting {device.Model}", device.Name],
            "Novation" => [$"Novation {device.Port}", device.Name],
            "Nanoleaf" when device.SavedName.Length > 0 => [device.SavedName],
            "CoolerMaster" => [device.Name.Replace("MasterKeys Pro S", "MasterKeys ProS"), device.Name],
            // 3.2 put the maker in the model as well.
            "Asus" when device.Model is "Motherboard" or "Keyboard" => [$"Asus {device.Name}", device.Name],
            _ => [device.Name]
        };

        private static IEnumerable<string> OpenRgb(FoundDevice device)
        {
            var model = device.Model;
            if (!string.IsNullOrWhiteSpace(device.Part) && model.EndsWith($" {device.Part.Trim()}", StringComparison.Ordinal))
                model = model[..^(device.Part.Trim().Length + 1)];

            // 4.0 repeats the maker when a device has no other name. 3.2 left the model empty.
            if (model == device.Manufacturer) model = "";

            var name = $"{device.Manufacturer} {model}";
            var key = string.IsNullOrWhiteSpace(device.Serial) ? device.Location : device.Serial;
            if (!string.IsNullOrWhiteSpace(key))
            {
                var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)), 0, 4);
                return [$"{name} #{hash}" + (device.Part != null ? $" {device.Part}" : "")];
            }

            // 3.2 numbered these in the order it found them, without the part's name.
            return [name, .. Enumerable.Range(2, MaxUnnumbered - 1).Select(i => $"{name} ({i})")];
        }

        private static string PlayStation(FoundDevice device)
        {
            const string prefix = "path:";
            var path = device.HardwareKey.StartsWith(prefix, StringComparison.Ordinal) ? device.HardwareKey[prefix.Length..] : device.HardwareKey;
            var hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(path)), 0, 6);
            return $"{device.Model} ({(device.Bluetooth ? "BT" : "USB")}) [{hash}]";
        }
    }
}
