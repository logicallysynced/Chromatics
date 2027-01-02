using Avalonia.Controls.ApplicationLifetimes;
using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions;
using Chromatics.Localization;
using Chromatics.Layers;
using Chromatics.Models;
using Chromatics.Helpers;
using Chromatics.Views;
using Chromatics.Views.Dialogs;
using Microsoft.VisualBasic.FileIO;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Chromatics.ViewModels
{
    public sealed class SettingsViewModel : ViewModelBase, IDisposable
    {
        public ObservableCollection<DeviceToggleItem> DeviceToggles { get; } = new();
        public ObservableCollection<ThemeOption> ThemeOptions { get; } = new();
        public ObservableCollection<LanguageOption> LanguageOptions { get; } = new();
        public ObservableCollection<KeyboardLayoutOption> KeyboardLayoutOptions { get; } = new();

        public SettingsViewModel()
        {
            var s = AppSettings.GetSettings();

            _winStart = s.winstart;
            _minimizeTray = s.minimizetray;
            _trayOnStartup = s.trayonstartup;
            _checkUpdates = s.checkupdates;
            _betaChannel = s.betaChannel;
            _alwaysRunAsAdmin = s.alwaysRunAsAdmin;
            _enableCrashReports = s.enableCrashReports;
            _dynamicLightingBypassConflictCheck = s.dynamicLightingBypassConflictCheck;
            _closeWithGame = s.closeWithGame;
            _idleRefreshWhenDisconnected = s.idleRefreshWhenDisconnected;
            _releaseDevicesWhenDisconnected = s.releaseDevicesWhenDisconnected;
            _globalBrightness = s.globalbrightness;

            foreach (var t in Enum.GetValues(typeof(Theme)).Cast<Theme>())
                ThemeOptions.Add(new ThemeOption(t));
            _selectedTheme = ThemeOptions.First(o => o.Value == s.systemTheme);

            foreach (var l in Enum.GetValues(typeof(Language)).Cast<Language>())
                LanguageOptions.Add(new LanguageOption(l, l.GetDisplayName()));
            _selectedLanguage = LanguageOptions.First(o => o.Value == s.systemLanguage);

            foreach (var k in Enum.GetValues(typeof(KeyboardLocalization)).Cast<KeyboardLocalization>())
                KeyboardLayoutOptions.Add(new KeyboardLayoutOption(k, k.ToString().ToUpper()));
            _selectedKeyboardLayout = KeyboardLayoutOptions.First(o => o.Value == s.keyboardLayout);

            _keyboardShapeIndex = Enum.IsDefined(s.keyboardShape) ? (int)s.keyboardShape : 0;

            foreach (var toggle in new DeviceToggleList().Build())
                DeviceToggles.Add(toggle);

            LocalizationService.Instance.PropertyChanged += OnLocaleChanged;
        }

        private void OnLocaleChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(LocalizationService.Version)) return;
            foreach (var theme in ThemeOptions) theme.RefreshName();
        }

        public void Dispose() => LocalizationService.Instance.PropertyChanged -= OnLocaleChanged;

        private bool _winStart;
        public bool WinStart
        {
            get => _winStart;
            set
            {
                if (SetProperty(ref _winStart, value))
                {
                    var s = AppSettings.GetSettings();
                    s.winstart = value;
                    WindowsStartup.Set(value);
                    AppSettings.SaveSettings(s);
                }
            }
        }

        private bool _minimizeTray;
        public bool MinimizeTray
        {
            get => _minimizeTray;
            set
            {
                if (SetProperty(ref _minimizeTray, value))
                {
                    var s = AppSettings.GetSettings();
                    s.minimizetray = value;
                    AppSettings.SaveSettings(s);
                }
            }
        }

        private bool _trayOnStartup;
        public bool TrayOnStartup
        {
            get => _trayOnStartup;
            set
            {
                if (SetProperty(ref _trayOnStartup, value))
                {
                    var s = AppSettings.GetSettings();
                    s.trayonstartup = value;
                    AppSettings.SaveSettings(s);
                }
            }
        }

        private bool _checkUpdates;
        public bool CheckUpdates
        {
            get => _checkUpdates;
            set
            {
                if (SetProperty(ref _checkUpdates, value))
                {
                    var s = AppSettings.GetSettings();
                    s.checkupdates = value;
                    AppSettings.SaveSettings(s);
                }
            }
        }

        private bool _betaChannel;
        public bool BetaChannel
        {
            get => _betaChannel;
            set
            {
                if (SetProperty(ref _betaChannel, value))
                {
                    var s = AppSettings.GetSettings();
                    s.betaChannel = value;
                    AppSettings.SaveSettings(s);
                }
            }
        }

        private bool _alwaysRunAsAdmin;
        public bool AlwaysRunAsAdmin
        {
            get => _alwaysRunAsAdmin;
            set
            {
                if (SetProperty(ref _alwaysRunAsAdmin, value))
                {
                    var s = AppSettings.GetSettings();
                    s.alwaysRunAsAdmin = value;
                    AppSettings.SaveSettings(s);
                }
            }
        }

        private bool _enableCrashReports;
        public bool EnableCrashReports
        {
            get => _enableCrashReports;
            set
            {
                if (SetProperty(ref _enableCrashReports, value))
                {
                    var s = AppSettings.GetSettings();
                    s.enableCrashReports = value;
                    AppSettings.SaveSettings(s);
                    Chromatics.Core.SentryService.ApplyConsent(value);
                }
            }
        }

        private bool _dynamicLightingBypassConflictCheck;
        public bool DynamicLightingBypassConflictCheck
        {
            get => _dynamicLightingBypassConflictCheck;
            set
            {
                if (SetProperty(ref _dynamicLightingBypassConflictCheck, value))
                {
                    var s = AppSettings.GetSettings();
                    s.dynamicLightingBypassConflictCheck = value;
                    AppSettings.SaveSettings(s);
                    Chromatics.Core.Providers.DeviceProviders.ShareDevicesAgain();
                }
            }
        }

        private bool _closeWithGame;
        public bool CloseWithGame
        {
            get => _closeWithGame;
            set
            {
                if (SetProperty(ref _closeWithGame, value))
                {
                    var s = AppSettings.GetSettings();
                    s.closeWithGame = value;
                    AppSettings.SaveSettings(s);
                }
            }
        }

        private bool _idleRefreshWhenDisconnected;
        public bool IdleRefreshWhenDisconnected
        {
            get => _idleRefreshWhenDisconnected;
            set
            {
                if (SetProperty(ref _idleRefreshWhenDisconnected, value))
                {
                    var s = AppSettings.GetSettings();
                    s.idleRefreshWhenDisconnected = value;
                    AppSettings.SaveSettings(s);
                    RGBController.ReapplyIdleUpdateRate();
                }
            }
        }

        private bool _releaseDevicesWhenDisconnected;
        public bool ReleaseDevicesWhenDisconnected
        {
            get => _releaseDevicesWhenDisconnected;
            set
            {
                if (SetProperty(ref _releaseDevicesWhenDisconnected, value))
                {
                    var s = AppSettings.GetSettings();
                    s.releaseDevicesWhenDisconnected = value;
                    AppSettings.SaveSettings(s);
                    RGBController.Control.Update();
                }
            }
        }

        private int _globalBrightness;
        public int GlobalBrightness
        {
            get => _globalBrightness;
            set
            {
                if (SetProperty(ref _globalBrightness, value))
                {
                    OnPropertyChanged(nameof(GlobalBrightnessLabel));
                    var s = AppSettings.GetSettings();
                    s.globalbrightness = value;
                    AppSettings.SaveSoon();
                    Chromatics.Extensions.RGB.NET.ColorCorrections.BrightnessCorrection.Global.BrightnessPercent = value;
                }
            }
        }

        public string GlobalBrightnessLabel => $"{_globalBrightness}%";

        private ThemeOption _selectedTheme;
        public ThemeOption SelectedTheme
        {
            get => _selectedTheme;
            set
            {
                if (SetProperty(ref _selectedTheme, value) && value != null)
                {
                    var s = AppSettings.GetSettings();
                    s.systemTheme = value.Value;
                    AppSettings.SaveSettings(s);

                    if (Avalonia.Application.Current is App app)
                    {
                        app.RefreshTheme();
                    }
                }
            }
        }

        private LanguageOption _selectedLanguage;
        public LanguageOption SelectedLanguage
        {
            get => _selectedLanguage;
            set
            {
                if (SetProperty(ref _selectedLanguage, value) && value != null)
                {
                    var s = AppSettings.GetSettings();
                    s.systemLanguage = value.Value;
                    AppSettings.SaveSettings(s);
                    LocalizationService.Instance.SetLanguage(value.Value);
                    _ = GameVersionNotice.ShowIfNeededAsync(value.Value);
                }
            }
        }

        private KeyboardLayoutOption _selectedKeyboardLayout;
        public KeyboardLayoutOption SelectedKeyboardLayout
        {
            get => _selectedKeyboardLayout;
            set
            {
                if (SetProperty(ref _selectedKeyboardLayout, value) && value != null)
                {
                    var s = AppSettings.GetSettings();
                    var oldLayout = s.keyboardLayout;
                    if (oldLayout == value.Value) return;

                    s.keyboardLayout = value.Value;
                    AppSettings.SaveSettings(s);

                    int affected = MappingLayers.CountLayoutSwapAffectedLayers(oldLayout, value.Value);
                    if (affected <= 0)
                    {
                        AppSettings.RaiseKeyboardLayoutChanged(oldLayout, value.Value, remapLayers: false);
                        return;
                    }

                    PromptForLayoutRemapAsync(oldLayout, value.Value, affected).OnLateFailure(
                        ex => Logger.WriteConsole(LoggerTypes.Error, $"Could not ask about your layers: {ex.Message}"));
                }
            }
        }

        // The position in the dropdown, which is also the KeyboardShape value.
        private int _keyboardShapeIndex;
        public int KeyboardShapeIndex
        {
            get => _keyboardShapeIndex;
            set
            {
                if (value < 0 || !SetProperty(ref _keyboardShapeIndex, value)) return;

                var s = AppSettings.GetSettings();
                s.keyboardShape = (KeyboardShape)value;
                AppSettings.SaveSettings(s);
                AppSettings.RaiseKeyboardLayoutChanged(s.keyboardLayout, s.keyboardLayout, remapLayers: false);
            }
        }

        private static async Task PromptForLayoutRemapAsync(KeyboardLocalization from, KeyboardLocalization to, int affected)
        {
            string title = LocalizationService.Instance["Update layer key assignments?"];
            string template = affected == 1
                ? LocalizationService.Instance["1 Highlight or Keybinds layer uses keys by their printed letter. Translate it so the same letters stay lit on your new layout?"]
                : LocalizationService.Instance["{0} Highlight or Keybinds layers use keys by their printed letter. Translate them so the same letters stay lit on your new layout?"];
            string body = string.Format(template, affected);
            string ok = LocalizationService.Instance["Update layers"];
            string cancel = LocalizationService.Instance["Keep as-is"];

            bool remap = await DialogService.ConfirmAsync(title, body, ok, cancel);
            AppSettings.RaiseKeyboardLayoutChanged(from, to, remapLayers: remap);
        }

        /// <returns>False if a file could not be deleted.</returns>
        public bool ResetChromatics()
        {
            // A change that is still waiting to be saved would bring a file back, and so
            // would a device that leaves the list while the app closes.
            FileOperationsHelper.StopSaving();
            DelayedSave.CancelAll();

            bool complete = true;
            var folder = FileOperationsHelper.GetConfigDirectory();
            foreach (var name in new[] { "layers", "palette", "effects", "settings", "devices" })
            {
                foreach (var extension in new[] { ".chromatics4", ".chromatics3", ".chromatics3.migrated" })
                {
                    try { File.Delete(Path.Combine(folder, name + extension)); }
                    catch (Exception ex)
                    {
                        complete = false;
                        Logger.WriteConsole(LoggerTypes.Error, $"Unable to reset {name}{extension}: {ex.Message}");
                    }
                }
            }

            // Reset is the user's "nuke everything Chromatics-related" path, so
            // also tear down the Dynamic Lighting sparse package registration -
            // otherwise Chromatics would keep appearing in Settings →
            // Personalization → Dynamic Lighting → Background light control
            // even after the user wiped local state. Fire-and-forget so the
            // ~1s RemovePackageAsync call doesn't block the UI; the OS
            // completes the removal even if we exit before it finishes.
            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
                _ = SparsePackageRegistrar.DeregisterAsync();

            return complete;
        }

        public sealed class ThemeOption(Theme value) : ViewModelBase
        {
            public Theme Value { get; } = value;
            public string DisplayName => LocalizationService.Instance[Value.ToString()];
            public void RefreshName() => OnPropertyChanged(nameof(DisplayName));
            public override string ToString() => DisplayName;
        }

        public sealed class LanguageOption
        {
            public Language Value { get; }
            public string DisplayName { get; }
            public LanguageOption(Language value, string displayName) { Value = value; DisplayName = displayName; }
            public override string ToString() => DisplayName;
        }

        public sealed class KeyboardLayoutOption
        {
            public KeyboardLocalization Value { get; }
            public string DisplayName { get; }
            public KeyboardLayoutOption(KeyboardLocalization value, string displayName) { Value = value; DisplayName = displayName; }
            public override string ToString() => DisplayName;
        }
    }
}
