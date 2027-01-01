using System.Collections.Generic;
using RGBNetCore = global::RGB.NET.Core;

namespace Chromatics.Extensions.RGB.NET.Devices.QmkRawHid
{
    /// <summary>What one opened keyboard said about itself.</summary>
    public sealed class QmkRawHidClientDefinition(int vendorId, int productId, string manufacturer, string product,
        string firmwareDeviceName, int ledCount, QmkRawHidProtocolMode protocol, IReadOnlyList<QmkLedLayoutEntry> layout)
    {
        public int VendorId { get; } = vendorId;
        public int ProductId { get; } = productId;
        public string Manufacturer { get; } = manufacturer ?? string.Empty;
        public string Product { get; } = product ?? string.Empty;
        public string FirmwareDeviceName { get; } = firmwareDeviceName ?? string.Empty;
        public int LedCount { get; } = ledCount;
        public QmkRawHidProtocolMode Protocol { get; } = protocol;

        /// <summary>One entry per light, in the firmware's order. Empty for VIA, which has one colour for all keys.</summary>
        public IReadOnlyList<QmkLedLayoutEntry> Layout { get; } = layout ?? [];
    }

    /// <summary>One light and where it sits. The id is the key it lights, or a custom one if the firmware does not say.</summary>
    public readonly record struct QmkLedLayoutEntry(int FirmwareIndex, RGBNetCore.LedId PreferredLedId, RGBNetCore.Point Location, RGBNetCore.Size Size);
}
