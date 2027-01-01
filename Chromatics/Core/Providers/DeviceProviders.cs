using Chromatics.Enums;
using Chromatics.Models;
using Chromatics.Helpers;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Chromatics.Core.Providers
{
    /// <summary>
    /// Every device provider Chromatics can load. Launch, Settings and the
    /// first-run wizard all load through here, so they cannot drift apart.
    /// </summary>
    public static class DeviceProviders
    {
        public static readonly DeviceProviderEntry Logitech = new()
        {
            Name = "Logitech",
            IsEnabled = s => s.deviceLogitechEnabled,
            SetEnabled = (s, on) => s.deviceLogitechEnabled = on,
            Prepare = _ => ProviderSetup.Logitech(),
        };

        public static readonly DeviceProviderEntry Corsair = new()
        {
            Name = "Corsair",
            IsEnabled = s => s.deviceCorsairEnabled,
            SetEnabled = (s, on) => s.deviceCorsairEnabled = on,
            Prepare = _ => ProviderSetup.Corsair(),
        };

        public static readonly DeviceProviderEntry CoolerMaster = new()
        {
            Name = "CoolerMaster",
            IsEnabled = s => s.deviceCoolermasterEnabled,
            SetEnabled = (s, on) => s.deviceCoolermasterEnabled = on,
            Prepare = _ => ProviderSetup.CoolerMaster(),
        };

        public static readonly DeviceProviderEntry Novation = new()
        {
            Name = "Novation",
            IsEnabled = s => s.deviceNovationEnabled,
            SetEnabled = (s, on) => s.deviceNovationEnabled = on,
            Prepare = _ => ProviderSetup.Novation(),
        };

        public static readonly DeviceProviderEntry Razer = new()
        {
            Name = "Razer",
            IsEnabled = s => s.deviceRazerEnabled,
            SetEnabled = (s, on) => s.deviceRazerEnabled = on,
            Prepare = ProviderSetup.Razer,
        };

        public static readonly DeviceProviderEntry Asus = new()
        {
            Name = "ASUS",
            IsEnabled = s => s.deviceAsusEnabled,
            SetEnabled = (s, on) => s.deviceAsusEnabled = on,
            Prepare = _ => ProviderSetup.Asus(),
        };

        public static readonly DeviceProviderEntry Msi = new()
        {
            Name = "MSI",
            IsEnabled = s => s.deviceMsiEnabled,
            SetEnabled = (s, on) => s.deviceMsiEnabled = on,
            Prepare = _ => ProviderSetup.Msi(),
        };

        public static readonly DeviceProviderEntry SteelSeries = new()
        {
            Name = "SteelSeries",
            IsEnabled = s => s.deviceSteelseriesEnabled,
            SetEnabled = (s, on) => s.deviceSteelseriesEnabled = on,
            Prepare = _ => ProviderSetup.SteelSeries(),
        };

        public static readonly DeviceProviderEntry Wooting = new()
        {
            Name = "Wooting",
            IsEnabled = s => s.deviceWootingEnabled,
            SetEnabled = (s, on) => s.deviceWootingEnabled = on,
            Prepare = _ => ProviderSetup.Wooting(),
        };

        public static readonly DeviceProviderEntry OpenRgb = new()
        {
            Name = "OpenRGB",
            IsEnabled = s => s.deviceOpenRGBEnabled,
            SetEnabled = (s, on) => s.deviceOpenRGBEnabled = on,
            Prepare = ProviderSetup.OpenRgb,
        };

        public static readonly DeviceProviderEntry Hue = new()
        {
            Name = "Hue",
            IsEnabled = s => s.deviceHueEnabled,
            SetEnabled = (s, on) => s.deviceHueEnabled = on,
            Prepare = ProviderSetup.Hue,
        };

        public static readonly DeviceProviderEntry PlayStation = new()
        {
            Name = "PlayStation",
            IsEnabled = s => s.devicePlayStationEnabled,
            SetEnabled = (s, on) => s.devicePlayStationEnabled = on,
            Prepare = _ => ProviderSetup.PlayStation(),
            NoDevicesHint = "No PlayStation controllers detected. Connect a DualShock 4 or DualSense over USB or Bluetooth and Chromatics picks it up. If one is connected already, check that HidHide does not hide it and that DS4Windows or reWASD does not hold it in exclusive mode.",
        };

        public static readonly DeviceProviderEntry Lifx = new()
        {
            Name = "LIFX",
            IsEnabled = s => s.deviceLifxEnabled,
            SetEnabled = (s, on) => s.deviceLifxEnabled = on,
            Prepare = ProviderSetup.Lifx,
        };

        public static readonly DeviceProviderEntry Nanoleaf = new()
        {
            Name = "Nanoleaf",
            IsEnabled = s => s.deviceNanoleafEnabled,
            SetEnabled = (s, on) => s.deviceNanoleafEnabled = on,
            Prepare = ProviderSetup.Nanoleaf,
        };

        public static readonly DeviceProviderEntry Yeelight = new()
        {
            Name = "Yeelight",
            IsEnabled = s => s.deviceYeelightEnabled,
            SetEnabled = (s, on) => s.deviceYeelightEnabled = on,
            Prepare = ProviderSetup.Yeelight,
        };

        public static readonly DeviceProviderEntry Qmk = new()
        {
            Name = "QMK",
            IsEnabled = s => s.deviceQmkRawHidEnabled,
            SetEnabled = (s, on) => s.deviceQmkRawHidEnabled = on,
            Prepare = ProviderSetup.Qmk,
        };

        public static readonly DeviceProviderEntry Alienware = new()
        {
            Name = "Alienware",
            IsEnabled = s => s.deviceAlienwareEnabled,
            SetEnabled = (s, on) => s.deviceAlienwareEnabled = on,
            Prepare = ProviderSetup.Alienware,
        };

        public static readonly DeviceProviderEntry DynamicLighting = new()
        {
            Name = "Dynamic Lighting",
            IsEnabled = s => s.deviceDynamicLightingEnabled,
            SetEnabled = (s, on) => s.deviceDynamicLightingEnabled = on,
            Prepare = _ => ProviderSetup.DynamicLighting(),
        };

        public static readonly DeviceProviderEntry Redragon = new()
        {
            Name = "Redragon",
            IsEnabled = s => s.deviceRedragonEnabled,
            SetEnabled = (s, on) => s.deviceRedragonEnabled = on,
            Prepare = _ => ProviderSetup.Redragon(),
        };

        public static readonly DeviceProviderEntry EVision = new()
        {
            Name = "EVision",
            IsEnabled = s => s.deviceEVisionEnabled,
            SetEnabled = (s, on) => s.deviceEVisionEnabled = on,
            Prepare = _ => ProviderSetup.EVision(),
        };

        /// <summary>In launch order.</summary>
        public static IReadOnlyList<DeviceProviderEntry> All { get; } =
        [
            Logitech, Corsair, CoolerMaster, Novation, Razer, Asus, Msi, SteelSeries, Wooting, OpenRgb,
            Hue, PlayStation, Lifx, Nanoleaf, Yeelight, Qmk, Alienware, DynamicLighting, Redragon, EVision,
        ];

        /// <summary>
        /// Loads in the background, after any change to the same provider that is
        /// still running. Loading a loaded provider does nothing.
        /// </summary>
        public static Task<ProviderLoad> Load(DeviceProviderEntry entry) => LoadGuarded(entry, _ => true);

        /// <summary>
        /// For launch. The setting is read when the turn comes, so a provider the
        /// user turns off while others are loading stays off.
        /// </summary>
        public static Task<ProviderLoad> LoadIfEnabled(DeviceProviderEntry entry) => LoadGuarded(entry, entry.IsEnabled);

        /// <summary>Waits its turn, like <see cref="Load"/>. Save the setting first, or launch can load it again.</summary>
        public static Task Unload(DeviceProviderEntry entry)
        {
            var unload = Task.CompletedTask;
            AssemblyLoadGuard.TryRun(entry.Name, () => unload = UnloadAsync(entry));
            return unload;
        }

        // Dynamic Lighting takes the devices over, but not before they are free.
        private static async Task UnloadAsync(DeviceProviderEntry entry)
        {
            await RGBController.Devices.RemoveAsync(entry.Name).ConfigureAwait(false);
            await RGBController.Devices.SearchAgainAsync(DynamicLighting.Name).ConfigureAwait(false);
        }

        /// <summary>
        /// Lets Dynamic Lighting decide again which devices are its own. Call it
        /// after a change to a setting that decides who controls a device.
        /// </summary>
        public static void ShareDevicesAgain() =>
            AssemblyLoadGuard.TryRun(DynamicLighting.Name, () => _ = RGBController.Devices.SearchAgainAsync(DynamicLighting.Name));

        public static void SaveEnabled(DeviceProviderEntry entry, bool enabled)
        {
            var settings = AppSettings.GetSettings();
            entry.SetEnabled(settings, enabled);
            AppSettings.SaveSettings(settings);

            // One that is turned off still has its devices until it is unloaded.
            if (enabled) ShareDevicesAgain();
        }

        private static Task<ProviderLoad> LoadGuarded(DeviceProviderEntry entry, Func<SettingsModel, bool> isWanted)
        {
            var load = Task.FromResult(new ProviderLoad(ProviderLoadState.Blocked));
            AssemblyLoadGuard.TryRun(entry.Name, () => load = LoadAsync(entry, isWanted));
            return load;
        }

        private static async Task<ProviderLoad> LoadAsync(DeviceProviderEntry entry, Func<SettingsModel, bool> isWanted)
        {
            var isNotSetUp = false;
            var result = await RGBController.Devices.AddAsync(entry.Name, () =>
            {
                var settings = AppSettings.GetSettings();
                var provider = isWanted(settings) ? entry.Prepare(settings) : null;
                isNotSetUp = provider == null;
                return provider;
            }).ConfigureAwait(false);

            if (result == null) return new ProviderLoad(isNotSetUp ? ProviderLoadState.NotSetUp : ProviderLoadState.Blocked);
            if (result.State != ProviderState.Ready) return new ProviderLoad(ProviderLoadState.Waiting, result.Devices.Length);

            if (result.Devices.IsEmpty && result.Problems.IsEmpty)
                Logger.WriteConsole(LoggerTypes.Devices, $"[{entry.Name}] {entry.NoDevicesHint ?? "loaded but reported no devices."}", forwardToSentry: false);
            return new ProviderLoad(ProviderLoadState.Loaded, result.Devices.Length);
        }
    }
}
