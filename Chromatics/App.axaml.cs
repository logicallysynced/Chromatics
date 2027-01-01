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

                GameController.OnGameExited = () =>
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
                            ShutDown(d);

                        // Same rationale as OnTrayCloseClick: cooperative
                        // shutdown leaves background threads alive, which
                        // zombies the process and breaks the next launch.
                        try { Chromatics.Core.SentryService.Shutdown(); } catch { }
                        try { System.Diagnostics.Process.GetCurrentProcess().Kill(); } catch { }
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
                    // Defer MainWindow construction entirely until the wizard
                    // completes. Device providers are not enabled yet at this
                    // point, so constructing MainWindow (which boots the
                    // GameController / RGBController) would crash.
                    var wizard = new FirstRunDialog();
                    wizard.Closed += (_, _) =>
                    {
                        // Construct MainWindow on the next dispatcher tick
                        // rather than synchronously inside Closed. Avalonia's
                        // avares:// resource pipeline can race against the
                        // wizard teardown — if MainWindow.axaml is parsed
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
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                ShutDown(desktop);
            }

            // desktop.Shutdown() ends the Avalonia message loop but leaves
            // background threads (Sentry.Profiling EventPipe, RGB.NET update
            // timer, Sharlayan polling, Hue update trigger) alive — none of
            // them respect a cooperative shutdown signal. Without an explicit
            // Process.Kill the "closed" Chromatics survives as a zombie that
            // holds the single-instance mutex AND Sentry's envelope cache,
            // making the next launch see "Already running" and silently
            // dropping crash events. SentryService.Shutdown does a sync
            // 3-second flush first so any pending events leave the wire
            // before we kill the process.
            //
            // Flush the OLE clipboard first so anything the user copied via
            // Ctrl+C in the Console (or the Copy All button) materialises
            // into the system clipboard and survives Process.Kill. Avalonia
            // uses OLE delayed rendering for its clipboard writes; without
            // this, paste-after-close returns empty.
            try { Chromatics.Helpers.ClipboardHelper.FlushOleClipboard(); } catch { }
            try { Chromatics.Core.SentryService.Shutdown(); } catch { }
            try { System.Diagnostics.Process.GetCurrentProcess().Kill(); } catch { }
        }

        // Avalonia shows whatever MainWindow holds when the lifetime starts,
        // which happens after this method returns and undoes any earlier
        // Hide(). Posting the assignment puts it after that point.
        private static void StartInTray(IClassicDesktopStyleApplicationLifetime desktop, MainWindow mainWindow)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
            {
                desktop.MainWindow = mainWindow;
                await mainWindow.StartBackendAsync();
            });
        }

        // A window that was never shown never raises Closed, so the backend
        // needs stopping here too or the lights are not handed back.
        private static void ShutDown(IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainWindow = desktop.MainWindow as MainWindow;
            desktop.Shutdown();
            mainWindow?.StopBackend();
        }

        private void ShowMainWindow()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
                && desktop.MainWindow is Window window)
            {
                window.Show();
                window.WindowState = WindowState.Normal;
                window.Activate();
            }
        }
    }
}
