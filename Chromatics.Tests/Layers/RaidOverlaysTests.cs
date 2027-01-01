using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using Chromatics.Layers;
using Chromatics.Models;
using Chromatics.Tests.Effects;
using RGB.NET.Core;

namespace Chromatics.Tests.Layers;

[Collection("Effects")]
public sealed class RaidOverlaysTests : IDisposable
{
    private const int First = 90001, Second = 90002;

    private readonly ManualClock _clock = new();
    private readonly RGBSurface _surface;
    private readonly Led[] _leds;
    private readonly RaidOverlays _overlays;

    public RaidOverlaysTests()
    {
        EffectRandom.Seed = 1;
        var variant = new EffectVariant("keyboard") { Keyboard = Chromatics.Enums.KeyboardLocalization.qwerty };
        (_surface, var leds) = TestBoard.Create(variant.DeviceType, variant.Keys(), _clock);
        _leds = [.. leds];
        _overlays = new RaidOverlays(_surface);
    }

    public void Dispose()
    {
        _overlays.Dispose();
        _surface.Dispose();
        EffectRandom.Seed = null;
    }

    public static TheoryData<string> Names() => [.. EffectCatalog.Raid.Select(e => e.Name)];

    private static RaidScene SceneOf(string name, uint bgm = 0) =>
        new(RaidSceneKind.Effect, EffectCatalog.Raid.Single(e => e.Name == name), bgm);

    private void Step()
    {
        _clock.Advance(0.05);
        _surface.Update();
    }

    private string Picture() => string.Join(" ", _leds.Select(l => l.Output.ToString()));

    private List<string> Play(Action everyTick)
    {
        var frames = new List<string>();
        for (int i = 0; i < 200; i++)
        {
            if (i % 4 == 0) everyTick();
            Step();
            frames.Add(Picture());
        }
        return frames;
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void TheEffectMoves_AndIsNotRestartedByTheGameLoop(string name)
    {
        var scene = SceneOf(name);
        var shown = Play(() => _overlays.Show(First, 1, _leds, scene));
        Assert.True(shown.Distinct().Count() > 5, $"{name} stands still.");

        using var other = new RaidOverlaysTests();
        other._overlays.Show(First, 1, other._leds, scene);
        Assert.Equal(other.Play(() => { }), shown);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void DynamicLayersShowOverTheEffect(string name)
    {
        var gauge = new EffectLedGroup(_surface, [_leds[0]]) { ZIndex = 2, Brush = new SolidColorBrush(Rgb.Of(0, 255, 0)) };
        for (int i = 0; i < 60; i++)
        {
            _overlays.Show(First, 1, _leds, SceneOf(name));
            Step();
            Assert.Equal((0, 255, 0), (_leds[0].Output.R8, _leds[0].Output.G8, _leds[0].Output.B8));
        }
        gauge.Detach();
    }

    [Fact]
    public void WhenTheMusicChanges_EveryDeviceMovesOn()
    {
        Led[] left = _leds[..40], right = _leds[40..];
        string[] scenes = ["Hunter's Ring (Howling Blade)", "Hunter's Ring, second music (Howling Blade)"];
        foreach (var name in scenes)
        {
            _overlays.Show(First, 1, left, SceneOf(name));
            _overlays.Show(Second, 1, right, SceneOf(name));
            for (int i = 0; i < 40; i++) Step();
        }

        // Only the second device is left, so this is its picture.
        _overlays.Hide(First);
        var pulse = EffectCatalog.Raid.Single(e => e.Name == scenes[1]).Colors(new PaletteColorModel()).Highlights;
        for (int i = 0; i < 40; i++)
        {
            Step();
            Assert.All(right, l => Assert.Contains(pulse, c => IsShadeOf(l.Output, c)));
        }
    }

    // The pulse fades its colours to black and never blends two of them.
    private static bool IsShadeOf(Color shown, Color full)
    {
        float level = Math.Max(shown.R / Math.Max(full.R, 0.001f), Math.Max(shown.G / Math.Max(full.G, 0.001f), shown.B / Math.Max(full.B, 0.001f)));
        return level <= 1.01f && Math.Abs(shown.R - full.R * level) < 0.02f && Math.Abs(shown.G - full.G * level) < 0.02f && Math.Abs(shown.B - full.B * level) < 0.02f;
    }

    [Fact]
    public void TheFlashCoversHighlightedKeys()
    {
        _ = new EffectLedGroup(_surface, [_leds[0]]) { ZIndex = 600, Brush = new SolidColorBrush(Rgb.Of(0, 255, 0)) };
        _overlays.Show(First, 1, _leds, new RaidScene(RaidSceneKind.RedFlash));
        Step();
        Assert.All(_leds, l => Assert.Equal((255, 0, 0), (l.Output.R8, l.Output.G8, l.Output.B8)));
    }

    [Fact]
    public void AnEffectClearedFromOutside_StartsAgain()
    {
        var scene = SceneOf("Rebel Ring (Sugar Riot)");
        _overlays.Show(First, 1, _leds, scene);
        Chromatics.Core.RGBController.StopEffects();
        var frames = Play(() => _overlays.Show(First, 1, _leds, scene));
        Assert.True(frames.Distinct().Count() > 5);
    }
}
