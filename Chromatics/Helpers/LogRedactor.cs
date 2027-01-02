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
            @"(""(?:deviceHueBridgeClientKey|deviceHueBridgeId|AuthToken|hardwareId|Mac|Id|LightId|DevicePath)""\s*:\s*"")((?:[^""\\]|\\.)+)("")",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // Builds up to 4.5.1 wrote the bridge key to the log.
        private static readonly Regex _loggedHueKey = new(
            @"(Registered with Hue Bridge: )\S+", RegexOptions.Compiled);

        // The part of a hardware id that names one device. Ids such as
        // "Razer:Mouse" only name a slot and are also ordinary words.
        private static readonly Regex _hardwareId = new(
            @"[:/](?:serial|id|path|address|location|mac|bridge):(?<id>.+?)(?=/(?:serial|zone):|(?:/ch\d+)?(?:/\d+)?$)", RegexOptions.Compiled);

        // Shorter ones would also remove unrelated text.
        private const int ShortestId = 5;

        private readonly IReadOnlyList<string> _secrets;
        private readonly string _homePath;

        /// <param name="settingsTexts">Settings and device files to learn the keys and ids from, so they can be found in the logs as well.</param>
        public LogRedactor(IEnumerable<string> settingsTexts, string homePath)
        {
            _secrets = settingsTexts
                .SelectMany(text => _secretFields.Matches(text))
                .SelectMany(Secrets)
                .Distinct()
                .OrderByDescending(secret => secret.Length)
                .ToList();
            _homePath = homePath?.TrimEnd('\\') ?? string.Empty;
        }

        private static IEnumerable<string> Secrets(Match match)
        {
            var written = match.Groups[2].Value;
            IEnumerable<string> secrets = [written];
            // A Hue id is the bridge and then the light, so the bridge counts on its own too.
            if (match.Groups[1].Value.Contains("hardwareId", StringComparison.OrdinalIgnoreCase))
                secrets = _hardwareId.Matches(written).Select(id => id.Groups["id"].Value)
                    .SelectMany(id => id.Split(':', 2).Prepend(id));

            // A path is escaped in the file and plain in the log.
            return secrets.Where(secret => secret.Length >= ShortestId)
                .SelectMany(secret => new[] { secret, secret.Replace(@"\\", @"\") });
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
