using System.Reflection;
using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using Chromatics.Localization;
using RGB.NET.Core;

namespace Chromatics.Tests.Effects;

// Shared with Chromatics.RgbNet4. What differs between RGB.NET versions is in
// each project's EffectStage.
internal static class EffectRecorder
{
    private const int Frames = 400;
    private const int RemovedAtFrame = 350;
    private const double FrameSeconds = 0.05;

    // Add new ones at the end. Recordings hold the variants in this order.
    private static readonly EffectVariant[] _variants =
    [
        new("keyboard") { Keyboard = KeyboardLocalization.qwerty },
        new("keyboard, last options") { Keyboard = KeyboardLocalization.qwerty, LastOptions = true },
        new("strip"),
        new("see-through on QWERTZ") { Keyboard = KeyboardLocalization.qwertz, SeeThrough = true },
        new("app options on AZERTY") { Keyboard = KeyboardLocalization.azerty, AppOptions = true },
        new("one light") { StripLights = 1 },
        new("three lights") { StripLights = 3 },
    ];

    public static IEnumerable<string> Names() =>
        typeof(EffectRandom).Assembly.GetTypes()
            .Where(t => t.IsPublic && !t.IsAbstract && t != typeof(AudioVisualizerEffect) && EffectStage.IsEffect(t))
            .Select(t => t.Name)
            .Concat(EffectStage.LibraryEffects)
            .Order(StringComparer.Ordinal);

    public static List<(string Variant, int Leds, byte[] Colours)> Record(string effect)
    {
        var settings = AppSettings.GetSettings();
        var layout = settings.keyboardLayout;
        EffectRandom.Seed = 1;
        try
        {
            var recorded = new List<(string, int, byte[])>();
            foreach (var variant in _variants)
            {
                settings.keyboardLayout = variant.Keyboard ?? KeyboardLocalization.qwerty;
                recorded.Add(Play(effect, variant));
            }
            return recorded;
        }
        finally
        {
            EffectRandom.Seed = null;
            settings.keyboardLayout = layout;
        }
    }

    private static (string, int, byte[]) Play(string effect, EffectVariant variant)
    {
        var stage = new EffectStage(variant);
        stage.Show(effect, stage.CreateLibraryEffect(effect) ?? Create(effect, stage, variant));

        var colours = new List<byte>();
        for (int frame = 0; frame < Frames; frame++)
        {
            if (variant.SeeThrough && frame == RemovedAtFrame) stage.Remove();
            stage.Step(FrameSeconds);
            foreach (var led in stage.Leds) colours.AddRange(stage.ColourOf(led));
        }

        return (variant.Name, stage.Leds.Count, [.. colours]);
    }

    private static IDecorator Create(string effect, EffectStage stage, EffectVariant variant)
    {
        var type = typeof(EffectRandom).Assembly.GetTypes().Single(t => t.Name == effect);
        var constructor = type.GetConstructors()[0];
        return (IDecorator)constructor.Invoke(
            [.. constructor.GetParameters().Select(p => Argument(p, stage.Group, stage.Surface, variant))]);
    }

    private static object? Argument(ParameterInfo parameter, EffectLedGroup group, RGBSurface surface, EffectVariant variant)
    {
        var type = parameter.ParameterType;
        var name = parameter.Name!.ToLowerInvariant();

        if (type == typeof(EffectLedGroup)) return group;
        if (type == typeof(RGBSurface)) return surface;
        if (type == typeof(Color[])) return new[] { variant.Colour(255, 40, 0), variant.Colour(0, 200, 255), variant.Colour(180, 0, 255) };
        if (type == typeof(Color) && name == "basecolor") return variant.SeeThrough ? default : Rgb.Of(10, 20, 30);
        if (type == typeof(Color)) return variant.Colour(255, 255, 255);
        if (type == typeof(LedId)) return LedId.Keyboard_G;
        if (type == typeof(LedId?)) return variant.LastOptions ? null : LedId.Keyboard_G;
        if (type == typeof(RGBDeviceType)) return variant.DeviceType;
        // Nothing uses a one-shot strobe, and it hides the random timing storms use.
        if (name == "oneshot" && parameter.Member.DeclaringType == typeof(StrobeDecorator)) return false;
        if (type == typeof(bool)) return variant.LastOptions;
        if (type.IsEnum) return Choice(type, variant);
        if (type == typeof(int))
            return name switch
            {
                "bpm" => variant.Bpm, "numberofleds" => 17, "interval" => 300, "stepspeed" => 100,
                "accentevery" => 4, "groupsize" or "fancount" or "blocksize" => 3, _ => 6,
            };
        if (type == typeof(double))
            return name switch
            {
                "interval" => 0.4, "fadespeed" => 500.0, "speed" => 8.0, "fadetime" or "decay" or "flickeropacity" => 0.5,
                "wedgedegrees" => 60.0, "opacity" => 0.8, "flickerspeed" => 8.0, _ => 1.5,
            };

        throw new NotSupportedException($"No value chosen for {parameter.Name} ({type.Name}).");
    }

    private static object Choice(Type type, EffectVariant variant)
    {
        var choices = Enum.GetValues(type);
        if (variant.LastOptions) return choices.GetValue(choices.Length - 1)!;
        if (!variant.AppOptions) return choices.GetValue(0)!;
        return type.Name switch
        {
            "MatrixDirection" => Enum.Parse(type, "Left"),
            "LaserDirection" => Enum.Parse(type, "RandomDiagonal"),
            // The app picks at random, and this one runs backwards.
            "DiagonalDirection" => Enum.Parse(type, "BottomLeftToTopRight"),
            _ => choices.GetValue(1)!,
        };
    }
}
