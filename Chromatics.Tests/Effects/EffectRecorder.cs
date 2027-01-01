using System.Reflection;
using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Decorators;
using Chromatics.Localization;
using RGB.NET.Core;
using RGB.NET.Presets.Decorators;
using RGB.NET.Presets.Textures;
using RGB.NET.Presets.Textures.Gradients;

namespace Chromatics.Tests.Effects;

internal static class EffectRecorder
{
    public const int Frames = 400;
    private const double FrameSeconds = 0.05;
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    // Alternate turns every switch on and picks the last choice of every list.
    private static readonly (string Name, bool Keyboard, bool Alternate)[] _variants =
        [("keyboard", true, false), ("keyboard, other options", true, true), ("strip", false, false)];

    public static IEnumerable<Type> Effects() =>
        typeof(EffectRandom).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && t != typeof(AudioVisualizerEffect))
            .Where(t => t.IsAssignableTo(typeof(ILedGroupDecorator))
                     || t.IsAssignableTo(typeof(IBrushDecorator))
                     || t.IsAssignableTo(typeof(IGradientDecorator)))
            .OrderBy(t => t.Name, StringComparer.Ordinal);

    public static List<(string Variant, int Leds, byte[] Colours)> Record(Type effect)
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

    private static (string, int, byte[]) Play(Type effect, string variant, bool keyboard, bool alternate)
    {
        var surface = new RGBSurface();
        var device = new Board(keyboard);
        surface.Attach(device);
        Led[] leds = [.. device];

        var background = new ListLedGroup(surface, leds) { Brush = new SolidColorBrush(new Color(10, 20, 30)) };
        surface.Update();

        var group = new ListLedGroup(surface, leds) { ZIndex = 1 };
        var constructor = effect.GetConstructors()[0];
        var decorator = (IDecorator)constructor.Invoke(
            [.. constructor.GetParameters().Select(p => Argument(p, group, surface, keyboard, alternate))]);
        Attach(decorator, group, alternate);

        // Group effects paint over what the last frame left behind.
        if (decorator is ILedGroupDecorator) background.Detach();

        // The surface would also step the effect by the real clock.
        typeof(RGBSurface).GetField("Updating", Hidden)!.SetValue(surface, null);
        var step = effect.GetMethod("Update", Hidden, [typeof(double)])!;

        var colours = new List<byte>(Frames * leds.Length * 3);
        for (int frame = 0; frame < Frames; frame++)
        {
            step.Invoke(decorator, [FrameSeconds]);
            surface.Update();
            foreach (var led in leds)
                colours.AddRange([led.Color.GetR(), led.Color.GetG(), led.Color.GetB()]);
        }

        return (variant, leds.Length, [.. colours]);
    }

    private static void Attach(IDecorator decorator, ListLedGroup group, bool alternate)
    {
        if (decorator is ShotFlashDecorator flash && alternate)
            (flash.Attack, flash.Decay, flash.SustainValue, flash.Repetitions) = (0.4f, 0.3f, 0.5f, 3);

        switch (decorator)
        {
            case ILedGroupDecorator forGroup:
                group.AddDecorator(forGroup);
                break;
            case IBrushDecorator forBrush:
                var solid = new SolidColorBrush(new Color(255, 40, 0));
                solid.AddDecorator(forBrush);
                group.Brush = solid;
                break;
            case IGradientDecorator forGradient:
                var gradient = new LinearGradient(
                    new GradientStop(0f, new Color(0, 0, 0)), new GradientStop(0.2f, new Color(255, 0, 0)),
                    new GradientStop(0.5f, new Color(0, 255, 0)), new GradientStop(0.95f, new Color(0, 0, 255)))
                    { WrapGradient = true };
                gradient.AddDecorator(forGradient);
                var size = new Size(100, 100);
                group.Brush = new TextureBrush(alternate
                    ? new ConicalGradientTexture(size, gradient)
                    : new LinearGradientTexture(size, gradient));
                break;
        }
    }

    private static object? Argument(ParameterInfo parameter, ListLedGroup group, RGBSurface surface, bool keyboard, bool alternate)
    {
        var type = parameter.ParameterType;
        var name = parameter.Name!.ToLowerInvariant();

        if (type == typeof(ListLedGroup)) return group;
        if (type == typeof(RGBSurface)) return surface;
        if (type == typeof(Color[])) return new Color[] { new(255, 40, 0), new(0, 200, 255), new(180, 0, 255) };
        if (type == typeof(Color)) return name == "basecolor" ? new Color(10, 20, 30) : new Color(255, 255, 255);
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

    // Keys are listed by name and position, never by LedId number, because
    // the numbers differ between RGB.NET versions.
    private sealed class Board : AbstractRGBDevice<BoardInfo>
    {
        public Board(bool keyboard) : base(new BoardInfo(keyboard), new NoHardware())
        {
            if (!keyboard)
            {
                for (int i = 0; i < 20; i++) Add(LedId.LedStripe1 + i, 0, i);
                return;
            }

            foreach (var (id, position) in KeyLocalization.QWERTY_Grid.OrderBy(k => k.Value[0]).ThenBy(k => k.Value[1]))
                Add(id, position[0], position[1]);

            // Keys no grid knows about.
            Add(LedId.Keyboard_Custom1, 7, 0);
            Add(LedId.Keyboard_Custom2, 7, 1);
        }

        private void Add(LedId id, int row, int column) => AddLed(id, new Point(column * 19, row * 19), new Size(19, 19));
    }

    private sealed class BoardInfo(bool keyboard) : IRGBDeviceInfo
    {
        public RGBDeviceType DeviceType => keyboard ? RGBDeviceType.Keyboard : RGBDeviceType.LedStripe;
        public string DeviceName => "Effect recording board";
        public string Manufacturer => "Test";
        public string Model => "Board";
        public object? LayoutMetadata { get; set; }
    }

    private sealed class NoHardware() : UpdateQueue(new DeviceUpdateTrigger())
    {
        protected override bool Update(ReadOnlySpan<(object key, Color color)> dataSet) => true;
    }
}
