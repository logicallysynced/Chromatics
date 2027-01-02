using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Devices;
using Chromatics.Extensions.RGB.NET.Devices.Alienware;
using Chromatics.Extensions.RGB.NET.Devices.Alienware.Protocol;
using Chromatics.Extensions.RGB.NET.Devices.DynamicLighting;
using Chromatics.Extensions.RGB.NET.Devices.EVision;
using Chromatics.Extensions.RGB.NET.Devices.Hue;
using Chromatics.Extensions.RGB.NET.Devices.LIFX;
using Chromatics.Extensions.RGB.NET.Devices.LIFX.Protocol;
using Chromatics.Extensions.RGB.NET.Devices.Nanoleaf;
using Chromatics.Extensions.RGB.NET.Devices.QmkRawHid;
using Chromatics.Extensions.RGB.NET.Devices.QmkRawHid.Protocol;
using Chromatics.Extensions.RGB.NET.Devices.Redragon;
using Chromatics.Extensions.RGB.NET.Devices.Yeelight;
using Chromatics.Extensions.RGB.NET.Devices.Yeelight.Protocol;
using Chromatics.Models;
using RGB.NET.Devices.Asus;
using RGB.NET.Devices.CoolerMaster;
using RGB.NET.Devices.Corsair;
using RGB.NET.Devices.Logitech;
using RGB.NET.Devices.Msi;
using RGB.NET.Devices.Novation;
using RGB.NET.Devices.OpenRGB;
using RGB.NET.Devices.PlayStation;
using RGB.NET.Devices.Razer;
using RGB.NET.Devices.SteelSeries;
using RGB.NET.Devices.Wooting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;

namespace Chromatics.Core.Providers
{
    /// <summary>
    /// Gets each provider ready to load from the saved settings. One method per
    /// provider, because a blocked library then only breaks its own method.
    /// </summary>
    public static class ProviderSetup
    {
        private const int OpenRgbPort = 6742;

        public static object Logitech() => new LogitechDeviceProvider(loggerFactory: new ConsoleLoggerFactory());
        public static object CoolerMaster() => new CoolerMasterDeviceProvider(loggerFactory: new ConsoleLoggerFactory());
        public static object Novation() => new NovationDeviceProvider(loggerFactory: new ConsoleLoggerFactory());
        public static object Asus() => new AsusDeviceProvider(loggerFactory: new ConsoleLoggerFactory());
        public static object Msi() => new MsiDeviceProvider(loggerFactory: new ConsoleLoggerFactory());
        public static object SteelSeries() => new SteelSeriesDeviceProvider(loggerFactory: new ConsoleLoggerFactory());
        public static object Wooting() => new WootingDeviceProvider(loggerFactory: new ConsoleLoggerFactory());
        public static object DynamicLighting() => new DynamicLightingRGBDeviceProvider();
        public static object Redragon() => new RedragonRGBDeviceProvider();
        public static object EVision() => new EVisionRGBDeviceProvider();

        // Without exclusive control iCUE keeps painting its own profile over ours,
        // which shows as flicker.
        public static object Corsair() => new CorsairDeviceProvider(new CorsairDeviceProviderOptions
        {
            ExclusiveAccess = true,
            LibrarySearchPaths = { Path.Combine(AppContext.BaseDirectory, "x64", "CUESDK.dll") },
        }, new ConsoleLoggerFactory());

        public static object Razer(SettingsModel settings)
        {
            var emulate = settings.showEmulatorDevices;
#if DEBUG
            emulate = true;
#endif
            return new RazerDeviceProvider(new RazerDeviceProviderOptions
            {
                LoadEmulatorDevices = emulate ? RazerEndpointType.All : RazerEndpointType.None,
            }, new ConsoleLoggerFactory());
        }

        public static object PlayStation() => new PlayStationDeviceProvider(loggerFactory: new ConsoleLoggerFactory());

        /// <summary>The server address. It has no control in the app, only the settings file.</summary>
        public static string OpenRgbAddress(SettingsModel settings) =>
            IPAddress.TryParse(settings.openRgbServerIp?.Trim(), out var address) ? address.ToString() : "127.0.0.1";

        /// <summary>The same server as the console names it.</summary>
        public static string OpenRgbServer(SettingsModel settings) => $"{OpenRgbAddress(settings)}:{OpenRgbPort}";

        public static object OpenRgb(SettingsModel settings) => new OpenRGBDeviceProvider(new OpenRGBDeviceProviderOptions
        {
            ClientName = "Chromatics",
            Servers = { new OpenRGBServerDefinition(OpenRgbAddress(settings), OpenRgbPort) },
        }, new ConsoleLoggerFactory());

        public static object Hue(SettingsModel settings)
        {
            if (!IPAddress.TryParse(settings.deviceHueBridgeIP?.Trim(), out var bridge))
            {
                Logger.WriteConsole(LoggerTypes.Error, "The Hue bridge has no valid address. Turn \"Hue\" off and on in Settings to set it up again.", forwardToSentry: false);
                return null;
            }

            if (!(settings.deviceHueAdoptedDevices?.Count > 0) && !string.IsNullOrEmpty(settings.deviceHueBridgeClientKey))
                AdoptEveryHueLight(settings);

            // The client key is only for entertainment streaming, which we do not use.
            return new HueRGBDeviceProvider { ClientDefinitions = { new HueClientDefinition(bridge.ToString(), "chromatics", "") } };
        }

        // Versions before 4.1.31 drove every light on the bridge and saved no
        // list. Saving one now keeps those users' layers working. If the bridge
        // is offline the provider drives every light and we try again next launch.
        private static void AdoptEveryHueLight(SettingsModel settings)
        {
            try
            {
                var api = new HueApi.LocalHueApi(settings.deviceHueBridgeIP, settings.deviceHueBridgeClientKey);
                // The providers after this one wait, and HueApi has no short timeout of its own.
                var lights = api.Light.GetAllAsync().WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                var devices = api.Device.GetAllAsync().WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                var models = devices.Data.ToDictionary(d => d.Id, d => d.ProductData?.ModelId ?? "");

                var adopted = lights.Data.Select(light => new HueAdoptedDevice
                {
                    LightId = light.Id,
                    Label = light.Metadata?.Name ?? light.Id.ToString(),
                    ModelId = light.Owner != null && models.TryGetValue(light.Owner.Rid, out var model) ? model : (light.Type ?? ""),
                }).ToList();
                if (adopted.Count == 0) return;

                settings.deviceHueAdoptedDevices = adopted;
                AppSettings.SaveSettings(settings);
                Logger.WriteConsole(LoggerTypes.Devices, $"[Hue] Adopted {adopted.Count} bulb(s) from existing bridge pairing. Open Settings -> Hue to deselect any you don't want Chromatics to control.");
            }
            catch (Exception ex)
            {
                Logger.WriteConsole(LoggerTypes.Error, $"[Hue] Auto-adopt migration failed: {ex.Message}. Bridge may be offline; will retry on next launch.", forwardToSentry: false);
            }
        }

        public static object Lifx(SettingsModel settings)
        {
            var provider = new LifxRGBDeviceProvider();
            foreach (var d in settings.deviceLifxAdoptedDevices ?? [])
                provider.ClientDefinitions.Add(new LifxClientDefinition(
                    d.Mac, d.Label, Endpoint(d.LastIp, LifxDiscovery.LifxPort), d.ProductId, d.ZoneCount));
            return provider;
        }

        public static object Nanoleaf(SettingsModel settings)
        {
            var provider = new NanoleafRGBDeviceProvider { UpdateRateHz = settings.nanoleafUpdateRateHz };
            foreach (var d in settings.deviceNanoleafAdoptedDevices ?? [])
            {
                if (string.IsNullOrEmpty(d.AuthToken) || string.IsNullOrEmpty(d.LastIp)) continue;
                provider.ClientDefinitions.Add(new NanoleafClientDefinition(
                    d.Id, d.Label, Endpoint(d.LastIp, d.Port > 0 ? d.Port : 16021), d.AuthToken, d.Model, d.Firmware, d.PanelCount)
                {
                    PanelOrder = d.PanelOrder ?? [],
                });
            }
            return provider;
        }

        public static object Yeelight(SettingsModel settings)
        {
            if (!(settings.deviceYeelightAdoptedDevices?.Count > 0))
                AdoptEveryYeelight(settings);

            var provider = new YeelightRGBDeviceProvider();
            foreach (var d in settings.deviceYeelightAdoptedDevices ?? [])
                provider.ClientDefinitions.Add(new YeelightClientDefinition(
                    d.Id, d.Label, Endpoint(d.LastIp, d.LastPort > 0 ? d.LastPort : 55443), d.Model, d.FirmwareVersion, d.Support));
            return provider;
        }

        private static void AdoptEveryYeelight(SettingsModel settings)
        {
            try
            {
                var adopted = YeelightDiscovery.DiscoverAsync(TimeSpan.FromMilliseconds(2500)).GetAwaiter().GetResult()
                    .Where(d => !string.IsNullOrEmpty(d.Id) && d.Endpoint != null)
                    .Select(d => new YeelightAdoptedDevice
                    {
                        Id = d.Id,
                        Label = d.DisplayLabel,
                        LastIp = d.Endpoint.Address.ToString(),
                        LastPort = d.Endpoint.Port,
                        Model = d.Model,
                        FirmwareVersion = d.FirmwareVersion,
                        Support = [.. d.Support ?? []],
                    }).ToList();

                if (adopted.Count == 0)
                {
                    Logger.WriteConsole(LoggerTypes.Devices, "[Yeelight] Discovery found no Yeelight bulbs on the LAN. Make sure each bulb has LAN Control enabled in the Yeelight / Mi Home app (Settings -> LAN Control).", forwardToSentry: false);
                    return;
                }

                settings.deviceYeelightAdoptedDevices = adopted;
                AppSettings.SaveSettings(settings);
                Logger.WriteConsole(LoggerTypes.Devices, $"[Yeelight] Adopted {adopted.Count} bulb(s) discovered on the LAN. Open the Mapping tab to disable any you don't want Chromatics to control.");
            }
            catch (Exception ex)
            {
                Logger.WriteConsole(LoggerTypes.Error, $"[Yeelight] Initial discovery sweep failed: {ex.Message}", forwardToSentry: false);
            }
        }

        public static object Qmk(SettingsModel settings)
        {
            if (!(settings.deviceQmkRawHidAdoptedDevices?.Count > 0))
            {
                settings.deviceQmkRawHidAdoptedDevices = FindQmkKeyboards();
                if (settings.deviceQmkRawHidAdoptedDevices.Count > 0) AppSettings.SaveSettings(settings);
            }

            var provider = new QmkRawHidRGBDeviceProvider();
            foreach (var d in settings.deviceQmkRawHidAdoptedDevices)
                provider.AdoptedDevices.Add(new QmkRawHidAdoptedDeviceFilter(d.VendorId, d.ProductId, d.Manufacturer, d.Product));
            return provider;
        }

        public static List<QmkRawHidAdoptedDevice> FindQmkKeyboards()
        {
            return QmkRawHidDiscovery.Discover(UsbBus.Local)
                .Select(c => new QmkRawHidAdoptedDevice
                {
                    VendorId = c.Hid.VendorID,
                    ProductId = c.Hid.ProductID,
                    Manufacturer = ReadName(c.Hid.GetManufacturer),
                    Product = ReadName(c.Hid.GetProductName),
                    LedCount = c.LedCount,
                    Protocol = c.Protocol.ToString(),
                    ViaKeymapKey = string.Empty,
                })
                .DistinctBy(d => $"{d.VendorId:X4}:{d.ProductId:X4}:{d.Manufacturer}:{d.Product}", StringComparer.OrdinalIgnoreCase)
                .ToList();

            static string ReadName(Func<string> read)
            {
                try { return read() ?? ""; }
                catch { return ""; }
            }
        }

        public static object Alienware(SettingsModel settings)
        {
            if (!(settings.deviceAlienwareAdoptedDevices?.Count > 0))
                AdoptEveryAlienware(settings);

            var provider = new AlienwareRGBDeviceProvider();
            foreach (var d in settings.deviceAlienwareAdoptedDevices ?? [])
            {
                if (!Enum.TryParse<AlienwareApiVersion>(d.ApiVersion, out var api)) api = AlienwareApiVersion.Unknown;
                provider.ClientDefinitions.Add(new AlienwareClientDefinition(
                    d.VendorId, d.ProductId, d.Manufacturer, d.Product, api, d.LightCount, d.ReportLength, d.DevicePath));
            }
            return provider;
        }

        private static void AdoptEveryAlienware(SettingsModel settings)
        {
            try
            {
                var adopted = FindAlienware();
                if (adopted.Count == 0)
                {
                    Logger.WriteConsole(LoggerTypes.Devices, "[Alienware] No AlienFX devices detected. Make sure your machine is an Alienware / Dell G-series with AlienFX hardware, and that the Alienware Command Center isn't holding the HID interface exclusively.", forwardToSentry: false);
                    return;
                }

                settings.deviceAlienwareAdoptedDevices = adopted;
                AppSettings.SaveSettings(settings);
                Logger.WriteConsole(LoggerTypes.Devices, $"[Alienware] Adopted {adopted.Count} AlienFX device(s) discovered on the HID bus.");
            }
            catch (Exception ex)
            {
                Logger.WriteConsole(LoggerTypes.Error, $"[Alienware] Initial discovery sweep failed: {ex.Message}", forwardToSentry: false);
            }
        }

        public static List<AlienwareAdoptedDevice> FindAlienware() =>
            AlienwareDiscovery.Discover(UsbBus.Local)
                .DistinctBy(c => $"{c.Hid.VendorID:X4}:{c.Hid.ProductID:X4}:{c.Hid.DevicePath}", StringComparer.OrdinalIgnoreCase)
                .Select(c => new AlienwareAdoptedDevice
                {
                    VendorId = c.Hid.VendorID,
                    ProductId = c.Hid.ProductID,
                    Manufacturer = c.Manufacturer,
                    Product = c.Product,
                    DevicePath = c.Hid.DevicePath,
                    ApiVersion = c.ApiVersion.ToString(),
                    LightCount = c.LightCount,
                    ReportLength = c.ReportLength,
                })
                .ToList();

        private static IPEndPoint Endpoint(string ip, int port) =>
            IPAddress.TryParse(ip, out var address) ? new IPEndPoint(address, port) : null;
    }
}
