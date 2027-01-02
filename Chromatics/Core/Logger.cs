using Chromatics.Enums;
using Chromatics.Extensions;
using Chromatics.Models;
using Sentry;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;

namespace Chromatics.Core
{
    public delegate void OnConsoleLoggedEventHandler(object source, OnConsoleLoggedEventArgs e);

    public static class Logger
    {
        public static event OnConsoleLoggedEventHandler OnConsoleLogged = delegate { };

        // Messages logged before the console subscriber attaches (e.g. the
        // .chromatics3 file migration in Program.Main) are buffered here and
        // replayed atomically by the first caller of Attach.
        private const int MaxBuffered = 500;
        private static readonly List<OnConsoleLoggedEventArgs> _buffer = new();
        private static readonly System.Threading.Lock _gate = new();

        // Verbose log - written by both WriteConsole and WriteVerbose.
        // WriteVerbose-only messages are suppressed from the Console tab.
        private static string _logDirectory;
        private static readonly System.Threading.Lock _fileLock = new();
        private const long MaxLogBytes = 10 * 1024 * 1024; // 10 MB before rotation

        public static void SetLogDirectory(string directory)
        {
            _logDirectory = directory;
        }

        /// <summary>The logs of earlier launches too, oldest first.</summary>
        public static IReadOnlyList<string> LogFiles() => string.IsNullOrEmpty(_logDirectory)
            ? []
            : [Path.Combine(_logDirectory, "verbose.log.old"), Path.Combine(_logDirectory, "verbose.log")];

        /// <param name="sentryMessage">Sent to Sentry in place of a message that names something of the user's, such as a light.</param>
        public static void WriteConsole(LoggerTypes type, string message, bool forwardToSentry = true, string sentryMessage = null)
        {
            var color = (Color)EnumExtensions.GetAttribute<DefaultValueAttribute>(type).Value;
            var timestamp = DateTime.Now.ToString("MM-dd HH:mm:ss");
            var args = new OnConsoleLoggedEventArgs($"[{timestamp}] {message}", color);

            AppendToVerboseLog($"[{timestamp}] [{type}] {message}");

            if (forwardToSentry)
                ForwardToSentry(type, sentryMessage ?? message);

            lock (_gate)
            {
                if (_buffer.Count >= MaxBuffered)
                    _buffer.RemoveAt(0);
                _buffer.Add(args);
                OnConsoleLogged(null, args);
            }
        }

        // Every line becomes a breadcrumb, which only leaves the PC as part of an
        // event. Errors are events of their own, if the user agreed to those.
        private static void ForwardToSentry(LoggerTypes type, string message)
        {
            if (!SentrySdk.IsEnabled) return;

            try
            {
                var breadcrumbLevel = type switch
                {
                    LoggerTypes.Error => BreadcrumbLevel.Error,
                    _ => BreadcrumbLevel.Info,
                };

                SentrySdk.AddBreadcrumb(message, category: type.ToString(), level: breadcrumbLevel);

                if (type == LoggerTypes.Error && SentryService.HasConsent)
                    SentrySdk.CaptureMessage($"[{type}] {message}", SentryLevel.Error);
            }
            catch
            {
                // Logging must never throw.
            }
        }

        // Writes only to verbose.log - never shown in the Console tab.
        // Use for noisy startup/migration messages and internal diagnostics.
        public static void WriteVerbose(string message)
        {
            var timestamp = DateTime.Now.ToString("MM-dd HH:mm:ss");
            AppendToVerboseLog($"[{timestamp}] [VERBOSE] {message}");
        }

        // Atomically replays any pre-subscription messages to the handler,
        // then subscribes the handler for future messages. Called by the
        // ConsoleViewModel constructor so messages logged during Program.Main
        // (before Avalonia boots) are not lost.
        public static void AttachSubscriberAndDrain(OnConsoleLoggedEventHandler handler)
        {
            lock (_gate)
            {
                foreach (var e in _buffer)
                    handler(null, e);
                _buffer.Clear();
                OnConsoleLogged += handler;
            }
        }

        private static void AppendToVerboseLog(string line)
        {
            if (string.IsNullOrEmpty(_logDirectory)) return;

            lock (_fileLock)
            {
                try
                {
                    var path = Path.Combine(_logDirectory, "verbose.log");

                    if (File.Exists(path) && new FileInfo(path).Length > MaxLogBytes)
                        File.Move(path, path + ".old", overwrite: true);

                    File.AppendAllText(path, line + Environment.NewLine);
                }
                catch { }
            }
        }
    }
}
