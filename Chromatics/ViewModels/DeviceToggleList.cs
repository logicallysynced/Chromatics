using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Chromatics.Core;
using Chromatics.Core.Providers;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.Alienware;
using Chromatics.Extensions.RGB.NET.Devices.DynamicLighting;
using Chromatics.Localization;
using Chromatics.Models;
using Chromatics.Views;
using Chromatics.Views.Dialogs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Chromatics.ViewModels
{
    /// <summary>
    /// The provider tiles in Settings. Loading belongs to
    /// <see cref="DeviceProviders"/>; this adds the windows each one shows.
    /// </summary>
    /// <param name="showMessage">Shows a translated title and body.</param>
    public sealed class DeviceToggleList(Func<string, string, Task> showMessage)
    {
        public DeviceToggleList() : this(DialogService.ShowAsync) { }

        public IEnumerable<DeviceToggleItem> Build() =>
        [
            Toggle(DeviceProviders.Razer, "Razer", "Enable/disable Razer device library. Default: Enabled"),
            Toggle(DeviceProviders.Logitech, "Logitech", "Enable/disable Logitech device library. Requires Logitech G HUB to be running. Default: Enabled", () => TurnOnLogitech(DeviceProviders.Logitech)),
            Toggle(DeviceProviders.Corsair, "Corsair", "Enable/disable Corsair device library. Default: Enabled"),
            Toggle(DeviceProviders.CoolerMaster, "CoolerMaster", "Enable/disable Coolermaster device library. Default: Enabled"),
            Toggle(DeviceProviders.SteelSeries, "SteelSeries", "Enable/disable SteelSeries device library. Default: Enabled"),
            Toggle(DeviceProviders.Asus, "ASUS", "Enable/disable ASUS device library. Default: Enabled"),
            Toggle(DeviceProviders.Msi, "MSI", "Enable/disable MSI device library. Default: Enabled"),
            Toggle(DeviceProviders.Wooting, "Wooting", "Enable/disable Wooting device library. Default: Enabled"),
            Toggle(DeviceProviders.Novation, "Novation", "Enable/disable Novation device library. Default: Enabled"),
            Toggle(DeviceProviders.OpenRgb, "OpenRGB", "Enable/disable OpenRGB device library. Requires the OpenRGB SDK server to be running (OpenRGB -> Settings -> SDK Server -> Start at Application Start). Default: Disabled", () => TurnOnOpenRgb(DeviceProviders.OpenRgb)),
            Toggle(DeviceProviders.PlayStation, "PlayStation", "Enable/disable PlayStation controller lighting (DualShock 4 / DualSense over USB or Bluetooth). Default: Disabled"),
            Toggle(DeviceProviders.Hue, "Hue", "Enable/disable Philips HUE device library. Default: Disabled", TurnOnHue),
            Toggle(DeviceProviders.Lifx, "LIFX", "Enable/disable LIFX device library (LAN protocol). Default: Disabled", TurnOnLifx),
            Toggle(DeviceProviders.Qmk, "QMK (Beta)", "[BETA] Enable/disable QMK Raw HID keyboard support. Auto-adopts any QMK-compatible keyboard with Raw HID enabled (covers NovelKeys, KBDFans, Drop, GMMK, Glorious, and other custom QMK boards). Default: Disabled", TurnOnQmk),
            Toggle(DeviceProviders.Yeelight, "Yeelight (Beta)", "[BETA] Enable/disable Yeelight LAN device support. Discovers Yeelight bulbs, light strips, lamps, and ceiling lights on your LAN (requires LAN Control enabled in the Yeelight / Mi Home app). Default: Disabled", TurnOnYeelight),
            Toggle(DeviceProviders.Nanoleaf, "Nanoleaf (Beta)", "[BETA] Enable/disable Nanoleaf smart-light support. Pairs Nanoleaf controllers (Shapes, Canvas, Elements, Lines, Aurora) over your LAN - each controller needs a one-time button-press pairing. Essentials bulbs and strips are not supported. Default: Disabled", TurnOnNanoleaf),
            Toggle(DeviceProviders.Alienware, "Alienware (Beta)", "[BETA] Enable/disable Alienware AlienFX device support. Auto-adopts any AlienFX-capable Alienware or Dell G-series chassis, notebook keyboard, or external keyboard discovered on the HID bus. Default: Disabled", TurnOnAlienware),
            Toggle(DeviceProviders.Redragon, "Redragon (Beta)", "[BETA] Enable/disable Redragon mouse device support.", TurnOnRedragon),
            Toggle(DeviceProviders.EVision, "EVision (Beta)", "[BETA] Enable/disable support for Glorious, Redragon, and other EVision-family keyboards.", TurnOnEVision),
            // Background control needs Windows 11, so the tile is greyed out before it.
            Toggle(DeviceProviders.DynamicLighting, "Windows Dynamic Lighting (Beta)", "[BETA] Enable/disable the Windows Dynamic Lighting provider. Requires Windows 11. Picks up any device Windows lists in Settings -> Personalization -> Dynamic Lighting (Razer, Logitech G LIGHTSYNC, ASUS ROG, HyperX, MSI, SteelSeries, HP/Omen). Default: Disabled", TurnOnDynamicLighting,
                isAvailable: OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)),
        ];

        public DeviceToggleItem Toggle(DeviceProviderEntry provider, string label, string tooltip,
            Func<Task<bool>> turnOn = null, bool isAvailable = true)
        {
            return new DeviceToggleItem(label, tooltip, provider.IsEnabled(AppSettings.GetSettings()),
                async () =>
                {
                    await ShowOverlapWarningAsync(label);
                    return await (turnOn?.Invoke() ?? TurnOn(provider));
                },
                () =>
                {
                    TurnBackOff(provider);
                    Logger.WriteConsole(LoggerTypes.Devices, $"[{provider.Name}] Provider disabled");
                },
                isAvailable);
        }

        // A provider that reports an error stays on, so it loads next launch once
        // the user has started the vendor app. A blocked library never will.
        private static async Task<bool> TurnOn(DeviceProviderEntry provider)
        {
            if ((await DeviceProviders.Load(provider)).State == ProviderLoadState.Blocked) return false;

            DeviceProviders.SaveEnabled(provider, true);
            return true;
        }

        private static bool TurnBackOff(DeviceProviderEntry provider)
        {
            DeviceProviders.SaveEnabled(provider, false);
            _ = DeviceProviders.Unload(provider);
            return false;
        }

        public async Task<bool> TurnOnLogitech(DeviceProviderEntry provider)
        {
            var load = await DeviceProviders.Load(provider);
            if (load.State == ProviderLoadState.Blocked) return false;

            if (DeviceProviders.IsGHubMissing(load.Error))
            {
                TurnBackOff(provider);
                await ShowAsync("Logitech G HUB not detected",
                    "Chromatics couldn't load the Logitech LightSync SDK. The SDK only loads while Logitech G HUB is running. Open G HUB on this machine, then re-enable the Logitech provider. If G HUB is already open, try restarting it.");
                return false;
            }

            DeviceProviders.SaveEnabled(provider, true);
            return true;
        }

        public async Task<bool> TurnOnOpenRgb(DeviceProviderEntry provider)
        {
            var server = ProviderSetup.OpenRgbServer(AppSettings.GetSettings());
            Logger.WriteConsole(LoggerTypes.Devices, $"[OpenRGB] Connecting to SDK server at {server}...");

            var load = await DeviceProviders.Load(provider);
            if (load.State == ProviderLoadState.Blocked) return false;

            if (load.Error != null)
            {
                TurnBackOff(provider);
                Logger.WriteConsole(LoggerTypes.Error, $"[OpenRGB] Connection to {server} failed: {load.Error.Message}", forwardToSentry: false);
                await ShowAsync("OpenRGB SDK server unreachable",
                    "Chromatics couldn't reach the OpenRGB SDK server. Open OpenRGB on the host machine, go to Settings -> SDK Server, and enable 'Start at Application Start'. To target a remote server, set openRgbServerIp in settings.chromatics4 (Chromatics %AppData% folder).");
                return false;
            }

            if (load.Devices == 0)
            {
                TurnBackOff(provider);
                Logger.WriteConsole(LoggerTypes.Devices, $"[OpenRGB] Connected to {server} but no devices are configured in OpenRGB. Add devices in OpenRGB before enabling this provider.");
                await ShowAsync("No OpenRGB devices found",
                    "Chromatics connected to the OpenRGB SDK server but it reports no devices. Open OpenRGB on the host machine, confirm at least one device shows up there, then enable this provider again.");
                return false;
            }

            Logger.WriteConsole(LoggerTypes.Devices, $"[OpenRGB] Connected to {server} - {load.Devices} device(s) adopted");
            DeviceProviders.SaveEnabled(provider, true);
            return true;
        }

        private async Task<bool> TurnOnHue()
        {
            var settings = AppSettings.GetSettings();

            var bridge = new HueBridgeDialog(settings.deviceHueBridgeIP);
            await ShowWindowAsync(bridge);
            if (!bridge.BridgeConfigured) return false;

            settings.deviceHueBridgeIP = bridge.BridgeIp;
            if (!string.IsNullOrEmpty(bridge.BridgeKey))
                settings.deviceHueBridgeClientKey = bridge.BridgeKey;

            // Grouped because a saved list can hold the same light twice (CHROMATICS-1C).
            var adopted = (settings.deviceHueAdoptedDevices ?? [])
                .GroupBy(d => d.LightId)
                .ToDictionary(g => g.Key, g => g.Last());

            var lights = new HueAdoptionDialog(settings.deviceHueBridgeIP, settings.deviceHueBridgeClientKey, adopted);
            await ShowWindowAsync(lights);
            if (!lights.Saved || !(lights.SelectedDevices?.Count > 0)) return false;

            settings.deviceHueAdoptedDevices = lights.SelectedDevices;
            return ConnectInBackground(DeviceProviders.Hue);
        }

        private async Task<bool> TurnOnLifx()
        {
            var settings = AppSettings.GetSettings();
            var adopted = (settings.deviceLifxAdoptedDevices ?? [])
                .GroupBy(d => d.Mac, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);

            var lights = new LifxAdoptionDialog(adopted);
            await ShowWindowAsync(lights);
            if (!lights.Saved || !(lights.SelectedDevices?.Count > 0)) return false;

            settings.deviceLifxAdoptedDevices = lights.SelectedDevices;
            return ConnectInBackground(DeviceProviders.Lifx);
        }

        private async Task<bool> TurnOnYeelight()
        {
            var settings = AppSettings.GetSettings();
            var adopted = (settings.deviceYeelightAdoptedDevices ?? [])
                .GroupBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);

            var lights = new YeelightAdoptionDialog(adopted);
            await ShowWindowAsync(lights);
            if (!lights.Saved || !(lights.SelectedDevices?.Count > 0)) return false;

            settings.deviceYeelightAdoptedDevices = lights.SelectedDevices;
            return ConnectInBackground(DeviceProviders.Yeelight);
        }

        private async Task<bool> TurnOnNanoleaf()
        {
            var settings = AppSettings.GetSettings();

            var walls = new NanoleafAdoptionDialog(settings.deviceNanoleafAdoptedDevices ?? []);
            await ShowWindowAsync(walls);
            if (!walls.Saved || !(walls.SelectedDevices?.Count > 0)) return false;

            settings.deviceNanoleafAdoptedDevices = walls.SelectedDevices;
            return ConnectInBackground(DeviceProviders.Nanoleaf);
        }

        // Connecting to every light takes seconds, so the tile does not wait for it.
        public static bool ConnectInBackground(DeviceProviderEntry provider)
        {
            DeviceProviders.SaveEnabled(provider, true);
            _ = DeviceProviders.LoadInBackground(provider);
            return true;
        }

        private async Task<bool> TurnOnQmk()
        {
            Logger.WriteConsole(LoggerTypes.Devices, "[QMK] Scanning for QMK-compatible keyboards on the USB bus...");

            var turnedOn = await Task.Run(async () =>
            {
                var found = ProviderSetup.FindQmkKeyboards();
                if (found.Count == 0) return false;

                AppSettings.GetSettings().deviceQmkRawHidAdoptedDevices = found;
                return await TurnOn(DeviceProviders.Qmk);
            });

            if (!turnedOn)
            {
                await ShowAsync("No QMK Keyboards Found",
                    "Chromatics didn't detect any QMK keyboards. Make sure your keyboard is plugged in over USB and that its firmware has Raw HID enabled (the default for any VIA-compatible build). If VIA, Vial, or OpenRGB is running, close it before enabling this provider - they hold the Raw HID interface exclusively. See the console for the full list of detected HID devices.");
                return false;
            }

            if (!AppSettings.GetSettings().qmkOpenRgbHintShown)
                await ShowHintAsync(() => new QmkOpenRgbHintDialog());
            return true;
        }

        private async Task<bool> TurnOnAlienware()
        {
            Logger.WriteConsole(LoggerTypes.Devices, "[Alienware] Scanning for AlienFX devices on the HID bus...");

            var turnedOn = await Task.Run(async () =>
            {
                var found = ProviderSetup.FindAlienware();
                if (found.Count == 0) return false;

                var settings = AppSettings.GetSettings();
                var present = HidSharp.DeviceList.Local.GetHidDevices().Select(h => h.DevicePath).ToList();
                settings.deviceAlienwareAdoptedDevices =
                    AlienwareDeviceMatcher.Merge(settings.deviceAlienwareAdoptedDevices, found, present);
                return await TurnOn(DeviceProviders.Alienware);
            });

            if (!turnedOn)
                await ShowAsync("No Alienware Devices Found",
                    "Chromatics didn't detect any AlienFX hardware on this PC. Make sure you're on an Alienware (or Dell G-series) machine with AlienFX lighting. If Alienware Command Center or another AlienFX tool is running, close it before enabling this provider - they hold the HID interface exclusively.");
            return turnedOn;
        }

        private async Task<bool> TurnOnRedragon()
        {
            Logger.WriteConsole(LoggerTypes.Devices, "[Redragon] Scanning for Redragon mice on the HID bus...");

            var turnedOn = await Task.Run(async () =>
                Extensions.RGB.NET.Devices.Redragon.Protocol.RedragonDiscovery.Discover().Count > 0
                && await TurnOn(DeviceProviders.Redragon));

            if (!turnedOn)
                await ShowAsync("No Redragon Devices Found",
                    "Chromatics didn't detect any Redragon mice on this PC. Make sure your mouse is plugged in directly (not through a hub that strips vendor-defined HID interfaces) and that no other lighting app (OpenRGB, Razer Synapse, the Redragon utility) is holding the HID interface exclusively.");
            return turnedOn;
        }

        private async Task<bool> TurnOnEVision()
        {
            Logger.WriteConsole(LoggerTypes.Devices, "[EVision] Scanning for EVision-family keyboards on the HID bus...");

            var turnedOn = await Task.Run(async () =>
                Extensions.RGB.NET.Devices.EVision.Protocol.EVisionDiscovery.Discover().Count > 0
                && await TurnOn(DeviceProviders.EVision));

            if (!turnedOn)
            {
                await ShowAsync("No EVision Keyboards Found",
                    "Chromatics didn't detect any EVision-family keyboards on this PC. Plug the keyboard in directly (not through a hub that strips vendor-defined HID interfaces) and close any other lighting app holding the HID interface (OpenRGB, the vendor utility).");
                return false;
            }

            if (!AppSettings.GetSettings().eVisionFlashHintShown)
                await ShowHintAsync(() => new EVisionFlashHintDialog());
            return true;
        }

        private async Task<bool> TurnOnDynamicLighting()
        {
            // Windows gives a process its identity when it starts, so background
            // lighting begins after the next restart. Turning the provider off
            // keeps the registration, or turning it back on would need one too.
            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
                await SparsePackageRegistrar.EnsureRegisteredAsync();

            if (!AppSettings.GetSettings().dynamicLightingHintShown)
                await ShowHintAsync(() => new DynamicLightingHintDialog());

            var load = await DeviceProviders.Load(DeviceProviders.DynamicLighting);
            if (load.State == ProviderLoadState.Blocked) return false;

            if (load.Devices == 0)
            {
                TurnBackOff(DeviceProviders.DynamicLighting);
                await ShowAsync("No Dynamic Lighting devices found",
                    "Chromatics didn't detect any Dynamic Lighting devices on this PC. Open Settings -> Personalization -> Dynamic Lighting in Windows and check that at least one compatible device is listed there. If your hardware is listed but Chromatics still doesn't see it, it may be hidden by an enabled vendor provider conflict; Settings -> Advanced has a toggle to control that.");
                return false;
            }

            DeviceProviders.SaveEnabled(DeviceProviders.DynamicLighting, true);
            return true;
        }

        /// <summary>
        /// Warns when a vendor provider and Dynamic Lighting can drive the same
        /// hardware. Does nothing for any other provider.
        /// </summary>
        public async Task ShowOverlapWarningAsync(string label)
        {
            try
            {
                var conflicts = OverlapsFor(label, AppSettings.GetSettings());
                if (conflicts.Count == 0) return;

                var body = LocalizationService.Instance["{0} overlaps with {1}. Both providers may try to control the same physical devices on this PC. To prevent flickering, the existing vendor SDK takes priority on overlapping devices and Dynamic Lighting silently skips them; you can override per device from the Mappings tab."];
                await showMessage(LocalizationService.Instance["Provider conflict"],
                    string.Format(body, label, string.Join(", ", conflicts)));
            }
            catch { /* only advice, so it never stops a provider turning on */ }
        }

        public static IReadOnlyList<string> OverlapsFor(string label, SettingsModel settings)
        {
            if (label.Contains("Dynamic Lighting", StringComparison.OrdinalIgnoreCase))
                return DynamicLightingVendorOverlap.GetEnabledOverlappingVendorNames(settings);

            return settings.deviceDynamicLightingEnabled && DynamicLightingVendorOverlap.IsOverlappingVendorName(label)
                ? ["Dynamic Lighting"]
                : [];
        }

        private Task ShowAsync(string title, string body) =>
            showMessage(LocalizationService.Instance[title], LocalizationService.Instance[body]);

        private static async Task ShowWindowAsync(Window window)
        {
            if (MainWindow() is { } owner) await window.ShowDialog(owner);
            else window.Show();
        }

        private static async Task ShowHintAsync(Func<Window> hint)
        {
            try { await ShowWindowAsync(hint()); }
            catch { /* only a hint, so it never stops a provider turning on */ }
        }

        private static Window MainWindow() =>
            (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
    }
}
