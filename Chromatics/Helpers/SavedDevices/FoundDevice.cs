#nullable enable
using RGB.NET.Core;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Chromatics.Helpers.SavedDevices
{
    /// <summary>What RGB.NET 4.0 reports about a device, as far as older saved files need it.</summary>
    /// <param name="Provider">The provider part of the 4.0 device id, such as <c>Razer</c>.</param>
    /// <param name="HardwareKey">The rest of the 4.0 device id.</param>
    public sealed record FoundDevice(string Provider, string HardwareKey, RGBDeviceType DeviceType, string Manufacturer, string Model, string Name)
    {
        /// <summary>One of our own providers. They kept the names, types and light ids they had in 4.4.</summary>
        public bool IsOurs { get; init; }

        /// <summary>A keyboard from our Dynamic Lighting provider, which named keys by their letter in 4.4 and names them by their place now.</summary>
        public bool IsDynamicLightingKeyboard => IsOurs && Provider == "DynamicLighting" && DeviceType == RGBDeviceType.Keyboard;

        /// <summary>Old light id to new, for a provider of ours that renamed some.</summary>
        public IReadOnlyDictionary<LedId, LedId> MovedKeys { get; init; } = ReadOnlyDictionary<LedId, LedId>.Empty;

        /// <summary>The lights 4.4 gave it, for a device of ours that has others now.</summary>
        public IReadOnlyList<LedId> EarlierLights { get; init; } = [];

        public string Serial { get; init; } = "";

        public string Location { get; init; } = "";

        /// <summary>The OpenRGB segment, or the zone when it has no segments.</summary>
        public string? Part { get; init; }

        /// <summary>The Novation MIDI port.</summary>
        public string Port { get; init; } = "";

        public bool Bluetooth { get; init; }

        /// <summary>
        /// The name 4.4 saved the device under, for providers that know it: the
        /// user's own name for a paired device, or <see cref="IIdentityNamed"/>.
        /// </summary>
        public string SavedName { get; init; } = "";

        /// <summary>The Nanoleaf panel order in the user's settings. It can include the controller, which has no light.</summary>
        public IReadOnlyList<int> SavedPanels { get; init; } = [];

        /// <summary>The Nanoleaf panels 4.0 made lights for. Leave the controller out.</summary>
        public IReadOnlyList<int> Panels { get; init; } = [];
    }

    /// <summary>A connected device, described the way 4.4 would have.</summary>
    public sealed record SeenDevice(string Id, string Name, string Manufacturer, string DeviceType, IReadOnlyList<string> OldNames)
    {
        /// <summary>The 4.0 type, which layers have once they are converted.</summary>
        public string NewType { get; init; } = DeviceType;
    }
}
