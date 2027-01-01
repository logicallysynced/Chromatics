using RGB.NET.Core;

namespace Chromatics.Extensions.RGB.NET;

// Version 4's int constructor throws on values outside 0 to 255, and effects
// rely on clamping.
public static class Rgb
{
    /// <summary>Channels from 0 to 255. Values outside that are clamped.</summary>
    public static Color Of(int r, int g, int b) => Color.FromRgb(Clamp(r), Clamp(g), Clamp(b));

    /// <summary>Channels from 0 to 1, alpha first.</summary>
    public static Color Of(float a, float r, float g, float b) => Color.FromScRgb(r, g, b, a);

    private static byte Clamp(int value) => (byte)Math.Clamp(value, 0, 255);
}
