namespace Chromatics.Extensions.RGB.NET.Devices.LIFX.Protocol
{
    // LIFX LAN protocol message type IDs. Numbers match
    // lan.developer.lifx.com/docs/packet-types.
    internal static class LifxMessageTypes
    {
        public const ushort GetService              = 2;
        public const ushort StateService            = 3;

        public const ushort GetLabel                = 23;
        public const ushort StateLabel              = 25;

        public const ushort GetVersion              = 32;
        public const ushort StateVersion            = 33;

        public const ushort GetColor                = 101;
        public const ushort SetColor                = 102;
        public const ushort LightState              = 107;

        public const ushort SetLightPower           = 117;

        public const ushort GetExtendedColorZones   = 511;
        public const ushort SetExtendedColorZones   = 510;
        public const ushort StateExtendedColorZones = 512;

        public const ushort SetTileState64          = 715;
    }
}
