using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Helpers;
using Chromatics.Localization;
using Chromatics.ViewModels;
using Chromatics.Views.Dialogs;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Chromatics.Views
{
    public partial class SettingsView : UserControl
    {
        public SettingsView()
        {
            InitializeComponent();
        }

        private async void OnResetClick(object sender, RoutedEventArgs e)
        {
            try { await ResetAsync(); }
            catch (Exception ex) { Logger.WriteConsole(LoggerTypes.Error, $"The reset did not finish: {ex}"); }
        }

        private async Task ResetAsync()
        {
            var loc = LocalizationService.Instance;
            var message = loc["Are you sure you wish to reset Chromatics? All settings, color palettes and layers will be reset."];

            // If Windows Dynamic Lighting is currently enabled, warn the user
            // that background control needs the sparse package re-registered
            // - and that registration only takes effect on the next launch,
            // so the first launch after Reset is foreground-only and a second
            // launch is required for background lighting to come back.
            var settings = AppSettings.GetSettings();
            if (settings.deviceDynamicLightingEnabled && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            {
                message += "\n\n" + loc["Dynamic Lighting is on. After a reset, lighting in the background comes back once you have turned Dynamic Lighting on again and restarted Chromatics."];
            }

            var ok = await DialogService.ConfirmAsync(loc["Reset Chromatics?"], message, loc["OK"], loc["Cancel"]);

            if (!ok) return;

            if (DataContext is SettingsViewModel vm)
            {
                // The devices and the game loop use the settings, so they stop first.
                var window = TopLevel.GetTopLevel(this) as MainWindow;
                window?.Hide();
                window?.StopBackend();
                bool complete = vm.ResetChromatics();
                await DialogService.ShowAsync(loc["Chromatics Reset"], complete
                    ? loc["Chromatics has been reset. Chromatics will now close."]
                    : loc["Chromatics could not delete every file. The log has details. Chromatics will now close."]);
                App.Quit();
            }
        }

        private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e)
        {
            // async void event handler - any escaping exception lands on the
            // UnobservedTaskException path (CHROMATICS-16). Wrap the whole
            // body so the worst case is a verbose-log line instead of a
            // Sentry-captured crash.
            try
            {
                var s = AppSettings.GetSettings();
                var (result, completed) = await Task.Run(() => UpdateService.CheckAsync(s.betaChannel));

                if (result == null)
                {
                    var loc = LocalizationService.Instance;
                    if (completed)
                        await DialogService.ShowAsync(loc["Up to Date"], loc["Chromatics is up to date."]);
                    else
                        await DialogService.ShowAsync(loc["Update Check Failed"],
                            loc["Chromatics couldn't reach the update server. Check your internet connection and try again."]);
                    return;
                }

                // ShowDialog throws "Cannot show window with non-visible
                // owner" when the parent window was hidden to tray while we
                // were awaiting the update check. The user explicitly
                // clicked Check for Updates, so route through the shared
                // optional-owner helper which falls back to a stand-alone
                // Show() rather than silently dropping the dialog.
                var owner = this.FindAncestorOfType<Window>();
                var dialog = new UpdateDialog(result);
                await DialogService.ShowWithOptionalOwnerAsync(dialog, owner);
            }
            catch (Exception ex)
            {
                Logger.WriteVerbose($"[SettingsView] OnCheckUpdatesClick failed: {ex.GetType().Name} - {ex.Message}");
            }
        }

        private async void OnMatchDevicesClick(object sender, RoutedEventArgs e)
        {
            try
            {
                if (this.FindAncestorOfType<Window>() is not { } owner || await MatchDevicesDialog.AskAsync(owner)) return;

                var loc = LocalizationService.Instance;
                await DialogService.ShowAsync(loc["Nothing to match"],
                    loc["Either all your saved layers have a device, or no connected device fits the ones that don't."]);
            }
            catch (Exception ex)
            {
                Logger.WriteConsole(LoggerTypes.Error, $"Could not match devices: {ex.Message}");
            }
        }

        private async void OnCollectLogsClick(object sender, RoutedEventArgs e)
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null) return;

            var loc = LocalizationService.Instance;
            LogCollectionHelper.CollectionResult result = null;
            try
            {
                var window = this.FindAncestorOfType<Window>();
                var consoleLines = window?.DataContext is MainWindowViewModel mwvm
                    ? mwvm.Console.Entries.Select(x => x.Message).ToList()
                    : new List<string>();

                result = await Task.Run(() => LogCollectionHelper.CollectAsync(consoleLines));

                var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    Title = loc["Save Chromatics Logs"],
                    SuggestedFileName = Path.GetFileNameWithoutExtension(result.ZipPath),
                    DefaultExtension = "zip",
                    FileTypeChoices = new List<FilePickerFileType>
                    {
                        new(loc["Zip archive"]) { Patterns = new[] { "*.zip" } }
                    }
                });

                if (file == null) return;

                var destination = file.TryGetLocalPath();
                if (string.IsNullOrEmpty(destination)) return;

                File.Copy(result.ZipPath, destination, overwrite: true);
                await DialogService.ShowAsync(loc["Logs Saved"], $"{loc["Your logs are saved in:"]}\n{destination}");
            }
            catch (Exception ex)
            {
                Logger.WriteConsole(LoggerTypes.Error, $"Collect logs failed: {ex.Message}");
                await DialogService.ShowAsync(loc["Collect Logs Failed"], $"{loc["Chromatics could not save the logs:"]}\n{ex.Message}");
            }
            finally
            {
                if (result != null) LogCollectionHelper.Cleanup(result.TempDirectory);
            }
        }
    }
}
