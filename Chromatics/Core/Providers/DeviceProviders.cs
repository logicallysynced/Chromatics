using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.PlayStation;
using Chromatics.Helpers;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;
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
            FindProblem = ProviderSetup.FindOpenRgbProblem,
        };

        public static readonly DeviceProviderEntry Hue = new()
        {
            Name = "Hue",
            IsEnabled = s => s.deviceHueEnabled,
            SetEnabled = (s, on) => s.deviceHueEnabled = on,
            Prepare = ProviderSetup.Hue,
            RestoresLights = true,
        };

        public static readonly DeviceProviderEntry PlayStation = new()
        {
            Name = "PlayStation",
            IsEnabled = s => s.devicePlayStationEnabled,
            SetEnabled = (s, on) => s.devicePlayStationEnabled = on,
            Prepare = _ => ProviderSetup.PlayStation(),
            AfterLoad = () => PlayStationProviderHooks.EmitPostLoadHints(),
        };

        public static readonly DeviceProviderEntry Lifx = new()
        {
            Name = "LIFX",
            IsEnabled = s => s.deviceLifxEnabled,
            SetEnabled = (s, on) => s.deviceLifxEnabled = on,
            Prepare = ProviderSetup.Lifx,
            RestoresLights = true,
        };

        public static readonly DeviceProviderEntry Nanoleaf = new()
        {
            Name = "Nanoleaf",
            IsEnabled = s => s.deviceNanoleafEnabled,
            SetEnabled = (s, on) => s.deviceNanoleafEnabled = on,
            Prepare = ProviderSetup.Nanoleaf,
            RestoresLights = true,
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
        /// Loads on the calling thread, or queues behind a change to the same
        /// provider that is still running. Loading a loaded provider does nothing.
        /// </summary>
        public static Task<ProviderLoad> Load(DeviceProviderEntry entry) =>
            TakeTurn(entry, () => LoadGuarded(entry));

        /// <summary>
        /// For launch. The setting is read when the turn comes, so a provider the
        /// user turns off while others are loading stays off.
        /// </summary>
        public static Task<ProviderLoad> LoadIfEnabled(DeviceProviderEntry entry) =>
            TakeTurn(entry, () => entry.IsEnabled(AppSettings.GetSettings())
                ? LoadGuarded(entry)
                : new ProviderLoad(ProviderLoadState.NotSetUp));

        /// <summary>For providers that search the network or talk to each light in turn.</summary>
        public static Task<ProviderLoad> LoadInBackground(DeviceProviderEntry entry) =>
            TakeTurn(entry, () => LoadGuarded(entry), alwaysQueue: true);

        /// <summary>Waits its turn, like <see cref="Load"/>. Save the setting first, or launch can load it again.</summary>
        public static Task Unload(DeviceProviderEntry entry) =>
            TakeTurn(entry, () => AssemblyLoadGuard.TryRun(entry.Name, () => UnloadNow(entry)));

        /// <summary>
        /// For exit. A light that connects after the others were put back would
        /// keep the colour Chromatics gave it.
        /// </summary>
        public static bool FinishPending(IEnumerable<DeviceProviderEntry> entries, TimeSpan limit)
        {
            var pending = new List<(string Name, Task Change)>();
            foreach (var entry in entries)
            {
                lock (entry.Gate)
                    if (!entry.LastChange.IsCompleted) pending.Add((entry.Name, entry.LastChange));
            }

            if (Task.WhenAll(pending.Select(p => p.Change)).Wait(limit)) return true;

            var late = string.Join(", ", pending.Where(p => !p.Change.IsCompleted).Select(p => p.Name));
            Logger.WriteConsole(LoggerTypes.Devices, $"Gave up waiting for {late} to finish connecting. Some lights may keep their last colour.");
            return false;
        }

        public static void SaveEnabled(DeviceProviderEntry entry, bool enabled)
        {
            var settings = AppSettings.GetSettings();
            entry.SetEnabled(settings, enabled);
            AppSettings.SaveSettings(settings);
        }

        public static bool RestoresLights(object provider) =>
            All.Any(entry => entry.RestoresLights && ReferenceEquals(entry.Current, provider));

        /// <summary>The Logitech SDK starts only while G HUB is running.</summary>
        public static bool IsGHubMissing(Exception error) =>
            error?.Message.Contains("Failed to initialize Logitech-SDK", StringComparison.OrdinalIgnoreCase) == true;

        // Two changes to one provider at once can dispose it halfway through a
        // load, and it then stays registered without working.
        private static Task<T> TakeTurn<T>(DeviceProviderEntry entry, Func<T> change, bool alwaysQueue = false)
        {
            var turn = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (entry.Gate)
            {
                var previous = entry.LastChange;
                entry.LastChange = turn.Task;
                if (alwaysQueue || !previous.IsCompleted)
                {
                    previous.ContinueWith(_ => Run(), TaskScheduler.Default);
                    return turn.Task;
                }
            }

            Run();
            return turn.Task;

            void Run()
            {
                try { turn.SetResult(change()); }
                catch (Exception ex) { turn.SetException(ex); }
            }
        }

        private static ProviderLoad LoadGuarded(DeviceProviderEntry entry)
        {
            var load = new ProviderLoad(ProviderLoadState.Blocked);
            AssemblyLoadGuard.TryRun(entry.Name, () => load = LoadNow(entry));
            return load;
        }

        private static ProviderLoad LoadNow(DeviceProviderEntry entry)
        {
            // Setting up again would replace the connections a running provider uses.
            if (entry.Current is IRGBDeviceProvider running && RGBController.GetDeviceProviders().Contains(running))
                return entry.LastLoad with { Devices = running.Devices.Count() };

            if (entry.Prepare(AppSettings.GetSettings()) is not IRGBDeviceProvider provider)
                return new ProviderLoad(ProviderLoadState.NotSetUp);

            entry.Current = provider;
            RGBController.LoadDeviceProvider(provider, out var error);
            error ??= entry.FindProblem?.Invoke();
            entry.AfterLoad?.Invoke();

            return entry.LastLoad = new ProviderLoad(error == null ? ProviderLoadState.Loaded : ProviderLoadState.Failed,
                provider.Devices.Count(), error);
        }

        private static void UnloadNow(DeviceProviderEntry entry)
        {
            if (entry.Current is not IRGBDeviceProvider provider) return;

            entry.Current = null;
            RGBController.UnloadDeviceProvider(provider);

            // A provider that threw while loading was never registered, so the
            // call above skips it. Without this its broken instance is reused.
            provider.Dispose();
        }
    }
}
