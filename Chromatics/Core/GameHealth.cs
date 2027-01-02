#nullable enable

using Chromatics.Enums;
using Sharlayan;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace Chromatics.Core
{
    /// <summary>Tells the user and the log what of the game cannot be read, which otherwise shows only as layers that stay still.</summary>
    internal static class GameHealth
    {
        /// <summary>The game version the layers were last checked against.</summary>
        internal const string CheckedVersion = "2026.11.25.0000.0000";

        private static readonly TimeSpan _repeatAfter = TimeSpan.FromMinutes(5);
        private static readonly Dictionary<string, DateTime> _lastLogged = [];
        private static readonly Lock _lock = new();
        private static string? _versionReported;

        /// <summary>The folder that holds "game", where Sharlayan finds the names of zones and weather. Null when Windows does not tell.</summary>
        public static string? InstallPathOf(Process process)
        {
            try { return Path.GetDirectoryName(Path.GetDirectoryName(process.MainModule?.FileName)); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { return null; }
        }

        public static void Watch(MemoryHandler handler, string? installPath)
        {
            handler.OnException += (_, _, ex) => LogReadError(ex, DateTime.UtcNow);
            handler.OnMemoryLocationsFound += (_, _, _) => ReportMissing(handler.Reader);
            ReportVersion(installPath);
        }

        internal static bool LogReadError(Exception? ex, DateTime now)
        {
            var text = $"{ex?.GetBaseException().GetType().Name}: {ex?.GetBaseException().Message}";
            lock (_lock)
            {
                // The same read fails again on every tick.
                if (_lastLogged.TryGetValue(text, out var last) && now - last < _repeatAfter) return false;
                if (_lastLogged.Count > 200) _lastLogged.Clear();
                _lastLogged[text] = now;
            }

            Logger.WriteVerbose($"Cannot read part of FFXIV: {text}");
            return true;
        }

        private static void ReportMissing(Reader? reader)
        {
            if (reader == null) return;

            string[] missing =
            [
                .. new (bool Found, string Name)[]
                {
                    (reader.CanGetActors(), "player"), (reader.CanGetTargetInfo(), "target"), (reader.CanGetActions(), "hotbars"),
                    (reader.CanGetJobResources(), "job gauges"), (reader.CanGetGameState(), "weather, music and duties"),
                }.Where(part => !part.Found).Select(part => part.Name),
            ];
            if (missing.Length > 0)
                Logger.WriteConsole(LoggerTypes.FFXIV, $"Chromatics cannot read this part of FFXIV: {string.Join(", ", missing)}. Layers that need it stay as they are. This can happen after a game update.", forwardToSentry: false);
        }

        private static void ReportVersion(string? installPath)
        {
            if (VersionIn(installPath) is not { } version || version == _versionReported) return;
            _versionReported = version;
            Logger.WriteVerbose($"FFXIV version {version}.");
            if (string.CompareOrdinal(version, CheckedVersion) > 0)
                Logger.WriteConsole(LoggerTypes.FFXIV, $"FFXIV {version} is newer than the version Chromatics was checked with ({CheckedVersion}). If a layer shows the wrong thing, look for an update of Chromatics.", forwardToSentry: false);
        }

        internal static string? VersionIn(string? installPath)
        {
            if (installPath == null) return null;
            try { return File.ReadAllText(Path.Combine(installPath, "game", "ffxivgame.ver")).Trim(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }
    }
}
