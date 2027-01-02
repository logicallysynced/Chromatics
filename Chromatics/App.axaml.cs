using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Helpers;
using Chromatics.Localization;
using Chromatics.Views;
using Chromatics.Views.Dialogs;
using System;

namespace Chromatics
{
    public partial class App : Application
    {
        public static event Action<bool> ThemeVariantChanged;

        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
            RefreshTheme();
            var settings = AppSettings.GetSettings();
            LocalizationService.Instance.SetLanguage(settings.systemLanguage);
        }

        public void RefreshTheme()
        {
            var settings = AppSettings.GetSettings();
            bool isDark;
            if (settings.systemTheme == Theme.System)
            {
                isDark = SystemHelpers.IsDarkModeEnabled();
            }
            else
            {
                isDark = settings.systemTheme == Theme.Dark;
            }
            RequestedThemeVariant = isDark
                ? Avalonia.Styling.ThemeVariant.Dark
                : Avalonia.Styling.ThemeVariant.Light;
            ThemeVariantChanged?.Invoke(!isDark);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                // A window that was never shown never raises Closed. Without
                // this, closing from the tray or signing out of Windows leaves
                // smart lights on their last game colour.
                desktop.Exit += (_, _) => (desktop.MainWindow as MainWindow)?.StopBackend();

                GameController.OnGameExited = () =>
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        Quit();
                    });
                };

                var settings = AppSettings.GetSettings();
                // MainWindow construction kicks off the entire chain that
                // loads effects.chromatics4, palette.chromatics4, and the
                // device providers. Any of those throwing during ctor
                // previously left the app in a tray-only zombie state with
                // no UI and no crash dialog. Funnel any failure through
                // CrashHandler so the user sees the themed dialog and the
                // process actually terminates.
                if (settings.firstrun)
                {
                    // The main window starts the providers the user picks here.
                    var wizard = new FirstRunDialog();
                    wizard.Closed += (_, _) =>
                    {
                        // It shows again next time.
                        if (!wizard.IsFinished)
                        {
                            Quit();
                            return;
                        }

                        // Construct MainWindow on the next dispatcher tick
                        // rather than synchronously inside Closed. Avalonia's
                        // avares:// resource pipeline can race against the
                        // wizard teardown - if MainWindow.axaml is parsed
                        // mid-shutdown the icon resource sometimes resolves
                        // empty, leaving a blank taskbar entry. Posting at
                        // Background priority lets the wizard finish its
                        // close cycle and lets the resource manager settle
                        // before the new window registers its icon.
                        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                        {
                            try
                            {
                                var mainWindow = new MainWindow();
                                desktop.MainWindow = mainWindow;
                                mainWindow.Show();
                            }
                            catch (Exception ex)
                            {
                                CrashHandler.HandleCrash(ex);
                            }
                        }, Avalonia.Threading.DispatcherPriority.Background);
                    };
                    wizard.Show();
                }
                else
                {
                    try
                    {
                        var mainWindow = new MainWindow();
                        if (settings.trayonstartup)
                            StartInTray(desktop, mainWindow);
                        else
                        {
                            desktop.MainWindow = mainWindow;
                            mainWindow.Show();
                        }
                    }
                    catch (Exception ex)
                    {
                        CrashHandler.HandleCrash(ex);
                    }
                }
            }

            base.OnFrameworkInitializationCompleted();
        }

        private void OnTrayIconClicked(object sender, EventArgs e)
        {
            ShowMainWindow();
        }

        private void OnTrayShowClick(object sender, EventArgs e)
        {
            ShowMainWindow();
        }

        private void OnTrayCloseClick(object sender, EventArgs e)
        {
            Quit();
        }

        private static bool _quitting;

        /// <summary>
        /// The one way out: puts the devices back, keeps copied text on the
        /// clipboard, and ends the process. Call it on the UI thread.
        /// </summary>
        /// <remarks>
        /// Background threads outlive Avalonia's shutdown and would keep the
        /// process, and with it the single-instance mutex, alive.
        /// </remarks>
        public static void Quit()
        {
            // Closing the windows leads back here.
            if (_quitting) return;
            _quitting = true;

            var desktop = Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
            (desktop?.MainWindow as MainWindow)?.StopBackend();
            try { desktop?.Shutdown(); }
            catch (Exception ex) { Logger.WriteVerbose($"[App] Shutdown: {ex.Message}"); }

            DelayedSave.FlushAll();
            try { ClipboardHelper.FlushOleClipboard(); } catch { }
            try { SentryService.Shutdown(); } catch { }
            System.Diagnostics.Process.GetCurrentProcess().Kill();
        }

        // Avalonia shows whatever MainWindow holds when the lifetime starts,
        // which happens after this method returns and undoes any earlier
        // Hide(). Posting the assignment puts it after that point.
        private void StartInTray(IClassicDesktopStyleApplicationLifetime desktop, MainWindow mainWindow)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
            {
                desktop.MainWindow = mainWindow;
                try
                {
                    await mainWindow.StartBackendAsync();
                    await mainWindow.LookForUpdateInTrayAsync(ShowMainWindow);
                }
                catch (Exception ex) { CrashHandler.HandleCrash(ex); }
            });
        }

        private void ShowMainWindow()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
                && desktop.MainWindow is MainWindow { IsBackendStopped: false } window)
            {
                window.Show();
                if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
                window.Activate();
            }
        }
    }
}
