using RGB.NET.Core;
using System;

namespace Chromatics.Extensions.RGB.NET.ColorCorrections;

/// <summary>Dims a device. Used for the brightness of one device and of all of them.</summary>
public sealed class BrightnessCorrection : IColorCorrection
{
    private volatile int _percent = 100;

    /// <summary>The correction behind the global brightness slider.</summary>
    public static BrightnessCorrection Global { get; } = new();

    public int BrightnessPercent
    {
        get => _percent;
        set => _percent = Math.Clamp(value, 0, 100);
    }

    public void Apply(in ColorCorrectionContext context, Span<Color> colors)
    {
        int percent = _percent;
        if (percent >= 100) return;

        float scale = percent / 100f;
        foreach (ref var color in colors)
            color = Color.FromScRgb(color.R * scale, color.G * scale, color.B * scale, color.A);
    }
}
