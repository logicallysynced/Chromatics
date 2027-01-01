// Aliases do not cross projects, so this repeats the one in RgbNetCompat.cs.
global using EffectLedGroup = RGB.NET.Core.ListLedGroup;
using System.Reflection;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using RGB.NET.Core;
using RGB.NET.Presets.Decorators;
using RGB.NET.Presets.Textures.Gradients;

namespace Chromatics.Tests.Effects;

// RGB.NET 3.2 half of the recorder.
internal sealed class EffectStage
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly ListLedGroup _background;
    private readonly EffectVariant _variant;
    private IDecorator? _effect;
    private MethodInfo? _step;

    public EffectStage(EffectVariant variant)
    {
        _variant = variant;
        var board = new Board(variant.DeviceType, variant.Keys());
        Surface.Attach(board);
        Leds = [.. board];
        _background = new ListLedGroup(Surface, Leds) { Brush = new SolidColorBrush(Rgb.Of(10, 20, 30)) };
        Surface.Update();
        Group = new ListLedGroup(Surface, Leds) { ZIndex = 1 };
    }

    public static bool CanRecord => true;

    public static IEnumerable<string> LibraryEffects =>
        ["MoveGradientDecorator", "MoveBPMGradientDecorator", "MoveBPMDiagonalGradientDecorator"];

    public RGBSurface Surface { get; } = new();
    public IReadOnlyList<Led> Leds { get; }
    public ListLedGroup Group { get; }

    public static bool IsEffect(Type type) =>
        type.IsAssignableTo(typeof(ILedGroupDecorator))
        || type.IsAssignableTo(typeof(IBrushDecorator))
        || type.IsAssignableTo(typeof(IGradientDecorator));

    // The last two were classes of ours when they were recorded.
    public IDecorator? CreateLibraryEffect(string effect) => effect switch
    {
        "MoveGradientDecorator" => GradientMotion.PerSecond(Surface, _variant.AppOptions ? 80 : 180, forward: _variant.AppOptions || _variant.LastOptions),
        "MoveBPMGradientDecorator" => GradientMotion.PerBeat(Surface, _variant.Bpm, forward: _variant.LastOptions),
        "MoveBPMDiagonalGradientDecorator" => GradientMotion.PerBeat(Surface, _variant.Bpm, forward: !_variant.AppOptions),
        _ => null,
    };

    public void Show(string name, IDecorator effect)
    {
        if (effect is ShotFlashDecorator flash && _variant.LastOptions)
            (flash.Attack, flash.Decay, flash.SustainValue, flash.Repetitions) = (0.4f, 0.3f, 0.5f, 3);

        switch (effect)
        {
            case ILedGroupDecorator forGroup:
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
                Group.Brush = _variant.LastOptions ? GradientBrush.Conical(gradient) : GradientBrush.Linear(gradient);
                break;
        }

        // The surface would also step the effect by the real clock.
        typeof(RGBSurface).GetField("Updating", Hidden)!.SetValue(Surface, null);
        _effect = effect;
        _step = effect.GetType().GetMethod("Update", Hidden, [typeof(double)])!;
    }

    public void Remove()
    {
        Group.RemoveAllDecorators();
        Group.Detach();
        _effect = null;
    }

    public void Step(double seconds)
    {
        if (_effect != null) _step!.Invoke(_effect, [seconds]);
        Surface.Update();
    }

    public byte[] ColourOf(Led led) => [led.Color.GetR(), led.Color.GetG(), led.Color.GetB()];

    private sealed class Board : AbstractRGBDevice<BoardInfo>
    {
        public Board(RGBDeviceType type, IEnumerable<(LedId Id, int Row, int Column)> keys)
            : base(new BoardInfo(type), new NoHardware())
        {
            foreach (var (id, row, column) in keys)
                AddLed(id, new Point(column * 19, row * 19), new Size(19, 19));
        }
    }

    private sealed class BoardInfo(RGBDeviceType type) : IRGBDeviceInfo
    {
        public RGBDeviceType DeviceType => type;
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
