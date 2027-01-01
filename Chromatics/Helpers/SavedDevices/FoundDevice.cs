#nullable enable
using RGB.NET.Core;
using System.Collections.Generic;

namespace Chromatics.Helpers.SavedDevices
{
    /// <summary>What RGB.NET 4.0 reports about a device, as far as older saved files need it.</summary>
    /// <param name="Provider">The provider part of the 4.0 device id, such as <c>Razer</c>.</param>
    /// <param name="HardwareKey">The rest of the 4.0 device id.</param>
    public sealed record FoundDevice(string Provider, string HardwareKey, RGBDeviceType DeviceType, string Manufacturer, string Model, string Name)
    {
        public string Serial { get; init; } = "";

        public string Location { get; init; } = "";

        /// <summary>The OpenRGB segment, or the zone when it has no segments.</summary>
        public string? Part { get; init; }

        /// <summary>The Novation MIDI port.</summary>
        public string Port { get; init; } = "";

        public bool Bluetooth { get; init; }

        /// <summary>The name in the user's settings, for devices they paired.</summary>
        public string SavedName { get; init; } = "";

        /// <summary>The Nanoleaf panel order in the user's settings.</summary>
        public IReadOnlyList<int> SavedPanels { get; init; } = [];

        /// <summary>The Nanoleaf panels that are connected now.</summary>
        public IReadOnlyList<int> Panels { get; init; } = [];
    }

    /// <summary>A connected device, described the way 4.4 would have.</summary>
    public sealed record SeenDevice(string Id, string Name, string Manufacturer, string DeviceType, IReadOnlyList<string> OldNames);
}
