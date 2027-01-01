using RGB.NET.Core;

namespace Chromatics.Extensions.RGB.NET;

public static class LedPainting
{
    /// <summary>
    /// Draws over the colour the LED already has. Version 3 did this on every
    /// assignment; version 4 replaces the colour.
    /// </summary>
    public static void Paint(this Led led, Color color) => led.Color = color.Over(led.Color);

    public static Color Over(this Color top, Color bottom)
    {
        if (top.A <= 0f) return bottom;
        if (top.A >= 1f) return top;

        float keep = bottom.A * (1f - top.A);
        float alpha = top.A + keep;
        return Color.FromScRgb(
            ((top.R * top.A) + (bottom.R * keep)) / alpha,
            ((top.G * top.A) + (bottom.G * keep)) / alpha,
            ((top.B * top.A) + (bottom.B * keep)) / alpha,
            alpha);
    }
}
