using System.Linq.Expressions;
using Chromatics.Layers;
using Chromatics.Models;
using Chromatics.Tests.Effects;
using RGB.NET.Core;

namespace Chromatics.Tests.Layers;

[Collection("Effects")]
public class EffectCatalogTests
{
    // Each effect is tuned by ear to the music of its fight. A change here is a
    // change users hear, so it needs the maintainer's word.
    private static readonly Dictionary<string, (int Bpm, double? BeatsPerCycle)> _tempo = new()
    {
        ["Summit of Everkeep (Zoraal Ja)"] = (198, null),
        ["Scratching Ring (Black Cat)"] = (31, null),
        ["Blasting Ring (Brute Bomber)"] = (27, null),
        ["The Thundering (Wicked Thunder)"] = (162, null),
        ["Groovy Ring (Dancing Green)"] = (60, 2),
        ["Rebel Ring (Sugar Riot)"] = (160, null),
        ["Demolition Site (Brute Abombinator)"] = (178, 2),
        ["Hunter's Ring (Howling Blade)"] = (272, null),
        ["Hunter's Ring, second music (Howling Blade)"] = (164, 4),
        ["Ring Noir (M9)"] = (47, null),
        ["The X-Ring (M10)"] = (180, 4),
        ["The Crown (M11)"] = (135, 4),
        ["Arcadia P1, before the flash"] = (360, null),
        ["Arcadia P1, after the flash"] = (360, null),
        ["Arcadia P2"] = (165, 4),
        ["Hell on Rails"] = (110, 2),
        ["The Ageless Necropolis / The Lightless Abyss"] = (160, 8),
        ["Recollection"] = (27, null),
        ["The Unmaking"] = (175, null),
        ["Akh Afah Amphitheatre (Shiva)"] = (272, null),
        ["Akh Afah Amphitheatre, second music (Shiva)"] = (164, 4),
    };

    [Fact]
    public void EveryFightKeepsItsTempo()
    {
        var actual = EffectCatalog.Raid
            .Select(e => (e.Name, Settings: SettingsOf(e.Recipe)))
            .Where(e => e.Settings.ContainsKey("bpm"))
            .ToDictionary(e => e.Name, e => ((int)e.Settings["bpm"]!, (double?)e.Settings.GetValueOrDefault("beatsPerCycle")));
        Assert.Equal(_tempo, actual);
    }

    private static Dictionary<string, object?> SettingsOf(EffectRecipe recipe)
    {
        var (parameters, arguments) = recipe.Build.Body switch
        {
            NewExpression created => (created.Constructor!.GetParameters(), created.Arguments),
            MethodCallExpression call => (call.Method.GetParameters(), call.Arguments),
            var other => throw new NotSupportedException(other.ToString()),
        };
        return parameters.Zip(arguments).Where(a => a.Second is ConstantExpression)
            .ToDictionary(a => a.First.Name!, a => ((ConstantExpression)a.Second).Value);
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
    [InlineData("Hunting Ground", 20150u, nameof(PaletteColorModel.RaidEffectM8SKeyHighlight))]
    [InlineData("The Lightless Abyss", 5u, nameof(PaletteColorModel.RaidEffectNecronKeyHighlight))]
    public void HighlightedKeysUseTheColourOfTheFight(string zone, uint bgm, string field)
    {
        var palette = new PaletteColorModel();
        Assert.Same(typeof(PaletteColorModel).GetField(field)!.GetValue(palette), EffectCatalog.RaidFor(zone, bgm)!.KeyColor!(palette));
    }
}
