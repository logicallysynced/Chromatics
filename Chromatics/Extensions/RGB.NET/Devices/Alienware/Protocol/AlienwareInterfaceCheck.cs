namespace Chromatics.Extensions.RGB.NET.Devices.Alienware.Protocol
{
    /// <summary>
    /// Decides whether a Darfon or Chicony HID interface is an AlienFX per-key
    /// lighting interface.
    /// </summary>
    public static class AlienwareInterfaceCheck
    {
        private const ushort NotebookLightingUsage = 0xCC;
        private const ushort ExternalKeyboardReportLength = 65;

        public static bool IsPerKeyLighting(int vendorId, ushort usage, ushort outputReportLength) => vendorId switch
        {
            AlienwareDiscovery.VidDarfon => usage == NotebookLightingUsage && outputReportLength == 0,
            AlienwareDiscovery.VidChicony => outputReportLength == ExternalKeyboardReportLength,
            _ => false,
        };
    }
}
