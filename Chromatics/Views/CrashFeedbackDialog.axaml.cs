using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Chromatics.Core;
using Chromatics.Localization;
using Sentry;
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Chromatics.Views
{
    /// <summary>
    /// The crash window. Nothing is sent until the user clicks "Send Report".
    /// It has no view model, because it also opens when the app is half dead.
    /// </summary>
    public partial class CrashFeedbackDialog : Window
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

        private const uint MB_YESNO = 0x4;
        private const uint MB_ICONERROR = 0x10;
        private const int IDYES = 6;

        // How long a busy UI thread gets before the window opens without it.
        private static readonly TimeSpan _openTimeout = TimeSpan.FromSeconds(15);

        private readonly SentryEvent _report;

        public CrashFeedbackDialog()
        {
            InitializeComponent();
        }

        public CrashFeedbackDialog(Exception ex, SentryEvent report) : this()
        {
            _report = report;
            ErrorSummary.Text = $"{ex.GetType().Name}: {ex.Message}";
            ReferenceIdText.Text = report?.EventId.ToString() ?? LocalizationService.Instance["Not available"];
            CopyReferenceButton.IsEnabled = SendButton.IsEnabled = report != null;
        }

        /// <summary>
        /// Shows the crash window and blocks until the user closes it. Works on
        /// any thread, and also before Avalonia has started.
        /// </summary>
        public static void ShowBlocking(Exception ex)
        {
            SentryEvent report = null;
            try { report = SentryService.PrepareCrash(ex); } catch { }

            // Without a running lifetime nobody handles a posted action.
            if (Application.Current?.ApplicationLifetime == null)
            {
                ShowFallback(ex, report);
                return;
            }

            // Posting and waiting on the UI thread itself would never end, so
            // the window gets its own message loop here.
            if (Dispatcher.UIThread.CheckAccess())
            {
                try
                {
                    var dlg = new CrashFeedbackDialog(ex, report);
                    var cts = new CancellationTokenSource();
                    dlg.Closed += (_, _) => cts.Cancel();
                    dlg.Show();
                    Dispatcher.UIThread.MainLoop(cts.Token);
                }
                catch
                {
                    ShowFallback(ex, report);
                }
                return;
            }

            if (!ShowOnUiThread(ex, report)) ShowFallback(ex, report);
        }

        // Returns false when the window could not open.
        private static bool ShowOnUiThread(Exception ex, SentryEvent report)
        {
            var opened = new ManualResetEventSlim();
            var closed = new ManualResetEventSlim();
            int taken = 0;
            bool shown = false;

            try
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (Interlocked.Exchange(ref taken, 1) == 1) return;
                    try
                    {
                        var dlg = new CrashFeedbackDialog(ex, report);
                        dlg.Closed += (_, _) => closed.Set();
                        dlg.Show();
                        shown = true;
                    }
                    catch { }
                    opened.Set();
                });
            }
            catch { return false; }

            // A UI thread that is stuck leaves the post untaken. One that took it
            // is opening the window, however slowly.
            if (!opened.Wait(_openTimeout))
            {
                if (Interlocked.Exchange(ref taken, 1) == 0) return false;
                opened.Wait();
            }

            if (shown) closed.Wait();
            return shown;
        }

        // Starts a small Avalonia app that only shows this window. A message box
        // is the last resort.
        private static void ShowFallback(Exception ex, SentryEvent report)
        {
            try
            {
                CrashApp.PendingException = ex;
                CrashApp.PendingReport = report;
                AppBuilder.Configure<CrashApp>()
                    .UsePlatformDetect()
                    .WithInterFont()
                    .StartWithClassicDesktopLifetime(Array.Empty<string>());
                return;
            }
            catch (Exception bootstrapEx)
            {
                Logger.WriteVerbose($"[CrashDialog] The crash window could not open: {bootstrapEx}");
            }

            try
            {
                var loc = LocalizationService.Instance;
                var text = $"{loc["Chromatics has encountered an unexpected error and needs to close."]}\n\n{ex.GetType().Name}: {ex.Message}";
                if (report == null)
                {
                    MessageBoxW(IntPtr.Zero, text, "Chromatics", MB_ICONERROR);
                    return;
                }

                text += $"\n\n{loc["Do you want to send a crash report to help us fix this?"]}";
                if (MessageBoxW(IntPtr.Zero, text, "Chromatics", MB_ICONERROR | MB_YESNO) == IDYES)
                    SentryService.SendCrash(report, null);
            }
            catch { }
        }

        private void OnSend(object sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            try { SentryService.SendCrash(_report, CommentsBox.Text); } catch { }
            Close();
        }

        private void OnDontSend(object sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            Close();
        }

        private async void OnCopyReference(object sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (_report == null) return;
            try
            {
                var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
                if (clipboard != null)
                {
                    await clipboard.SetTextAsync(_report.EventId.ToString());
                    // Avalonia clipboard uses OLE delayed rendering; flush
                    // so the reference id survives Chromatics force-killing
                    // itself after the user dismisses the crash dialog.
                    Helpers.ClipboardHelper.FlushOleClipboard();
                }
            }
            catch
            {
                // Copy is convenience-only - failures are silent (the user
                // can still triple-click the SelectableTextBlock to copy).
            }
        }
    }
}
