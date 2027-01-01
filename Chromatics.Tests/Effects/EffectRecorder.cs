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
    private const double FrameSeconds = 0.05;

    // The other options turn every switch on and pick the last choice of every list.
    private static readonly (string Name, bool Keyboard, bool Alternate)[] _variants =
        [("keyboard", true, false), ("keyboard, other options", true, true), ("strip", false, false)];

    public static IEnumerable<string> Names() =>
        typeof(EffectRandom).Assembly.GetTypes()
            .Where(t => t.IsPublic && !t.IsAbstract && t != typeof(AudioVisualizerEffect) && EffectStage.IsEffect(t))
            .Select(t => t.Name)
            .Concat(EffectStage.Replaced)
            .Order(StringComparer.Ordinal);

    public static List<(string Variant, int Leds, byte[] Colours)> Record(string effect)
    {
        var settings = AppSettings.GetSettings();
        var layout = settings.keyboardLayout;
        settings.keyboardLayout = KeyboardLocalization.qwerty;
        EffectRandom.Seed = 1;
        try
        {
            return [.. _variants.Select(v => Play(effect, v.Name, v.Keyboard, v.Alternate))];
        }
        finally
        {
            EffectRandom.Seed = null;
            settings.keyboardLayout = layout;
        }
    }

    private static (string, int, byte[]) Play(string effect, string variant, bool keyboard, bool alternate)
    {
        var stage = new EffectStage(keyboard ? RGBDeviceType.Keyboard : RGBDeviceType.LedStripe, Keys(keyboard));
        stage.Show(stage.CreateReplaced(effect, alternate) ?? Create(effect, stage, keyboard, alternate), alternate);

        var colours = new List<byte>();
        for (int frame = 0; frame < Frames; frame++)
        {
            stage.Step(FrameSeconds);
            foreach (var led in stage.Leds) colours.AddRange(stage.ColourOf(led));
        }

        return (variant, stage.Leds.Count, [.. colours]);
    }

    private static IDecorator Create(string effect, EffectStage stage, bool keyboard, bool alternate)
    {
        var type = typeof(EffectRandom).Assembly.GetTypes().Single(t => t.Name == effect);
        var constructor = type.GetConstructors()[0];
        return (IDecorator)constructor.Invoke(
            [.. constructor.GetParameters().Select(p => Argument(p, stage.Group, stage.Surface, keyboard, alternate))]);
    }

    // Keys are listed by name and position, never by LedId number, because
    // the numbers differ between RGB.NET versions.
    private static IEnumerable<(LedId Id, int Row, int Column)> Keys(bool keyboard) => keyboard
        ? KeyLocalization.QWERTY_Grid
            .OrderBy(k => k.Value[0]).ThenBy(k => k.Value[1])
            .Select(k => (k.Key, k.Value[0], k.Value[1]))
            .Concat([(LedId.Keyboard_Custom1, 7, 0), (LedId.Keyboard_Custom2, 7, 1)])   // on no grid
        : Enumerable.Range(0, 20).Select(i => (LedId.LedStripe1 + i, 0, i));

    private static object? Argument(ParameterInfo parameter, EffectLedGroup group, RGBSurface surface, bool keyboard, bool alternate)
    {
        var type = parameter.ParameterType;
        var name = parameter.Name!.ToLowerInvariant();

        if (type == typeof(EffectLedGroup)) return group;
        if (type == typeof(RGBSurface)) return surface;
        if (type == typeof(Color[])) return new[] { Rgb.Of(255, 40, 0), Rgb.Of(0, 200, 255), Rgb.Of(180, 0, 255) };
        if (type == typeof(Color)) return name == "basecolor" ? Rgb.Of(10, 20, 30) : Rgb.Of(255, 255, 255);
        if (type == typeof(LedId)) return LedId.Keyboard_G;
        if (type == typeof(LedId?)) return alternate ? null : LedId.Keyboard_G;
        if (type == typeof(RGBDeviceType)) return keyboard ? RGBDeviceType.Keyboard : RGBDeviceType.LedStripe;
        // Nothing uses a one-shot strobe, and it hides the random timing storms use.
        if (name == "oneshot" && parameter.Member.DeclaringType == typeof(StrobeDecorator)) return false;
        if (type == typeof(bool)) return alternate;
        if (type.IsEnum) return Enum.GetValues(type).GetValue(alternate ? Enum.GetValues(type).Length - 1 : 0);
        if (type == typeof(int))
            return name switch
            {
                "bpm" => 128, "numberofleds" => 17, "interval" => 300, "stepspeed" => 100,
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
}
