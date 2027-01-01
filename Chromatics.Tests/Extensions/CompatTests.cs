using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using Chromatics.Tests.Effects;
using RGB.NET.Core;

namespace Chromatics.Tests.Extensions;

public class CompatTests
{
    private readonly RGBSurface _surface;
    private readonly Led _led;

    public CompatTests()
    {
        (_surface, var leds) = TestBoard.Create(RGBDeviceType.Keyboard, [(LedId.Keyboard_A, 0, 0)]);
        _led = leds[0];
    }

    [Fact]
    public void Decorator_StepsOncePerFrameUntilItIsRemoved()
    {
        var group = new EffectLedGroup(_surface, [_led]);
        var counter = new Counter(_surface);
        group.AddDecorator(counter);
        group.AddDecorator(counter);

        _surface.Update();
        _surface.Update();
        Assert.Equal(2, counter.Steps);

        group.RemoveAllDecorators();
        _surface.Update();
        Assert.Equal(2, counter.Steps);
        Assert.Empty(group.Decorators);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void DisabledDecorator_StepsOnlyWhenAskedTo(bool updateIfDisabled, int expected)
    {
        var counter = new Counter(_surface, updateIfDisabled) { IsEnabled = false };
        new EffectLedGroup(_surface, [_led]).AddDecorator(counter);

        _surface.Update();

        Assert.Equal(expected, counter.Steps);
    }

    [Fact]
    public void Paint_BlendsOverTheColourAlreadyThere()
    {
        _led.Paint(Rgb.Of(255, 0, 0));
        _led.Paint(Rgb.Of(0.5f, 0f, 0f, 1f));
        _surface.Update();

        Assert.Equal((128, 0, 128), (_led.Output.R8, _led.Output.G8, _led.Output.B8));
    }

    [Fact]
    public void Rgb_ClampsLikeVersion3()
    {
        var color = Rgb.Of(300, -5, 128);

        Assert.Equal((255, 0, 128), (color.R8, color.G8, color.B8));
    }

    [Fact]
    public void SetLeds_ChangesWhatTheGroupPaints()
    {
        var group = new EffectLedGroup(_surface, []) { Brush = new SolidColorBrush(Rgb.Of(0, 200, 0)) };
        Assert.Empty(group);

        group.SetLeds([_led]);
        _surface.Update();

        Assert.Equal(200, _led.Output.G8);
    }

    // The title animation adds every LED twice.
    [Fact]
    public void RepeatedLeds_ArePaintedOnce()
    {
        _led.Paint(Rgb.Of(0, 0, 0));
        var group = new EffectLedGroup(_surface, [_led, _led]) { Brush = new SolidColorBrush(Rgb.Of(0.5f, 1f, 1f, 1f)) };

        _surface.Update();

        Assert.Single(group);
        Assert.Equal(128, _led.Output.R8);
    }

    [Fact]
    public void Flash_RunsOutWhileItsGroupIsNotDrawn()
    {
        var clock = new ManualClock();
        var (surface, leds) = TestBoard.Create(RGBDeviceType.Keyboard, [(LedId.Keyboard_A, 0, 0)], clock);
        var brush = new SolidColorBrush(Rgb.Of(255, 255, 255));
        brush.AddDecorator(new ShotFlashDecorator(surface) { Interval = 0.1f, Repetitions = 1 });
        _ = new EffectLedGroup(null, leds) { Brush = brush };

        for (int i = 0; i < 40; i++)
        {
            clock.Advance(0.05);
            surface.Update();
        }

        Assert.Empty(brush.Decorators);
        Assert.Equal(0, brush.Opacity);
    }

    // Raid effects rely on this: dynamic layers stay visible over them.
    [Fact]
    public void DirectPainting_SitsUnderEveryGroup()
    {
        _ = new EffectLedGroup(_surface, [_led]) { ZIndex = 10, Brush = new SolidColorBrush(Rgb.Of(0, 255, 0)) };
        _surface.Updating += (_, _) => _led.Paint(Rgb.Of(255, 0, 0));

        _surface.Update();

        Assert.Equal((0, 255), (_led.Output.R8, _led.Output.G8));
    }

    // 3.2 leaves the newest group at the bottom until another one attaches.
    [Fact]
    public void ZIndexSetAfterAttaching_CountsFromTheNextFrame()
    {
        _ = new EffectLedGroup(_surface, [_led]) { ZIndex = 2, Brush = new SolidColorBrush(Rgb.Of(255, 0, 0)) };
        var flash = new EffectLedGroup(_surface, [_led]) { ZIndex = 3, Brush = new SolidColorBrush(Rgb.Of(0, 255, 0)) };
        _surface.Update();
        Assert.Equal((0, 255), (_led.Output.R8, _led.Output.G8));

        flash.ZIndex = 1;
        _surface.Update();
        Assert.Equal((255, 0), (_led.Output.R8, _led.Output.G8));
    }

    // Bytes pick the 4.0 constructor that only throws, and it still compiles.
    [Fact]
    public void ByteChannels_KeepTheirOrder()
    {
        var color = Rgb.FromArgb(51, 255, 102, 0);

        Assert.Equal(0.2f, color.A, 3);
        Assert.Equal(1f, color.R, 3);
        Assert.Equal(0.4f, color.G, 3);
        Assert.Equal(0f, color.B, 3);
    }

    private sealed class Counter(RGBSurface surface, bool updateIfDisabled = false)
        : SurfaceDecorator(surface, updateIfDisabled), IGroupDecorator
    {
        public int Steps { get; private set; }
        protected override void Update(double deltaTime) => Steps++;
    }
}
