using System;
using System.Collections.Generic;
using System.Linq;
using HidSharp;

namespace Chromatics.Extensions.RGB.NET.Devices.EVision.Protocol
{
    /// <summary>Finds keyboards with a Sonix VS11K28A chip, by the same ids, interface and usage page as OpenRGB.</summary>
    internal static class EVisionDiscovery
    {
        private const ushort UsagePage = 0xFF1C;

        // 0 is for typing and 2 for the media keys. Both reject lighting commands.
        private const int ControlInterface = 1;

        public static IReadOnlyList<(HidDevice Hid, EVisionKeyboardModel Model)> Discover(UsbBus bus, Action onUnreadable = null) =>
        [
            .. bus.FindLighting(hid => ModelOf(hid) != EVisionKeyboardModel.Unknown, ControlInterface, UsagePage, caps => caps.OutputReportByteLength, onUnreadable)
                .Select(hid => (hid, ModelOf(hid))),
        ];

        private static EVisionKeyboardModel ModelOf(HidDevice hid)
        {
            var model = (EVisionKeyboardModel)(((uint)hid.VendorID << 16) | (uint)hid.ProductID);
            return Enum.IsDefined(model) ? model : EVisionKeyboardModel.Unknown;
        }
    }
}
