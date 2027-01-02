#nullable enable
using Chromatics.Extensions.RGB.NET.Devices;
using Chromatics.Extensions.RGB.NET.Devices.Alienware;
using Chromatics.Extensions.RGB.NET.Devices.DynamicLighting;
using RGB.NET.Core;
using RGB.NET.Devices.Novation;
using RGB.NET.Devices.OpenRGB;
using RGB.NET.Devices.PlayStation;
using RGB.NET.Devices.Wooting;
using System.Runtime.CompilerServices;

namespace Chromatics.Helpers.SavedDevices
{
    /// <summary>Reads what the saved files need to know from a connected device.</summary>
    public static class FoundDevices
    {
        public static FoundDevice Describe(IRGBDevice device)
        {
            var found = Describe(device.Id, device.DeviceInfo, device is IOwnDevice);
            return device switch
            {
                DynamicLightingDevice lighting => found with { MovedKeys = lighting.MovedKeys },
                AlienwareDevice alienware => found with { EarlierLights = alienware.EarlierLeds },
                _ => found
            };
        }

        public static FoundDevice Describe(DeviceId id, IRGBDeviceInfo info, bool isOurs)
        {
            var found = new FoundDevice(id.Provider, id.HardwareKey, info.DeviceType, info.Manufacturer ?? "", info.Model ?? "", info.DeviceName);
            if (isOurs) return found with { IsOurs = true, SavedName = DeviceHelper.IdentityName(info) };

            return found.Provider switch
            {
                "OpenRGB" => OpenRgb(found, info),
                "PlayStation" => PlayStation(found, info),
                "Wooting" or "WootingGrpc" => Wooting(found, info),
                "Novation" => Novation(found, info),
                _ => found
            };
        }

        // App Control can block a single vendor library. Each type has a method
        // of its own, so the others keep working.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static FoundDevice OpenRgb(FoundDevice found, IRGBDeviceInfo info) => info is OpenRGBDeviceInfo open
            ? found with { Serial = open.Serial ?? "", Location = open.Location ?? "", Part = open.Segment ?? open.Zone }
            : found;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static FoundDevice PlayStation(FoundDevice found, IRGBDeviceInfo info) => info is PlayStationRGBDeviceInfo controller
            ? found with { Bluetooth = controller.Transport == PlayStationTransport.Bluetooth }
            : found;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static FoundDevice Wooting(FoundDevice found, IRGBDeviceInfo info) => info is WootingRGBDeviceInfo wooting
            ? found with { Serial = wooting.SerialNumber ?? "" }
            : found;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static FoundDevice Novation(FoundDevice found, IRGBDeviceInfo info) => info is NovationRGBDeviceInfo launchpad
            ? found with { Port = launchpad.PortName }
            : found;
    }
}
