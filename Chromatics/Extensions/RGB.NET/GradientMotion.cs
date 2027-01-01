using RGB.NET.Core;
using RGB.NET.Rendering;

namespace Chromatics.Extensions.RGB.NET;

/// <summary>Movers for gradients, with speeds in the units effects use.</summary>
public static class GradientMotion
{
    /// <summary>Moves a gradient by this many degrees a second. 360 is one full cycle.</summary>
    /// <param name="surface">Not used. RGB.NET moves a gradient while its brush is drawn.</param>
    public static MoveGradientDecorator PerSecond(RGBSurface surface, float degrees, bool forward = true) =>
        new(forward ? degrees : -degrees);

    /// <summary>Moves a gradient through one full cycle on every beat.</summary>
    public static MoveGradientDecorator PerBeat(RGBSurface surface, int bpm, bool forward = true) =>
        PerSecond(surface, 6f * bpm, forward);
}

/// <summary>Brushes that draw a gradient across whatever they light.</summary>
public static class GradientBrush
{
    /// <summary>From left to right.</summary>
    public static TextureBrush Linear(IGradient gradient) => new(new LinearGradientTexture(gradient));

    /// <summary>Around the centre, like a colour wheel.</summary>
    public static TextureBrush Conical(IGradient gradient) => new(new ConicalGradientTexture(gradient));
}
