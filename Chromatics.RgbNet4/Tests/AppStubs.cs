using Chromatics.Enums;
using RGB.NET.Core;

// Just enough of the app for the shared files to compile without the rest of it.

namespace Chromatics.Core
{
    public sealed class SettingsStub
    {
        public KeyboardLocalization keyboardLayout { get; set; } = KeyboardLocalization.qwerty;
    }

    public static class AppSettings
    {
        private static readonly SettingsStub _settings = new();
        public static SettingsStub GetSettings() => _settings;
    }

    /// <summary>Keeps what the app would show, so tests can read it.</summary>
    public static class Logger
    {
        private static readonly Lock _lock = new();
        private static readonly List<string> _console = [];
        private static readonly List<string> _verbose = [];

        public static IReadOnlyList<string> Console { get { lock (_lock) return [.. _console]; } }
        public static IReadOnlyList<string> Verbose { get { lock (_lock) return [.. _verbose]; } }

        public static void WriteConsole(LoggerTypes type, string message, bool forwardToSentry = true)
        {
            lock (_lock) _console.Add(message);
        }

        public static void WriteVerbose(string message)
        {
            lock (_lock) _verbose.Add(message);
        }

        public static void Clear()
        {
            lock (_lock) { _console.Clear(); _verbose.Clear(); }
        }
    }
}

namespace Chromatics.Layers
{
    public static class MappingLayers
    {
        public static IReadOnlyDictionary<LedId, (double X, double Y)> GetDeviceLayoutOverrides(Guid deviceId) =>
            new Dictionary<LedId, (double X, double Y)>();
    }
}
