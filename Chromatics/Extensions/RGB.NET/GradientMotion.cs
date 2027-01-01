using RGB.NET.Core;
using RGB.NET.Presets.Decorators;
using RGB.NET.Presets.Textures;

namespace Chromatics.Extensions.RGB.NET
{
    /// <summary>Movers for gradients, with speeds in the units effects use.</summary>
    public static class GradientMotion
    {
        /// <summary>Moves a gradient by this many degrees a second. 360 is one full cycle.</summary>
        public static MoveGradientDecorator PerSecond(RGBSurface surface, float degrees, bool forward = true) =>
            new(surface, degrees, forward);

        /// <summary>Moves a gradient through one full cycle on every beat.</summary>
        public static MoveGradientDecorator PerBeat(RGBSurface surface, int bpm, bool forward = true) =>
            PerSecond(surface, 6f * bpm, forward);
    }

    /// <summary>Brushes that draw a gradient across whatever they light.</summary>
    public static class GradientBrush
    {
        /// <summary>From left to right.</summary>
        public static TextureBrush Linear(IGradient gradient) => new(new LinearGradientTexture(_unused, gradient));

        /// <summary>Around the centre, like a colour wheel.</summary>
        public static TextureBrush Conical(IGradient gradient) => new(new ConicalGradientTexture(_unused, gradient));

        // Gradient textures ask for a size on 3.2 and never read it.
        private static readonly Size _unused = new(100, 100);
    }
}
