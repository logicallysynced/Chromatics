#nullable enable

using Chromatics.Extensions.RGB.NET;
using Chromatics.Helpers;
using Chromatics.Models;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System;
using System.Linq;
using System.Linq.Expressions;

namespace Chromatics.Layers
{
    /// <summary>The colours an effect is painted with.</summary>
    public sealed record EffectColors(Color Base, Color[] Highlights)
    {
        public static EffectColors From(ColorMapping baseColor, params ColorMapping[] highlights) =>
            new(ColorHelper.ColorToRGBColor(baseColor.Color), [.. highlights.Select(h => ColorHelper.ColorToRGBColor(h.Color))]);
    }

    /// <summary>What a recipe can use to build its effect.</summary>
    public sealed record EffectContext(EffectLedGroup Group, RGBSurface Surface, EffectColors Colors)
    {
        public Color Base => Colors.Base;
        public Color[] Highlights => Colors.Highlights;
        public int Leds => Group.Leds.Length;
    }

    /// <summary>Where each colour sits on a gradient. Colour 0 is the base and 1 is the first highlight.</summary>
    public sealed record GradientShape(bool Conical, params (float Offset, int Color)[] Stops)
    {
        public TextureBrush Draw(IGradient gradient) => Conical ? GradientBrush.Conical(gradient) : GradientBrush.Linear(gradient);

        public LinearGradient Create(EffectColors colors) =>
            new([.. Stops.Select(s => new GradientStop(s.Offset, s.Color == 0 ? colors.Base : colors.Highlights[s.Color - 1]))])
                { WrapGradient = true };
    }

    /// <summary>
    /// How to build one effect. <see cref="Build"/> is an expression so the
    /// decorator harness can list its settings, change them and print the code.
    /// </summary>
    public sealed class EffectRecipe(Expression<Func<EffectContext, IDecorator>> build, GradientShape? gradient = null)
    {
        private Func<EffectContext, IDecorator>? _compiled;

        public Expression<Func<EffectContext, IDecorator>> Build { get; } = build;
        public GradientShape? Gradient { get; } = gradient;

        /// <summary>Compiles the recipe, so that the first start is as quick as the rest.</summary>
        public void Prepare() => _compiled ??= Build.Compile();

        /// <summary>Puts the effect on a group. It runs until the result is stopped.</summary>
        public RunningEffect Start(EffectLedGroup group, RGBSurface surface, EffectColors colors)
        {
            group.RemoveAllDecorators();
            var effect = (_compiled ??= Build.Compile())(new EffectContext(group, surface, colors));

            switch (effect)
            {
                case IGroupDecorator forGroup:
                    group.Brush = new SolidColorBrush(colors.Base);
                    group.AddDecorator(forGroup);
                    return new RunningEffect(() => group.RemoveDecorator(forGroup), () => group.Decorators.Contains(forGroup));

                case IGradientDecorator forGradient when Gradient is { } shape:
                    var gradient = shape.Create(colors);
                    gradient.AddDecorator(forGradient);
                    group.Brush = shape.Draw(gradient);
                    return new RunningEffect(() => gradient.RemoveDecorator(forGradient), () => true);

                case IBrushDecorator forBrush:
                    var brush = new SolidColorBrush(colors.Highlights[0]);
                    brush.AddDecorator(forBrush);
                    group.Brush = brush;
                    return new RunningEffect(() => brush.RemoveDecorator(forBrush), () => true);

                default:
                    throw new NotSupportedException($"{effect.GetType().Name} is not an effect a recipe can start.");
            }
        }
    }

    /// <summary>An effect a recipe started.</summary>
    public sealed class RunningEffect(Action stop, Func<bool> isOnGroup)
    {
        /// <summary>False once something else cleared the group, which stops an effect that paints lights itself.</summary>
        public bool IsOnGroup => isOnGroup();

        public void Stop() => stop();
    }
}
