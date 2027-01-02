using Sentry;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Chromatics.Core
{
    /// <summary>
    /// Decides what may leave the PC and takes the user's folder, IP addresses
    /// and MAC addresses out of it.
    /// </summary>
    internal static class TelemetryFilter
    {
        /// <summary>Tag on everything the user sent with "Send Report".</summary>
        public const string KindTag = "kind";
        public const string CrashKind = "crash";
        public const string FeedbackKind = "user_feedback";

        private static readonly string _homePath =
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('\\');

        private static readonly Regex _mac = new(
            @"(?<![0-9A-Fa-f])(?:[0-9A-Fa-f]{2}[:-]){5,7}[0-9A-Fa-f]{2}(?![0-9A-Fa-f])", RegexOptions.Compiled);

        // Assembly versions in an error message look like addresses.
        private static readonly Regex _ipv4 = new(
            @"(?<![\d.])(?<!Version=|\bversion |\bv)(?:(?:25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(?:25[0-5]|2[0-4]\d|1?\d?\d)(?![\d.]*\d)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex _ipv6 = new(
            @"(?<![\w:])(?:fe80|f[cd][0-9a-f]{2}|2[0-9a-f]{3}):(?=[0-9a-f]*:)[0-9a-f:]*[0-9a-f](?:%\w+)?", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static string Redact(string text) => Redact(text, _homePath);

        internal static string Redact(string text, string homePath)
        {
            if (string.IsNullOrEmpty(text)) return text;

            if (!string.IsNullOrEmpty(homePath))
                text = text
                    .Replace(homePath.Replace(@"\", @"\\"), "%USERPROFILE%", StringComparison.OrdinalIgnoreCase)
                    .Replace(homePath, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);

            text = _mac.Replace(text, "[mac]");
            text = _ipv6.Replace(text, "[ip]");
            return _ipv4.Replace(text, "[ip]");
        }

        /// <summary>Returns the event without personal details, or null to drop it.</summary>
        public static SentryEvent Filter(SentryEvent evt, bool consent)
        {
            bool sentByUser = evt.Tags.TryGetValue(KindTag, out var kind) && kind is CrashKind or FeedbackKind;

            // A crash the user reports goes out even when its cause looks harmless.
            if (!sentByUser)
            {
                if (!consent) return null;
                if (evt.Exception != null && Helpers.BackgroundFaultPolicy.IsBenign(evt.Exception)) return null;
            }

            if (evt.Message is { } message)
                evt.Message = new SentryMessage
                {
                    Message = Redact(message.Message),
                    Formatted = Redact(message.Formatted),
                };

            if (evt.SentryExceptions?.ToList() is { } exceptions)
            {
                foreach (var exception in exceptions) exception.Value = Redact(exception.Value);
                evt.SentryExceptions = exceptions;
            }

            return evt;
        }

        public static Breadcrumb Filter(Breadcrumb crumb)
        {
            var message = Redact(crumb.Message);
            var data = crumb.Data?.ToDictionary(pair => pair.Key, pair => Redact(pair.Value));
            return new Breadcrumb(message, crumb.Type, data, crumb.Category, crumb.Level);
        }
    }
}
