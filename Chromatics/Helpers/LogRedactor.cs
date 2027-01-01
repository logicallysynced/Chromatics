using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Chromatics.Helpers
{
    /// <summary>
    /// Strips device keys, hardware ids and the Windows user folder from text
    /// that leaves the PC in a support zip.
    /// </summary>
    public sealed class LogRedactor
    {
        private const string Removed = "[removed]";
        private const string HomeFolder = "%USERPROFILE%";

        // Matched as text, not parsed, so a damaged settings file is covered too.
        private static readonly Regex _secretFields = new(
            @"(""(?:deviceHueBridgeClientKey|AuthToken|hardwareId)""\s*:\s*"")((?:[^""\\]|\\.)+)("")",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // Builds up to 4.5.1 wrote the bridge key to the log.
        private static readonly Regex _loggedHueKey = new(
            @"(Registered with Hue Bridge: )\S+", RegexOptions.Compiled);

        private readonly IReadOnlyList<string> _secrets;
        private readonly string _homePath;

        /// <param name="settingsTexts">Settings files to learn the keys from, so they can be found in the logs as well.</param>
        public LogRedactor(IEnumerable<string> settingsTexts, string homePath)
        {
            _secrets = settingsTexts
                .SelectMany(text => _secretFields.Matches(text))
                .Select(match => match.Groups[2].Value)
                .Distinct()
                .ToList();
            _homePath = homePath?.TrimEnd('\\') ?? string.Empty;
        }

        public string Redact(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;

            text = _secretFields.Replace(text, "$1" + Removed + "$3");
            text = _loggedHueKey.Replace(text, "$1" + Removed);
            foreach (var secret in _secrets)
                text = text.Replace(secret, Removed, StringComparison.Ordinal);

            if (_homePath.Length == 0) return text;
            return text
                .Replace(_homePath.Replace(@"\", @"\\"), HomeFolder, StringComparison.OrdinalIgnoreCase)
                .Replace(_homePath, HomeFolder, StringComparison.OrdinalIgnoreCase);
        }
    }
}
