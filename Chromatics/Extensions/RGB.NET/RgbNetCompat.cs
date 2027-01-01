// The effects are written against these names so the same source builds on
// RGB.NET 3.2 here and on 4.0 in Chromatics.RgbNet4. When the app moves to 4.0,
// the real types in that project replace this file.
global using EffectLedGroup = global::RGB.NET.Core.ListLedGroup;
global using IGroupDecorator = global::RGB.NET.Core.ILedGroupDecorator;
global using SurfaceDecorator = global::RGB.NET.Core.AbstractUpdateAwareDecorator;
// On 4.0 these are in RGB.NET.Rendering.
global using IGradientDecorator = global::RGB.NET.Presets.Decorators.IGradientDecorator;
global using RGB.NET.Presets.Textures.Gradients;
using RGB.NET.Core;

namespace Chromatics.Extensions.RGB.NET
{
    public static class LedPainting
    {
        /// <summary>Draws over the colour the LED already has.</summary>
        public static void Paint(this Led led, Color color) => led.Color = color;
    }

    public static class Rgb
    {
        /// <summary>Channels from 0 to 255. Values outside that are clamped.</summary>
        public static Color Of(int r, int g, int b) => new(r, g, b);

        /// <summary>Channels from 0 to 255, alpha first.</summary>
        public static Color FromArgb(byte a, byte r, byte g, byte b) => new(a, r, g, b);

        /// <summary>Channels from 0 to 1, alpha first.</summary>
        public static Color Of(float a, float r, float g, float b) => new(a, r, g, b);
    }
}
