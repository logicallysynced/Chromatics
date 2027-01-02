using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Chromatics.Core;
using Chromatics.Helpers;
using Chromatics.Localization;
using Sentry;
using System;

namespace Chromatics.Views
{
    /// <summary>
    /// Minimal Avalonia Application used only to host the themed
    /// CrashFeedbackDialog when the main Chromatics app failed to boot.
    /// Carries just the FluentTheme + the Chromatics accent brushes the
    /// dialog references, with no settings or services attached.
    /// </summary>
    public partial class CrashApp : Application
    {
        // Avalonia creates this class itself, so there is no other way in.
        public static Exception PendingException { get; set; }
        public static SentryEvent PendingReport { get; set; }

        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
            try { LocalizationService.Instance.SetLanguage(AppSettings.GetSettings().systemLanguage); } catch { }

            // ThemeVariant "Default" in Avalonia 12 does NOT fall through to
            // the Dark/Light ThemeDictionary entries we declared in XAML, so
            // the ChromaticsBanner brush resolves to transparent and the
            // header bar renders flat/unthemed. Pick an explicit variant
            // based on the Windows system theme so the Chromatics brand
            // colours actually bind.
            try
            {
                RequestedThemeVariant = SystemHelpers.IsDarkModeEnabled()
                    ? ThemeVariant.Dark
                    : ThemeVariant.Light;
            }
            catch
            {
                RequestedThemeVariant = ThemeVariant.Dark;
            }
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;

                var dlg = new CrashFeedbackDialog(PendingException, PendingReport);
                desktop.MainWindow = dlg;
            }

            base.OnFrameworkInitializationCompleted();
        }
    }
}
