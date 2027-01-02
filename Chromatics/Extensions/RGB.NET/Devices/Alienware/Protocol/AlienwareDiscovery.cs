using HidSharp;
using System;
using System.Collections.Generic;

namespace Chromatics.Extensions.RGB.NET.Devices.Alienware.Protocol
{
    /// <summary>Finds AlienFX lighting interfaces and the dialect each one speaks, with the checks that alienfx-tools uses.</summary>
    internal static class AlienwareDiscovery
    {
        public const int VidAlienware = 0x187C; // zones of desktops and laptops
        public const int VidDarfon    = 0x0D62; // laptop keyboards with a light for each key
        public const int VidChicony   = 0x04F2; // the same for keyboards with their own cable

        public sealed class Candidate
        {
            public HidDevice Hid { get; init; }
            public AlienwareApiVersion ApiVersion { get; init; }
            public int ReportLength { get; init; }
            public string Manufacturer { get; init; }
            public string Product { get; init; }

            /// <summary>The most lights such a device has. None of them says how many there are.</summary>
            public int LightCount { get; init; }
        }

        /// <param name="onUnreadable">Called if Windows does not say what the interface is for.</param>
        internal static bool IsLightingInterface(UsbBus bus, HidDevice hid, Action onUnreadable = null)
        {
            int vid;
            try { vid = hid.VendorID; } catch { return false; }
            if (vid is not (VidAlienware or VidDarfon or VidChicony)) return false;

            if (bus.TryReadCapabilities(hid, out var caps)) return AlienwareInterfaceCheck.IsLighting(vid, caps.Usage, caps.OutputReportByteLength);
            onUnreadable?.Invoke();
            return false;
        }

        public static IReadOnlyList<Candidate> Discover(UsbBus bus)
        {
            IReadOnlyList<HidDevice> hidDevices;
            try { hidDevices = bus.List(); }
            catch { return []; }

            var results = new List<Candidate>();
            foreach (var hid in hidDevices)
            {
                if (!IsLightingInterface(bus, hid)) continue;

                var (version, reportLength, lights) = hid.VendorID switch
                {
                    VidAlienware => (AlienwareApiVersion.ZoneV4, AlienwareZoneV4Protocol.ReportLength, 16),
                    VidDarfon => (AlienwareApiVersion.PerKeyV5, AlienwarePerKeyV5Protocol.ReportLength, 100),
                    _ => (AlienwareApiVersion.PerKeyV8, AlienwarePerKeyV8Protocol.ReportLength, 105),
                };
                results.Add(new Candidate
                {
                    Hid = hid,
                    ApiVersion = version,
                    ReportLength = reportLength,
                    Manufacturer = UsbBus.ReadName(hid.GetManufacturer),
                    Product = UsbBus.ReadName(hid.GetProductName),
                    LightCount = lights,
                });
            }
            return results;
        }
    }
}
