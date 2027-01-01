#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Chromatics.Helpers.SavedDevices
{
    public sealed record LoggedDevice(string Name, string Manufacturer, string DeviceType);

    /// <summary>
    /// Names saved devices from the log. Layer files only hold a hash of each
    /// name, but 4.4 also logged every device it found.
    /// </summary>
    public static partial class DeviceLog
    {
        // Debug builds add the id to the line.
        [GeneratedRegex(@"\[Devices\] Found (?<maker>.*?) ?(?<type>\w+): (?<name>.+?)(?: \(ID: [0-9a-fA-F-]{36}\))?\.$")]
        private static partial Regex FoundLine();

        /// <param name="logs">Oldest first, so the newest entry wins.</param>
        public static IReadOnlyDictionary<Guid, LoggedDevice> Read(IEnumerable<string> logs, IReadOnlySet<Guid> saved)
        {
            Dictionary<Guid, LoggedDevice> found = [];
            HashSet<string> seen = [];
            foreach (var log in logs)
            {
                try
                {
                    if (!File.Exists(log)) continue;
                    using var reader = new StreamReader(new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
                    while (reader.ReadLine() is { } line)
                    {
                        if (FoundLine().Match(line) is not { Success: true } match || !seen.Add(match.Value)) continue;
                        var name = match.Groups["name"].Value;
                        for (var i = 0; i <= DeviceMatcher.MaxSameName; i++)
                        {
                            var guid = DeviceMatcher.NameGuid(name, i);
                            if (saved.Contains(guid))
                                found[guid] = new LoggedDevice(name, match.Groups["maker"].Value, match.Groups["type"].Value);
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Without the log the window shows a device type instead of a name.
                }
            }
            return found;
        }
    }
}
