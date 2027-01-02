using System.Runtime.CompilerServices;
using Chromatics.Layers;
using Chromatics.Models;
using Chromatics.Tests.Effects;
using RGB.NET.Core;

namespace Chromatics.Tests.Layers;

[Collection("Effects")]
public class EffectCatalogTests
{
    // The colours, speeds and zones of every effect. Each is tuned by ear to the music
    // of its fight, so a change here is one users hear and needs the maintainer's word.
    [Fact]
    public void EveryEffectIsAsItWasTuned()
    {
        var actual = EffectCatalog.Raid.Select(CatalogText.Of).Concat(EffectCatalog.Weather.Select(CatalogText.Of)).Select(Normalise).ToArray();
        var expected = Normalise(File.ReadAllText(Stored())).Trim().Split("\n\n");

        foreach (var (stored, now) in expected.Zip(actual)) Assert.Equal(stored, now);
        Assert.Equal(expected.Length, actual.Length);

        static string Normalise(string text) => text.ReplaceLineEndings("\n");
        static string Stored([CallerFilePath] string file = "") => Path.ChangeExtension(file, null)[..^"Tests".Length] + ".txt";
    }

    [Theory]
    [InlineData("Mare Lamentorum", "Fair Skies", nameof(PaletteColorModel.WeatherMoonDustBase))]
    [InlineData("Mare Lamentorum", "Moon Dust", nameof(PaletteColorModel.WeatherMoonDustBase))]
    [InlineData("Ultima Thule", "Fair Skies", nameof(PaletteColorModel.WeatherUltimaThuleAnimationBase))]
    [InlineData("Limsa Lominsa", "Fair Skies", nameof(PaletteColorModel.WeatherFairSkiesBase))]
    [InlineData("Limsa Lominsa", "Astromagnetic Storms", nameof(PaletteColorModel.WeatherAstromagneticStormBase))]
    [InlineData("Limsa Lominsa", "Something new", nameof(PaletteColorModel.WeatherUnknownBase))]
    public void WithoutAnimation_TheWeatherHasItsOwnColour(string zone, string weather, string field)
    {
        var palette = new PaletteColorModel();
        var mapping = (ColorMapping)typeof(PaletteColorModel).GetField(field)!.GetValue(palette)!;
        mapping.Color = System.Drawing.Color.FromArgb(12, 34, 56);
        Assert.Equal("#0C2238", CatalogText.Hex(ReactiveWeatherProcessor.GetStillColor(zone, weather, palette)));
    }

    public static TheoryData<string> Recipes() =>
        [.. EffectCatalog.Raid.Select(e => e.Name), .. EffectCatalog.Weather.Select(e => e.Name)];

    [Theory]
    [MemberData(nameof(Recipes))]
    public void EveryRecipeRunsOnAnyDevice(string name)
    {
        var palette = new PaletteColorModel();
        var (recipe, colors) = EffectCatalog.Raid.Where(e => e.Name == name).Select(e => (e.Recipe, e.Colors(palette)))
            .Concat(EffectCatalog.Weather.Where(e => e.Name == name).Select(e => (e.Recipe, e.Colors(palette)))).Single();

        foreach (int lights in (int[])[1, 3, 60])
        {
            var clock = new ManualClock();
            var (surface, leds) = TestBoard.Create(RGBDeviceType.LedStripe, Enumerable.Range(0, lights).Select(i => (LedId.LedStripe1 + i, 0, i)), clock);
            var group = new Chromatics.Extensions.RGB.NET.EffectLedGroup(surface, leds);
            var running = recipe.Start(group, surface, colors);
            for (int i = 0; i < 100; i++) { clock.Advance(0.05); surface.Update(); }
            Assert.True(running.IsOnGroup);
            running.Stop();
            surface.Dispose();
        }
    }

    [Fact]
    public void NamesAreUnique() => Assert.Distinct(Recipes().Select(r => r.Data));

    [Fact]
    public void EveryZoneHasOneEffectForOtherMusic() =>
        Assert.All(EffectCatalog.Raid.SelectMany(e => e.Zones).Distinct(),
            zone => Assert.Single(EffectCatalog.Raid, e => e.Zones.Contains(zone) && e.BgmId is null));

    [Theory]
    [InlineData("Mare Lamentorum", "Umbral Wind", "Umbral Wind (Mare Lamentorum)")]
    [InlineData("Ultima Thule", "Umbral Wind", "Umbral Wind")]
    [InlineData("Ultima Thule", "Fair Skies", "Fair Skies (Ultima Thule)")]
    [InlineData("Limsa Lominsa", "Fair Skies", null)]
    [InlineData("Limsa Lominsa", "Dust Storms", "Dust Storms / Sandstorms")]
    public void AZoneComesBeforeTheWeatherInGeneral(string zone, string weather, string? expected) =>
        Assert.Equal(expected, EffectCatalog.WeatherFor(zone, weather).FirstOrDefault()?.Name);

    [Theory]
    [InlineData("Arcadia", 20242u, nameof(PaletteColorModel.RaidEffectM12SKeyHighlight))]
    [InlineData("Arcadia", 5u, nameof(PaletteColorModel.RaidEffectM12KeyHighlight))]
    [InlineData("Hunter's Ring", 20150u, nameof(PaletteColorModel.RaidEffectM8SKeyHighlight))]
    [InlineData("The Ageless Necropolis", 5u, nameof(PaletteColorModel.RaidEffectNecronKeyHighlight))]
    public void HighlightedKeysUseTheColourOfTheFight(string zone, uint bgm, string field)
    {
        var palette = new PaletteColorModel();
        Assert.Same(typeof(PaletteColorModel).GetField(field)!.GetValue(palette), EffectCatalog.RaidFor(zone, bgm)!.KeyColor!(palette));
    }
}
