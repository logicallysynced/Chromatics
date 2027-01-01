using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using Chromatics.Layers;
using Chromatics.Models;
using RGB.NET.Core;

namespace Chromatics.DecoratorHarnessUI;

public enum EffectKind { Decorator, Raid, Weather, Saved }

/// <summary>An effect to try: a decorator with starting values, a catalog entry or a saved preset.</summary>
public sealed record HarnessEffect(string Name, EffectKind Kind, EffectColors Colors, EffectRecipe Recipe)
{
    /// <summary>The app's raid effect it comes from, if any. The printed code keeps when that one plays.</summary>
    public RaidEffect? Raid { get; init; }

    /// <summary>The app's weather effect it comes from, if any.</summary>
    public WeatherEffect? Weather { get; init; }

    public string DisplayName => Kind switch
    {
        EffectKind.Raid => $"[Raid]  {Name}",
        EffectKind.Weather => $"[Weather]  {Name}",
        EffectKind.Saved => $"[Saved]  {Name}",
        _ => Name,
    };
}

/// <summary>
/// One recipe for every decorator. Raid and weather effects come from the
/// app's own catalog, so they need nothing here.
/// </summary>
public static class EffectSamples
{
    private static readonly Color _black = Rgb.Of(0, 0, 0), _white = Rgb.Of(255, 255, 255), _red = Rgb.Of(255, 0, 0),
        _green = Rgb.Of(0, 128, 0), _lime = Rgb.Of(0, 255, 0), _blue = Rgb.Of(0, 0, 255), _yellow = Rgb.Of(255, 255, 0),
        _cyan = Rgb.Of(0, 255, 255), _magenta = Rgb.Of(255, 0, 255), _purple = Rgb.Of(128, 0, 128);

    private static HarnessEffect Sample(string name, EffectRecipe recipe, Color baseColor, params Color[] highlights) =>
        new(name, EffectKind.Decorator, new EffectColors(baseColor, highlights), recipe);

    public static IReadOnlyList<HarnessEffect> Decorators { get; } =
    [
        Sample("StarfieldDecorator", new(c => new StarfieldDecorator(c.Group, 10, 25, 600, c.Highlights, c.Surface, false, c.Base)), _black, _white),
        Sample("FastStarfieldDecorator", new(c => new FastStarfieldDecorator(c.Group, 10, 10, 200, c.Highlights, c.Surface, 1, false, c.Base)), _black, _white),
        Sample("BPMStarfieldDecorator", new(c => new BPMStarfieldDecorator(c.Group, 10, 128, 80, c.Highlights, c.Surface, 1, false, c.Base)), _black, _white),
        Sample("BPMFastStarfieldDecorator", new(c => new BPMFastStarfieldDecorator(c.Group, 10, 198, 80, c.Highlights, c.Surface, 2, false, c.Base)), _black, _blue, _purple),
        Sample("StrobeDecorator", new(c => new StrobeDecorator(c.Group, 120, 60, true, c.Highlights, c.Surface, false, c.Base, false)), _black, _white),
        Sample("PulseDecorator", new(c => new PulseDecorator(c.Group, 60, 4, 400, c.Highlights[0], c.Surface, RGBDeviceType.Keyboard, false, c.Base, false)), _black, _white),
        Sample("BPMPWMDecorator", new(c => new BPMPWMDecorator(c.Group, 162, 1, c.Highlights, 0.1, 4, c.Surface, false, c.Base)), _black, _red, _blue),
        Sample("BPMSINDecorator", new(c => new BPMSINDecorator(c.Group, 128, 1, c.Highlights, 0.25, 4, c.Surface, false, c.Base)), _black, _red, _blue),
        Sample("ArenaLightShowDecorator", new(c => new ArenaLightShowDecorator(c.Group, 20, 3, 1, c.Highlights, c.Surface, false, c.Base)), _black, _cyan, _magenta),
        Sample("BlockFallEffect", new(c => new BlockFallEffect(c.Group, 6, 3, 2, c.Highlights, c.Surface, BlockFallEffect.Direction.TopToBottom, c.Base)), _black, _red, _green, _blue),
        Sample("ShotFlashDecorator", new(c => new ShotFlashDecorator(c.Surface) { Attack = 0.05f, Decay = 0.15f, Sustain = 0.4f, Release = 0.4f, Repetitions = 0 }), _black, _white),
        Sample("RippleBrushDecorator", new(c => new RippleBrushDecorator(c.Group, c.Surface, LedId.Keyboard_J, 12, 2, c.Highlights[0])), _black, _white),
        Sample("GradientMotion.PerBeat", new(c => GradientMotion.PerBeat(c.Surface, 32, true), new(Conical: false, (0f, 1), (0.5f, 2), (1f, 3))), _black, _red, _green, _blue),
        Sample("GradientMotion.PerSecond", new(c => GradientMotion.PerSecond(c.Surface, 180, true), new(Conical: false, (0f, 1), (0.5f, 2), (1f, 3))), _black, _red, _green, _blue),
        Sample("AudioVisualizerEffect", new(c => new AudioVisualizerEffect(c.Group, c.Highlights, c.Surface, c.Base)), _black, _green, _yellow, _red),
        Sample("FireEffect", new(c => new FireEffect(c.Group, 1.5, 3, c.Highlights, c.Surface, c.Base)), _black, Rgb.Of(20, 0, 0), Rgb.Of(200, 40, 0), Rgb.Of(255, 120, 0), Rgb.Of(255, 220, 50)),
        Sample("LaserEffect", new(c => new LaserEffect(c.Group, 8, 1.5, 0.3, c.Highlights, c.Surface, LaserEffect.LaserDirection.RandomAll, c.Base)), _black, _cyan, _magenta, _lime),
        Sample("BPMLaserEffect", new(c => new BPMLaserEffect(c.Group, 120, 1, 1.5, c.Highlights, c.Surface, LaserEffect.LaserDirection.RandomAll, c.Base)), _black, _cyan, _magenta, _lime),
        Sample("BPMLaserEffect2", new(c => new BPMLaserEffect2(c.Group, 130, 1, 1.5, 3, c.Highlights, c.Surface, LaserEffect.LaserDirection.RandomAll, c.Base)), _black, _cyan, _magenta, _lime, _yellow),
        Sample("CircularPulseEffect", new(c => new CircularPulseEffect(c.Group, 6, 12, 0.5, 2, c.Highlights, c.Surface, c.Base)), _black, Rgb.Of(0, 200, 255), Rgb.Of(255, 0, 200), Rgb.Of(0, 255, 100)),
        Sample("BPMCircularPulseEffect", new(c => new BPMCircularPulseEffect(c.Group, 120, 1, 12, 2, c.Highlights, c.Surface, c.Base)), _black, Rgb.Of(0, 200, 255), Rgb.Of(255, 0, 200), Rgb.Of(0, 255, 100)),
        Sample("BPMRippleDecorator", new(c => new BPMRippleDecorator(c.Group, 128, 1, 2, c.Highlights, c.Surface, c.Base)), _black, Rgb.Of(0, 150, 255), Rgb.Of(255, 50, 200), Rgb.Of(0, 255, 150)),
        Sample("BPMChaseDecorator", new(c => new BPMChaseDecorator(c.Group, 128, 5, c.Highlights, c.Surface, c.Base)), _black, Rgb.Of(255, 0, 100), Rgb.Of(0, 100, 255), Rgb.Of(255, 200, 0)),
        Sample("BPMChaseRandom", new(c => new BPMChaseRandom(c.Group, 140, 0, 1, c.Highlights, c.Surface, c.Base)), _black, _cyan, _magenta, _yellow),
        Sample("MatrixEffect", new(c => new MatrixEffect(c.Group, 8, 0.5, 8, c.Highlights, c.Surface, MatrixEffect.MatrixDirection.Down, c.Base)), _black, Rgb.Of(0, 255, 100), Rgb.Of(0, 200, 60)),
        Sample("BPMMatrixEffect", new(c => new BPMMatrixEffect(c.Group, 110, 1, 0.5, 8, c.Highlights, c.Surface, MatrixEffect.MatrixDirection.Down, c.Base)), _black, Rgb.Of(0, 255, 100), Rgb.Of(0, 200, 60)),
        Sample("BPMThunderstrikeEffect", new(c => new BPMThunderstrikeEffect(c.Group, 95, 4, 0.6, c.Highlights, c.Surface, c.Base)), Rgb.Of(40, 0, 0), Rgb.Of(255, 220, 180), Rgb.Of(255, 100, 80)),
        Sample("BPMHeartbeatEffect", new(c => new BPMHeartbeatEffect(c.Group, 72, 2, c.Highlights, c.Surface, c.Base)), Rgb.Of(20, 0, 0), Rgb.Of(255, 30, 50), Rgb.Of(255, 100, 100)),
        Sample("BPMEqualizerEffect", new(c => new BPMEqualizerEffect(c.Group, 120, 0.5, c.Highlights, c.Surface, c.Base)), _black, _lime, Rgb.Of(255, 200, 0), _red),
        Sample("BPMSpinnerEffect", new(c => new BPMSpinnerEffect(c.Group, 130, 1, 60, c.Highlights, c.Surface, c.Base)), _black, Rgb.Of(0, 200, 255), Rgb.Of(255, 0, 200), Rgb.Of(255, 200, 0)),
        Sample("SnowstormDecorator", new(c => new SnowstormDecorator(c.Group, 14, 4, c.Highlights, c.Surface, SnowstormDecorator.SnowDirection.TopToBottom, c.Base)), Rgb.Of(0, 10, 30), _white, Rgb.Of(180, 220, 255)),
        Sample("BPMSnowstormDecorator", new(c => new BPMSnowstormDecorator(c.Group, 128, 4, 14, c.Highlights, c.Surface, SnowstormDecorator.SnowDirection.TopToBottom, c.Base)), Rgb.Of(0, 10, 30), _white, Rgb.Of(180, 220, 255)),
        Sample("PinwheelEffect", new(c => new PinwheelEffect(c.Group, 90, 4, 0.5, c.Highlights, c.Surface, c.Base)), _black, _red, _yellow, _cyan, _magenta),
        Sample("BPMPinwheelEffect", new(c => new BPMPinwheelEffect(c.Group, 128, 1, 4, 0.5, c.Highlights, c.Surface, c.Base)), _black, _red, _yellow, _cyan, _magenta),
        Sample("BlueParticlesEffect", new(c => new BlueParticlesEffect(c.Group, 18, 2, c.Highlights, c.Surface, c.Base)), Rgb.Of(0, 0, 40), Rgb.Of(0, 120, 255), Rgb.Of(80, 200, 255), Rgb.Of(160, 230, 255)),
        Sample("BPMBlueParticlesEffect", new(c => new BPMBlueParticlesEffect(c.Group, 128, 2, 6, c.Highlights, c.Surface, c.Base)), Rgb.Of(0, 0, 40), Rgb.Of(0, 120, 255), Rgb.Of(80, 200, 255), Rgb.Of(160, 230, 255)),
        Sample("CloudsEffect", new(c => new CloudsEffect(c.Group, 1.5, 0.85, c.Highlights, c.Surface, c.Base)), Rgb.Of(40, 90, 160), Rgb.Of(220, 230, 240), _white),
        Sample("BPMCloudsEffect", new(c => new BPMCloudsEffect(c.Group, 100, 8, 0.85, c.Highlights, c.Surface, c.Base)), Rgb.Of(40, 90, 160), Rgb.Of(220, 230, 240), _white),
        Sample("ReactiveKeyboardEffect", new(c => new ReactiveKeyboardEffect(c.Group, LedId.Keyboard_Enter, 14, 2, c.Highlights, c.Surface, c.Base, false)), _black, Rgb.Of(0, 200, 255)),
        Sample("WireframeEffect", new(c => new WireframeEffect(c.Group, 8, 0.5, 0.8, c.Surface, WireframeEffect.PillarMode.Random, c.Base)), _black, _white),
        Sample("BPMWireframeEffect", new(c => new BPMWireframeEffect(c.Group, 128, 1, 0.8, c.Surface, WireframeEffect.PillarMode.Random, c.Base)), _black, _white),
        Sample("OneShotPulseEffect", new(c => new OneShotPulseEffect(c.Group, 12, 2.5, c.Highlights, c.Surface, c.Base)), _black, _white),
    ];

    /// <summary>Everything to choose from, with the palette's default colours for raids and weather.</summary>
    public static IEnumerable<HarnessEffect> All()
    {
        var palette = new PaletteColorModel();
        return Decorators
            .Concat(EffectCatalog.Raid.Select(e => new HarnessEffect(e.Name, EffectKind.Raid, e.Colors(palette), e.Recipe) { Raid = e }))
            .Concat(EffectCatalog.Weather.Select(e => new HarnessEffect(e.Name, EffectKind.Weather, e.Colors(palette), e.Recipe) { Weather = e }));
    }
}
