using Chromatics.Views;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Chromatics.Core
{
    /// <summary>
    /// The one path for a fatal error: shows the crash window, then ends the
    /// process.
    /// </summary>
    public static class CrashHandler
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

        private static readonly Lock _gate = new();
        private static Thread _handler;

        /// <summary>
        /// Capture, prompt, kill. Returns only if a debugger is attached
        /// (so the IDE's exception flow continues to work normally).
        /// </summary>
        public static void HandleCrash(Exception ex)
        {
            if (ex == null) ex = new Exception("Unknown unhandled exception (non-CLR object thrown)");

            // Under a debugger, leave handling to the IDE - no Sentry, no
            // dialog, no kill. The break-on-unhandled flow takes over.
            if (Debugger.IsAttached) return;

            Thread first;
            lock (_gate)
            {
                first = _handler;
                _handler ??= Thread.CurrentThread;
            }
            if (first != null)
            {
                // The crash window itself failed, or the thread that runs it did.
                if (first == Thread.CurrentThread || IsUiThread()) Kill();

                // The window for the first crash is still open. Returning would
                // let the runtime end the process while the user types.
                Thread.Sleep(Timeout.Infinite);
            }

            try
            {
                CrashFeedbackDialog.ShowBlocking(ex);
            }
            catch
            {
                // Last-resort native MessageBox so the user sees *something*
                // even if every layer of our themed dialog has collapsed.
                try
                {
                    MessageBoxW(IntPtr.Zero,
                        $"Chromatics encountered an unexpected error and must close:\n\n{ex.GetType().Name}: {ex.Message}",
                        "Chromatics Error",
                        0x10);
                }
                catch { }
            }
            finally
            {
                // Background threads would keep the process alive otherwise.
                try { SentryService.Shutdown(); } catch { }
                Kill();
            }
        }

        private static bool IsUiThread()
        {
            try { return Avalonia.Application.Current != null && Avalonia.Threading.Dispatcher.UIThread.CheckAccess(); }
            catch { return false; }
        }

        private static void Kill()
        {
            try { Process.GetCurrentProcess().Kill(); } catch { }
        }
    }
}
