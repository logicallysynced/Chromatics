using System;

namespace Chromatics.Extensions.RGB.NET.Devices.Alienware.Protocol
{
    /// <summary>
    /// Commands for the zones of Alienware and Dell G desktops and laptops, as
    /// alienfx-tools sends them. A frame removes the old sequence, starts a new
    /// one, sets the colours and plays it. Ask for the status first, because
    /// commands sent while the hardware is busy are lost.
    /// </summary>
    internal static class AlienwareZoneV4Protocol
    {
        public const int ReportLength = 34;
        public const int MaxLightsPerReport = ReportLength - 8;
        public const byte ReportId = 0x00;

        /// <summary>In the third byte of an input report.</summary>
        public const byte StatusBusy = 0x22;

        private const byte ControlStartNew   = 0x01;
        private const byte ControlFinishPlay = 0x03; // 2, 6 and 7 change what the hardware stores
        private const byte ControlRemove     = 0x04;

        private static void BuildControl(Span<byte> buffer, byte controlType)
        {
            EnsureLength(buffer);
            buffer.Clear();
            buffer[0] = ReportId;
            buffer[1] = 0x03;
            buffer[2] = 0x21;
            buffer[4] = controlType;
            // The sequence that is not saved. alien-tools used 0x00FF until June 2026.
            buffer[5] = 0xFF;
            buffer[6] = 0xFF;
        }

        public static void BuildReset_Remove(Span<byte> buffer) => BuildControl(buffer, ControlRemove);
        public static void BuildReset_Start (Span<byte> buffer) => BuildControl(buffer, ControlStartNew);

        public static void BuildCommit(Span<byte> buffer) => BuildControl(buffer, ControlFinishPlay);

        /// <summary>One colour for up to <see cref="MaxLightsPerReport"/> lights.</summary>
        public static void BuildSetColor(Span<byte> buffer, byte r, byte g, byte b, ReadOnlySpan<byte> lightIds)
        {
            EnsureLength(buffer);
            if (lightIds.Length == 0)
                throw new ArgumentException("V4 SetColor requires at least one light id.", nameof(lightIds));
            if (lightIds.Length > MaxLightsPerReport)
                throw new ArgumentException($"V4 SetColor packs at most {MaxLightsPerReport} light ids per command (got {lightIds.Length}).", nameof(lightIds));

            buffer.Clear();
            buffer[0] = ReportId;
            buffer[1] = 0x03;
            buffer[2] = 0x27;
            buffer[3] = r;
            buffer[4] = g;
            buffer[5] = b;
            buffer[6] = 0x00;
            buffer[7] = (byte)lightIds.Length;
            for (int i = 0; i < lightIds.Length; i++)
                buffer[8 + i] = lightIds[i];
        }

        private static void EnsureLength(Span<byte> buffer)
        {
            if (buffer.Length < ReportLength)
                throw new ArgumentException($"V4 buffer must be at least {ReportLength} bytes (got {buffer.Length}).");
        }
    }
}
