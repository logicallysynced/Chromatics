using RGB.NET.Core;
using System;

namespace Chromatics.Extensions.RGB.NET;

// Version 4 has no constructor for whole numbers, and effects rely on clamping.
public static class Rgb
{
    /// <summary>Channels from 0 to 255. Values outside that are clamped.</summary>
    public static Color Of(int r, int g, int b) => Color.FromRgb(Clamp(r), Clamp(g), Clamp(b));

    /// <summary>Channels from 0 to 255, alpha first.</summary>
    public static Color FromArgb(byte a, byte r, byte g, byte b) => Color.FromArgb(a, r, g, b);

    /// <summary>Channels from 0 to 1, alpha first.</summary>
    public static Color Of(float a, float r, float g, float b) => Color.FromScRgb(r, g, b, a);

    private static byte Clamp(int value) => (byte)Math.Clamp(value, 0, 255);
}
