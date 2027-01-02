using Chromatics.Enums;
using Chromatics.Helpers;
using Chromatics.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Chromatics.Core
{
    public static class AppSettings
    {
        private static SettingsModel _settings = new SettingsModel();

        public static readonly string currentMappingLayerVersion = "2";

        // Fires after the keyboard layout setting changes so visuals (virtual
        // keyboard in Mappings, effect grids) can rebuild on the UI thread.
        // The event args carry the transition so subscribers can remap stored
        // per-LedId state (e.g. layer key assignments) between layouts.
        public static event EventHandler<KeyboardLayoutChangedEventArgs> KeyboardLayoutChanged;

        public static void RaiseKeyboardLayoutChanged(KeyboardLocalization oldLayout, KeyboardLocalization newLayout, bool remapLayers = true)
        {
            KeyboardLayoutChanged?.Invoke(null, new KeyboardLayoutChangedEventArgs(oldLayout, newLayout, remapLayers));
        }

        public static void Startup()
        {
            //Load Settings
            if (LoadSettings())
            {
                Logger.WriteConsole(LoggerTypes.System, $"Loaded settings from settings.chromatics4");

            }
            else
            {
                Logger.WriteConsole(LoggerTypes.System, @"No settings file found. Creating default settings..");
                SaveSettings(_settings);
            }

            WarnAboutAddresses(_settings);

            DedupeAdoptedDeviceLists(_settings);

            // BrightnessCorrection implements an RGB.NET interface, so
            // referencing it forces RGB.NET.Core.dll to load at JIT time. On
            // App Control machines that DLL can be blocked (CHROMATICS-19).
            // The reference must stay inside the lambda: a lambda body is a
            // separate method whose JIT failure surfaces at the guarded
            // invocation, whereas a reference in Startup's own body faults
            // while Startup itself compiles, before any catch exists.
            var brightness = _settings.globalbrightness;
            AssemblyLoadGuard.TryRun("Global brightness", () =>
            {
                Chromatics.Extensions.RGB.NET.ColorCorrections.BrightnessCorrection.Global.BrightnessPercent = brightness;
            });
        }

        // A device persisted twice in an adopted list crashes dictionary
        // builds downstream and hydrates two IRGBDevice instances for one
        // physical bulb (CHROMATICS-1C). Healing once at load, keyed by each
        // provider's identity field with the newest entry winning, covers
        // every consumer; the next save persists the deduplicated lists.
        private static void DedupeAdoptedDeviceLists(SettingsModel settings)
        {
            if (settings.deviceLifxAdoptedDevices is { Count: > 1 })
                settings.deviceLifxAdoptedDevices = settings.deviceLifxAdoptedDevices
                    .GroupBy(d => d.Mac, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.Last()).ToList();

            if (settings.deviceHueAdoptedDevices is { Count: > 1 })
                settings.deviceHueAdoptedDevices = settings.deviceHueAdoptedDevices
                    .GroupBy(d => d.LightId)
                    .Select(g => g.Last()).ToList();

            if (settings.deviceYeelightAdoptedDevices is { Count: > 1 })
                settings.deviceYeelightAdoptedDevices = settings.deviceYeelightAdoptedDevices
                    .GroupBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.Last()).ToList();

            if (settings.deviceNanoleafAdoptedDevices is { Count: > 1 })
                settings.deviceNanoleafAdoptedDevices = settings.deviceNanoleafAdoptedDevices
                    .GroupBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.Last()).ToList();
        }

        // These can only be wrong if someone edited the file. The value stays as
        // it is, so the warning comes back until it is corrected.
        private static void WarnAboutAddresses(SettingsModel settings)
        {
            foreach (var (name, value) in new[]
            {
                (nameof(settings.openRgbServerIp), settings.openRgbServerIp),
                (nameof(settings.deviceHueBridgeIP), settings.deviceHueBridgeIP),
            })
            {
                if (string.IsNullOrWhiteSpace(value) || System.Net.IPAddress.TryParse(value.Trim(), out _)) continue;
                Logger.WriteConsole(LoggerTypes.Error,
                    $"[Settings] The address '{value}' for {name} in settings.chromatics4 is not valid. Edit the file to correct it.", forwardToSentry: false);
            }
        }

        public static SettingsModel GetSettings()
        {
            return _settings;
        }

        public static bool LoadSettings()
        {
            if (FileOperationsHelper.LoadSettings() is not { } settings) return false;
            ResetUnknownValues(settings);
            _settings = settings;
            return true;
        }

        // A newer version can save a language or theme this one does not have.
        private static void ResetUnknownValues(SettingsModel settings)
        {
            var defaults = new SettingsModel();
            foreach (var property in typeof(SettingsModel).GetProperties().Where(p => p.PropertyType.IsEnum))
            {
                if (!Enum.IsDefined(property.PropertyType, property.GetValue(settings)))
                    property.SetValue(settings, property.GetValue(defaults));
            }
        }

        private static readonly DelayedSave _delayedSave = new(() => SaveSettings(_settings));

        /// <summary>Saves shortly, once the user stops changing things.</summary>
        public static void SaveSoon() => _delayedSave.Request();

        public static bool SaveSettings(SettingsModel settings)
        {
            _settings = settings;
            FileOperationsHelper.SaveSettings(_settings);
            return true;
        }
    }

    public sealed class KeyboardLayoutChangedEventArgs : EventArgs
    {
        public KeyboardLocalization OldLayout { get; }
        public KeyboardLocalization NewLayout { get; }

        // True when the user agreed to move Highlight and Keybinds layers along
        // with their letters.
        public bool RemapLayers { get; }

        public KeyboardLayoutChangedEventArgs(KeyboardLocalization oldLayout, KeyboardLocalization newLayout, bool remapLayers = true)
        {
            OldLayout = oldLayout;
            NewLayout = newLayout;
            RemapLayers = remapLayers;
        }
    }
}
