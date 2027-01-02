using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using RGB.NET.Core;

namespace Chromatics.Tests.Effects;

public sealed class SurfaceDecoratorTests
{
    private readonly EffectStage _stage = new(new EffectVariant("three lights") { StripLights = 3 });

    // An effect that missed time would fall behind the music.
    [Fact]
    public void AShortStall_CountsInFull_ASleepingPcDoesNot()
    {
        var effect = new Recorder(_stage.Surface);
        _stage.Group.AddDecorator(effect);

        _stage.Step(0.05);
        _stage.Step(3);
        _stage.Step(3600);

        Assert.Equal([0.05, 3, 5], effect.Steps.Select(s => Math.Round(s, 3)));
    }

    [Fact]
    public void AFailingEffect_LeavesTheSurfaceRunning()
    {
        _stage.Group.AddDecorator(new Recorder(_stage.Surface) { Fails = true });
        var other = new Recorder(_stage.Surface);
        _stage.Group.AddDecorator(other);

        _stage.Step(0.05);
        _stage.Step(0.05);

        Assert.Equal(2, other.Steps.Count);
    }

    [Fact]
    public void AOneShotStrobe_LightsUpBeforeItEnds()
    {
        var strobe = new StrobeDecorator(_stage.Group, 200, 200, false, [Rgb.Of(255, 0, 0)], _stage.Surface, oneshot: true);
        _stage.Show(nameof(StrobeDecorator), strobe);

        int brightest = 0;
        for (int frame = 0; frame < 60; frame++)
        {
            _stage.Step(0.05);
            brightest = Math.Max(brightest, _stage.Leds.Max(l => l.Output.R8));
        }

        Assert.InRange(brightest, 150, 255);
        Assert.DoesNotContain(strobe, _stage.Group.Decorators);
    }

    private sealed class Recorder(RGBSurface surface) : SurfaceDecorator(surface), IGroupDecorator
    {
        public List<double> Steps { get; } = [];
        public bool Fails { get; init; }

        protected override void Update(double deltaTime)
        {
            if (Fails) throw new InvalidOperationException("broken");
            Steps.Add(deltaTime);
        }
    }
}
