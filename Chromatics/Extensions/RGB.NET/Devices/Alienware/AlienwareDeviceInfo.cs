using Chromatics.Extensions.RGB.NET.Devices.Alienware.Protocol;
using Chromatics.Helpers;
using RGB.NET.Core;

namespace Chromatics.Extensions.RGB.NET.Devices.Alienware
{
    public class AlienwareDeviceInfo : IRGBDeviceInfo, IIdentityNamed
    {
        // RGBController numbers devices that share a name the same way, and hashes
        // the result into the id that layers are stored under.
        public AlienwareDeviceInfo(AlienwareClientDefinition def, int earlierWithSameName = 0)
        {
            Manufacturer = string.IsNullOrEmpty(def.Manufacturer) ? "Alienware" : def.Manufacturer;
            Model = string.IsNullOrEmpty(def.Product) ? $"AlienFX {def.ApiVersion}" : def.Product;
            DeviceName = string.IsNullOrEmpty(def.Product) ? $"Alienware AlienFX ({def.ApiVersion})" : def.Product;
            EarlierWithSameName = earlierWithSameName;
            IdentityName = earlierWithSameName > 0 ? DeviceName + earlierWithSameName : DeviceName;

            // Per-key keyboards (V5 notebook, V8 external) → Keyboard.
            // Zone-based chassis (V4) → Mainboard since the LEDs live on
            // the case rather than a peripheral.
            DeviceType = def.ApiVersion switch
            {
                AlienwareApiVersion.PerKeyV5 => RGBDeviceType.Keyboard,
                AlienwareApiVersion.PerKeyV8 => RGBDeviceType.Keyboard,
                AlienwareApiVersion.ZoneV4   => RGBDeviceType.Mainboard,
                _                            => RGBDeviceType.Unknown,
            };
        }

        public RGBDeviceType DeviceType { get; }
        public string DeviceName { get; }
        public string IdentityName { get; }
        public int EarlierWithSameName { get; }
        public string Manufacturer { get; }
        public string Model { get; }
    }
}
