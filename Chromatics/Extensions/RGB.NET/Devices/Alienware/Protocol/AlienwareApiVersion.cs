namespace Chromatics.Extensions.RGB.NET.Devices.Alienware.Protocol
{
    /// <summary>
    /// The AlienFX dialect of a device. Settings store the names. Mice (7),
    /// monitors (6) and headsets are not supported.
    /// </summary>
    public enum AlienwareApiVersion
    {
        Unknown = 0,
        ZoneV4 = 4,   // zones of desktops and laptops
        PerKeyV5 = 5, // laptop keyboards
        PerKeyV8 = 8, // keyboards with their own cable
    }
}
