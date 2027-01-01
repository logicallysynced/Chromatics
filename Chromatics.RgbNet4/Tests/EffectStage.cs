using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using RGB.NET.Core;

namespace Chromatics.Tests.Effects;

// RGB.NET 4.0 half of the recorder.
internal sealed class EffectStage
{
    private readonly ManualClock _clock = new();
    private readonly EffectLedGroup _background;

    public EffectStage(RGBDeviceType type, IEnumerable<(LedId Id, int Row, int Column)> keys)
    {
        (Surface, Leds) = TestBoard.Create(type, keys, _clock);
        _background = new EffectLedGroup(Surface, Leds) { Brush = new SolidColorBrush(Rgb.Of(10, 20, 30)) };
        Surface.Update();
        Group = new EffectLedGroup(Surface, Leds) { ZIndex = 1 };
    }

    // Classes version 4 makes unnecessary. What replaced them must look the same.
    public static IEnumerable<string> Replaced => ["MoveBPMGradientDecorator", "MoveBPMDiagonalGradientDecorator"];

    public RGBSurface Surface { get; }
    public IReadOnlyList<Led> Leds { get; }
    public EffectLedGroup Group { get; }

    public static bool IsEffect(Type type) =>
        type.IsAssignableTo(typeof(IGroupDecorator)) || type.IsAssignableTo(typeof(IBrushDecorator));

    // The recordings use 128 BPM. The plain one ran backwards unless its switch
    // was on. The diagonal one ran forwards, by choice and by seeded chance.
    public IDecorator? CreateReplaced(string effect, bool alternate) => effect switch
    {
        "MoveBPMGradientDecorator" => GradientMotion.PerBeat(128, forward: alternate),
        "MoveBPMDiagonalGradientDecorator" => GradientMotion.PerBeat(128),
        _ => null,
    };

    public void Show(IDecorator effect, bool alternate)
    {
        if (effect is ShotFlashDecorator flash && alternate)
            (flash.Attack, flash.Decay, flash.SustainValue, flash.Repetitions) = (0.4f, 0.3f, 0.5f, 3);

        switch (effect)
        {
            case IGroupDecorator forGroup:
                Group.AddDecorator(forGroup);
                // Group effects paint over what the last frame left behind.
                _background.Detach();
                break;
            case IBrushDecorator forBrush:
                var solid = new SolidColorBrush(Rgb.Of(255, 40, 0));
                solid.AddDecorator(forBrush);
                Group.Brush = solid;
                break;
            case IGradientDecorator forGradient:
                var gradient = new LinearGradient(
                    new GradientStop(0f, Rgb.Of(0, 0, 0)), new GradientStop(0.2f, Rgb.Of(255, 0, 0)),
                    new GradientStop(0.5f, Rgb.Of(0, 255, 0)), new GradientStop(0.95f, Rgb.Of(0, 0, 255)))
                    { WrapGradient = true };
                gradient.AddDecorator(forGradient);
                Group.Brush = new TextureBrush(alternate
                    ? new ConicalGradientTexture(gradient)
                    : new LinearGradientTexture(gradient));
                break;
        }
    }

    public void Step(double seconds)
    {
        _clock.Advance(seconds);
        Surface.Update();
    }

    public byte[] ColourOf(Led led) => [led.Output.R8, led.Output.G8, led.Output.B8];
}
