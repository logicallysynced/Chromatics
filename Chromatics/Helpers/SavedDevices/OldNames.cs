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

        // These ids name a slot, not a device. Without the model, a new mouse
        // would take over the old one's layers.
        private static readonly HashSet<string> _slotProviders = ["Razer", "Logitech", "SteelSeries", "Msi"];

        public static SeenDevice Describe(FoundDevice device)
        {
            var id = $"{device.Provider}:{device.HardwareKey}";
            if (_slotProviders.Contains(device.Provider)) id += $"|{device.Model}";
            return new SeenDevice(id, device.Name, device.Manufacturer, OldType(device).ToString(), [.. Names(device).Distinct()])
            {
                NewType = device.DeviceType.ToString()
            };
        }

        public static RGBDeviceType OldType(FoundDevice device) => device.Provider switch
        {
            _ when device.IsOurs => device.DeviceType,
            "OpenRGB" when device.DeviceType is RGBDeviceType.GameController or RGBDeviceType.Keypad or RGBDeviceType.Monitor or Chassis
                => RGBDeviceType.Unknown,
            "Asus" when device.DeviceType == Chassis => RGBDeviceType.Unknown,
            // 4.4 counted the controller as a panel.
            "Nanoleaf" => (device.SavedPanels.Count > 0 ? device.SavedPanels : device.Panels).Count switch
            {
                > 2 => RGBDeviceType.LedMatrix,
                2 => RGBDeviceType.LedStripe,
                _ => RGBDeviceType.LedController
            },
            _ => device.DeviceType
        };

        // The matcher looks for numbered names such as "K70 (2)" itself.
        private static IEnumerable<string> Names(FoundDevice device) => device.Provider switch
        {
            _ when device.SavedName.Length > 0 => [device.SavedName],
            "OpenRGB" => OpenRgb(device),
            "PlayStation" => [PlayStation(device)],
            "Wooting" or "WootingGrpc" => Wooting(device),
            "Novation" => [$"Novation {device.Port}", device.Name],
            "CoolerMaster" => [device.Name.Replace("MasterKeys Pro S", "MasterKeys ProS"), device.Name],
            // 3.2 put the maker in the model as well.
            "Asus" when device.Model is "Motherboard" or "Keyboard" => [$"Asus {device.Name}", device.Name],
            _ => [device.Name]
        };

        // 4.4 used the gRPC service when it was running and the SDK otherwise.
        private static IEnumerable<string> Wooting(FoundDevice device)
        {
            var model = device.Model.Replace("Wooting", "").Trim();
            return [$"Wooting {model} ({device.Serial})", $"Wooting {device.Model}", $"Wooting {model}", device.Name];
        }

        private static IEnumerable<string> OpenRgb(FoundDevice device)
        {
            var model = device.Model;
            if (!string.IsNullOrWhiteSpace(device.Part) && model.EndsWith($" {device.Part.Trim()}", StringComparison.Ordinal))
                model = model[..^(device.Part.Trim().Length + 1)];

            // 4.0 repeats the maker when a device has no name. 3.2 left the
            // name empty, but a device can also be named after its maker.
            string[] models = model == device.Manufacturer ? ["", model] : [model];
            var names = models.Select(each => $"{device.Manufacturer} {each}");
            var key = string.IsNullOrWhiteSpace(device.Serial) ? device.Location : device.Serial;
            if (!string.IsNullOrWhiteSpace(key))
            {
                var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)), 0, 4);
                return names.Select(name => $"{name} #{hash}" + (device.Part != null ? $" {device.Part}" : ""));
            }

            // 3.2 numbered these in the order it found them, without the part's name.
            return names;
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
