using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using RGB.NET.Core;

namespace Chromatics.Tests.Effects;

// RGB.NET 4.0 half of the recorder.
internal sealed class EffectStage
{
    private readonly ManualClock _clock = new();
    private readonly EffectLedGroup _background;
    private readonly EffectVariant _variant;

    public EffectStage(EffectVariant variant)
    {
        _variant = variant;
        (Surface, Leds) = TestBoard.Create(variant.DeviceType, variant.Keys(), _clock);
        _background = new EffectLedGroup(Surface, Leds) { Brush = new SolidColorBrush(Rgb.Of(10, 20, 30)) };
        Surface.Update();
        Group = new EffectLedGroup(Surface, Leds) { ZIndex = 1 };
    }

    // Never record here. Version 3.2 defines the look.
    public static bool CanRecord => false;

    // The library's own gradient mover, and the two of ours it replaces.
    public static IEnumerable<string> LibraryEffects =>
        ["MoveGradientDecorator", "MoveBPMGradientDecorator", "MoveBPMDiagonalGradientDecorator"];

    public RGBSurface Surface { get; }
    public IReadOnlyList<Led> Leds { get; }
    public EffectLedGroup Group { get; }

    public static bool IsEffect(Type type) =>
        type.IsAssignableTo(typeof(IGroupDecorator)) || type.IsAssignableTo(typeof(IBrushDecorator));

    // Directions match what each variant picks on version 3.2.
    public IDecorator? CreateLibraryEffect(string effect) => effect switch
    {
        "MoveGradientDecorator" => new MoveGradientDecorator(_variant.AppOptions ? 80 : _variant.LastOptions ? 180 : -180),
        "MoveBPMGradientDecorator" => GradientMotion.PerBeat(_variant.Bpm, forward: _variant.LastOptions),
        "MoveBPMDiagonalGradientDecorator" => GradientMotion.PerBeat(_variant.Bpm, forward: !_variant.AppOptions),
        _ => null,
    };

    public void Show(string name, IDecorator effect)
    {
        if (effect is ShotFlashDecorator flash && _variant.LastOptions)
            (flash.Attack, flash.Decay, flash.SustainValue, flash.Repetitions) = (0.4f, 0.3f, 0.5f, 3);

        switch (effect)
        {
            case IGroupDecorator forGroup:
                Group.AddDecorator(forGroup);
                // Group effects paint over what the last frame left behind.
                _background.Detach();
                break;
            case IBrushDecorator forBrush:
                var solid = new SolidColorBrush(_variant.Colour(255, 40, 0));
                solid.AddDecorator(forBrush);
                // The damage flash dims its brush like this.
                if (_variant.AppOptions) solid.Opacity = 0.5f;
                Group.Brush = solid;
                break;
            case IGradientDecorator forGradient:
                IGradient gradient = new LinearGradient(
                    new GradientStop(0f, _variant.Colour(0, 0, 0)), new GradientStop(0.2f, _variant.Colour(255, 0, 0)),
                    new GradientStop(0.5f, _variant.Colour(0, 255, 0)), new GradientStop(0.95f, _variant.Colour(0, 0, 255)))
                    { WrapGradient = true };
                if (name == "MoveGradientDecorator") gradient = new RainbowGradient();
                gradient.AddDecorator(forGradient);
                Group.Brush = new TextureBrush(_variant.LastOptions
                    ? new ConicalGradientTexture(gradient)
                    : new LinearGradientTexture(gradient));
                break;
        }
    }

    public void Remove()
    {
        Group.RemoveAllDecorators();
        Group.Detach();
    }

    public void Step(double seconds)
    {
        _clock.Advance(seconds);
        Surface.Update();
    }

    public byte[] ColourOf(Led led) => [led.Output.R8, led.Output.G8, led.Output.B8];
}
