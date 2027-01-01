// Aliases do not cross projects, so this repeats the one in RgbNetCompat.cs.
global using EffectLedGroup = RGB.NET.Core.ListLedGroup;
using System.Reflection;
using Chromatics.Extensions.RGB.NET.Decorators;
using RGB.NET.Core;
using RGB.NET.Presets.Decorators;
using RGB.NET.Presets.Textures;
using RGB.NET.Presets.Textures.Gradients;

namespace Chromatics.Tests.Effects;

// RGB.NET 3.2 half of the recorder.
internal sealed class EffectStage
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly ListLedGroup _background;
    private IDecorator? _effect;
    private MethodInfo? _step;

    public EffectStage(RGBDeviceType type, IEnumerable<(LedId Id, int Row, int Column)> keys)
    {
        var board = new Board(type, keys);
        Surface.Attach(board);
        Leds = [.. board];
        _background = new ListLedGroup(Surface, Leds) { Brush = new SolidColorBrush(new Color(10, 20, 30)) };
        Surface.Update();
        Group = new ListLedGroup(Surface, Leds) { ZIndex = 1 };
    }

    public static IEnumerable<string> Replaced => [];

    public RGBSurface Surface { get; } = new();
    public IReadOnlyList<Led> Leds { get; }
    public ListLedGroup Group { get; }

    public static bool IsEffect(Type type) =>
        type.IsAssignableTo(typeof(ILedGroupDecorator))
        || type.IsAssignableTo(typeof(IBrushDecorator))
        || type.IsAssignableTo(typeof(IGradientDecorator));

    public IDecorator? CreateReplaced(string effect, bool alternate) => null;

    public void Show(IDecorator effect, bool alternate)
    {
        if (effect is ShotFlashDecorator flash && alternate)
            (flash.Attack, flash.Decay, flash.SustainValue, flash.Repetitions) = (0.4f, 0.3f, 0.5f, 3);

        switch (effect)
        {
            case ILedGroupDecorator forGroup:
                Group.AddDecorator(forGroup);
                // Group effects paint over what the last frame left behind.
                _background.Detach();
                break;
            case IBrushDecorator forBrush:
                var solid = new SolidColorBrush(new Color(255, 40, 0));
                solid.AddDecorator(forBrush);
                Group.Brush = solid;
                break;
            case IGradientDecorator forGradient:
                var gradient = new LinearGradient(
                    new GradientStop(0f, new Color(0, 0, 0)), new GradientStop(0.2f, new Color(255, 0, 0)),
                    new GradientStop(0.5f, new Color(0, 255, 0)), new GradientStop(0.95f, new Color(0, 0, 255)))
                    { WrapGradient = true };
                gradient.AddDecorator(forGradient);
                var size = new Size(100, 100);
                Group.Brush = new TextureBrush(alternate
                    ? new ConicalGradientTexture(size, gradient)
                    : new LinearGradientTexture(size, gradient));
                break;
        }

        // The surface would also step the effect by the real clock.
        typeof(RGBSurface).GetField("Updating", Hidden)!.SetValue(Surface, null);
        _effect = effect;
        _step = effect.GetType().GetMethod("Update", Hidden, [typeof(double)])!;
    }

    public void Step(double seconds)
    {
        _step!.Invoke(_effect, [seconds]);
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
