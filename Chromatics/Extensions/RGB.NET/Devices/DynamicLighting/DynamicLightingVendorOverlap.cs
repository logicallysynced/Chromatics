using Chromatics.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Extensions.RGB.NET.Devices.DynamicLighting
{
    /// <summary>
    /// Which Chromatics provider can control the same devices as Dynamic
    /// Lighting. That provider goes first, because it also works while another
    /// app has the lights in Windows.
    /// </summary>
    internal static class DynamicLightingVendorOverlap
    {
        private sealed record Owner(string Name, Func<SettingsModel, bool> IsEnabled, Func<SettingsModel, int, int, bool> Drives = null);

        // Darfon and Chicony also make keyboards for other brands.
        private static readonly Owner _alienware = new("Alienware", s => s.deviceAlienwareEnabled,
            (s, vendor, product) => s.deviceAlienwareAdoptedDevices?.Exists(d => d.VendorId == vendor && d.ProductId == product) == true);

        // Corsair and Cooler Master are on for everyone, also without their app.
        // Listed here, they would take working devices away from Dynamic Lighting.
        private static readonly Dictionary<uint, Owner> _owners = new()
        {
            [0x1532] = new("Razer", s => s.deviceRazerEnabled),
            [0x046D] = new("Logitech", s => s.deviceLogitechEnabled),
            [0x0B05] = new("ASUS", s => s.deviceAsusEnabled),
            [0x1462] = new("MSI", s => s.deviceMsiEnabled),
            [0x1038] = new("SteelSeries", s => s.deviceSteelseriesEnabled),
            [0x187C] = _alienware,
            [0x0D62] = _alienware,
            [0x04F2] = _alienware,
        };

        // Windows often gives only the model, such as "G512".
        private static readonly Dictionary<uint, string> _vendorNames = new()
        {
            [0x1532] = "Razer",
            [0x046D] = "Logitech",
            [0x0B05] = "ASUS",
            [0x1462] = "MSI",
            [0x1038] = "SteelSeries",
            [0x0951] = "HyperX",
            [0x03F0] = "HP",
            [0x187C] = "Alienware",
            [0x1B1C] = "Corsair",
            [0x2516] = "Cooler Master",
            [0x04D9] = "Holtek",
            [0x05AC] = "Apple",
        };

        /// <summary>Null if the vendor is not known.</summary>
        public static string TryGetVendorDisplayName(uint vendorId) => _vendorNames.GetValueOrDefault(vendorId);

        /// <summary>The provider that controls this device, or null if there is none or it is off.</summary>
        public static string TryGetOwner(int vendorId, int productId, SettingsModel settings) =>
            settings != null && _owners.TryGetValue((uint)vendorId, out var owner) && owner.IsEnabled(settings)
            && owner.Drives?.Invoke(settings, vendorId, productId) != false ? owner.Name : null;

        public static IReadOnlyList<string> GetEnabledOverlappingVendorNames(SettingsModel settings) =>
            settings == null ? [] : [.. _owners.Values.Where(owner => owner.IsEnabled(settings)).Select(owner => owner.Name).Distinct()];

        /// <param name="label">As on the tile in Settings, which can end in "(Beta)".</param>
        public static bool IsOverlappingVendorName(string label) =>
            _owners.Values.Any(owner => string.Equals(owner.Name, label?.Replace(" (Beta)", ""), StringComparison.OrdinalIgnoreCase));
    }
}
