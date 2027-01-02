using System;
using System.Collections.Generic;
using System.Linq;
using HidSharp;

namespace Chromatics.Extensions.RGB.NET.Devices.Redragon.Protocol
{
    /// <summary>
    /// Finds Redragon mice, by the same ids, interface and usage page as OpenRGB.
    /// Their vendor id is shared with keyboards and headsets that commands for a
    /// mouse can break, so only known product ids are used.
    /// </summary>
    internal static class RedragonDiscovery
    {
        public const int VendorId = 0x04D9;

        private const ushort UsagePage = 0xFFA0;

        // The others are for buttons and movement, and some have the same usage page.
        private const int ControlInterface = 2;

        public static IReadOnlyList<(HidDevice Hid, RedragonMouseModel Model)> Discover(UsbBus bus, Action onUnreadable = null) =>
        [
            .. bus.FindLighting(hid => hid.VendorID == VendorId && ModelOf(hid) != RedragonMouseModel.Unknown, ControlInterface, UsagePage, caps => caps.FeatureReportByteLength, onUnreadable)
                .Select(hid => (hid, ModelOf(hid))),
        ];

        private static RedragonMouseModel ModelOf(HidDevice hid)
        {
            var model = (RedragonMouseModel)hid.ProductID;
            return Enum.IsDefined(model) ? model : RedragonMouseModel.Unknown;
        }
    }
}
