namespace Chromatics.Extensions.RGB.NET.Devices.Alienware.Protocol
{
    /// <summary>
    /// Tells AlienFX lighting interfaces from the other devices with the same
    /// vendor ids, such as ordinary keyboards, mice, monitors and headsets.
    /// </summary>
    public static class AlienwareInterfaceCheck
    {
        private const ushort NotebookLightingUsage = 0xCC;
        private const ushort ExternalKeyboardReportLength = 65;

        public static bool IsLighting(int vendorId, ushort usage, ushort outputReportLength) => vendorId switch
        {
            AlienwareDiscovery.VidAlienware => outputReportLength == AlienwareZoneV4Protocol.ReportLength || IsOlderAlienFx(outputReportLength),
            AlienwareDiscovery.VidDarfon => usage == NotebookLightingUsage && outputReportLength == 0,
            AlienwareDiscovery.VidChicony => outputReportLength == ExternalKeyboardReportLength,
            _ => false,
        };

        /// <summary>Zones that speak AlienFX 2 or 3, which Chromatics cannot control.</summary>
        public static bool IsOlderAlienFx(ushort outputReportLength) => outputReportLength is 9 or 12;
    }
}
