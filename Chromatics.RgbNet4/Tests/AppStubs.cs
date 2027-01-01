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
}

namespace Chromatics.Layers
{
    public static class MappingLayers
    {
        public static IReadOnlyDictionary<LedId, (double X, double Y)> GetDeviceLayoutOverrides(Guid deviceId) =>
            new Dictionary<LedId, (double X, double Y)>();
    }
}
