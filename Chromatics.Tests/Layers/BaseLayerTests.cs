using Chromatics.Enums;
using Chromatics.Layers;
using Sharlayan.Core.Enums;

namespace Chromatics.Tests.Layers;

/// <summary>The backgrounds that follow the game, next to the two that do not.</summary>
[Collection("Effects")]
public sealed class BaseLayerTests : LayerBench
{
    private const int Keys = 6;
    private const string Below = TestPalette.Below, Black = TestPalette.Black;

    /// <summary>Each background and its colour with the game as it starts: a warrior out of combat under fair skies.</summary>
    public static TheoryData<BaseLayerType, string> Backgrounds() => new()
    {
        { BaseLayerType.Static, "BaseColor" },
        { BaseLayerType.ReactiveWeather, "WeatherFairSkiesBase" },
        { BaseLayerType.BattleStance, "BattleNotEngaged" },
        { BaseLayerType.JobClasses, "JobWARBase" },
        { BaseLayerType.Black, Black },
    };

    [Theory]
    [MemberData(nameof(Backgrounds))]
    public async Task TheWholeDeviceIsPainted_WhateverItsSize(BaseLayerType type, string colour)
    {
        foreach (int keys in new[] { 1, 3, 5, 12, 22 })
        {
            var board = await PlugAsync(keys, $"board {keys}");
            Background(board, type);

            Tick(2);

            Assert.Equal(All(keys, colour), Shown(board));
        }
    }

    [Theory]
    [MemberData(nameof(Backgrounds))]
    public async Task ThroughTheLifeOfALayer(BaseLayerType type, string colour)
    {
        var board = await PlugAsync(Keys);
        var layer = Background(board, type);
        var painted = All(Keys, colour);
        Tick(2);
        Assert.Equal(painted, Shown(board));

        for (int tick = 0; tick < 30; tick++)
        {
            Tick();
            Assert.Equal(painted, Shown(board));
        }

        // A background that is switched off is black.
        Edit(layer, l => l.Enabled = false);
        Tick(2);
        Assert.Equal(All(Keys, Black), Shown(board));

        Edit(layer, l => l.Enabled = true);
        Tick(2);
        Assert.Equal(painted, Shown(board));

        Edit(layer, _ => { });
        Tick(2);
        Assert.Equal(painted, Shown(board));

        LogOut();
        Assert.Equal(All(Keys, Below), Shown(board));
        LogIn();
        Tick(2);
        Assert.Equal(painted, Shown(board));

        var player = Game.Player;
        Game.Player = null;
        Tick(4);
        Assert.Equal(painted, Shown(board));
        Game.Player = player;
        Tick();
        Assert.Equal(painted, Shown(board));

        Game.CanRead = false;
        Tick(3);
        Game.CanRead = true;
        Tick();
        Assert.Equal(painted, Shown(board));

        await ReplugAsync(board);
        Tick(2);
        Assert.Equal(painted, Shown(board));
    }

    [Theory]
    [MemberData(nameof(Backgrounds))]
    public async Task EditedWhileThePlayerIsMissing(BaseLayerType type, string colour)
    {
        var board = await PlugAsync(Keys);
        var layer = Background(board, type);
        Tick(2);
        var player = Game.Player;

        Game.Player = null;
        Tick();
        Edit(layer, _ => { });
        Tick(2);
        Game.Player = player;
        Tick(2);

        Assert.Equal(All(Keys, colour), Shown(board));
    }

    [Theory]
    [MemberData(nameof(Backgrounds))]
    public async Task ThePaletteChanged(BaseLayerType type, string colour)
    {
        if (type == BaseLayerType.Black) return;
        var board = await PlugAsync(Keys);
        Background(board, type);
        Tick(2);

        Palette.Recolor(colour, 250, 10, 250);
        PaletteSaved();
        Tick(2);

        Assert.Equal(All(Keys, colour), Shown(board));
        Assert.All(Colors(board), c => Assert.Equal("#FA0AFA", CatalogText.Hex(c)));
    }

    [Theory]
    [MemberData(nameof(Backgrounds))]
    public async Task ADynamicLayerShowsOverIt_AndTwoDevicesEachHaveTheirOwn(BaseLayerType type, string colour)
    {
        var board = await PlugAsync(Keys);
        var second = await PlugAsync(3, "second");
        Background(board, type);
        var other = Background(second, type);
        Dynamic(board, DynamicLayerType.Highlight, keys: board.Keys.Take(2));

        Tick(2);
        Assert.Equal(Filled(2, Keys, "HighlightColor", colour), Shown(board));
        Assert.Equal(All(3, colour), Shown(second));

        Edit(other, l => l.Enabled = false);
        Tick(2);
        Assert.Equal(Filled(2, Keys, "HighlightColor", colour), Shown(board));
        Assert.Equal(All(3, Black), Shown(second));
    }

    [Fact]
    public async Task TheTypeChanged()
    {
        var board = await PlugAsync(Keys);
        var layer = Background(board, BaseLayerType.Static);
        Tick(2);

        foreach (var (type, colour) in new[]
        {
            (BaseLayerType.ReactiveWeather, "WeatherFairSkiesBase"), (BaseLayerType.BattleStance, "BattleNotEngaged"),
            (BaseLayerType.JobClasses, "JobWARBase"), (BaseLayerType.Black, Black), (BaseLayerType.Static, "BaseColor"),
            (BaseLayerType.JobClasses, "JobWARBase"), (BaseLayerType.ReactiveWeather, "WeatherFairSkiesBase"),
        })
        {
            Edit(layer, l => l.layerTypeindex = (int)type);
            Tick(2);
            Assert.Equal(All(Keys, colour), Shown(board));
        }
    }

    [Fact]
    public async Task BattleStance_FollowsCombat()
    {
        var board = await PlugAsync(Keys);
        Background(board, BaseLayerType.BattleStance);

        foreach (bool inCombat in new[] { false, true, true, false, true })
        {
            Game.Me.CombatFlags = (byte)(inCombat ? 2 : 0);
            Tick(2);
            Assert.Equal(All(Keys, inCombat ? "BattleEngaged" : "BattleNotEngaged"), Shown(board));
        }

        // A zone change in the middle of a fight.
        var player = Game.Player;
        Game.Player = null;
        Tick(4);
        Assert.Equal(All(Keys, "BattleEngaged"), Shown(board));
        Game.Player = player;
        Game.Me.CombatFlags = 0;
        Tick();
        Assert.Equal(All(Keys, "BattleNotEngaged"), Shown(board));
    }

    [Theory]
    [InlineData(Actor.Job.PLD, "JobPLDBase")]
    [InlineData(Actor.Job.GLD, "JobPLDBase")]
    [InlineData(Actor.Job.WHM, "JobWHMBase")]
    [InlineData(Actor.Job.CUL, "JobCULBase")]
    [InlineData(Actor.Job.FSH, "JobFSHBase")]
    [InlineData(Actor.Job.PCT, "JobPCTBase")]
    [InlineData(Actor.Job.BST, "JobBSTBase")]
    public async Task JobClasses_FollowsTheJob(Actor.Job job, string colour)
    {
        var board = await PlugAsync(Keys);
        Background(board, BaseLayerType.JobClasses);
        Tick(2);

        Game.Me.Job = job;
        Tick();
        Assert.Equal(All(Keys, colour), Shown(board));

        Game.Me.Job = Actor.Job.WAR;
        Tick();
        Assert.Equal(All(Keys, "JobWARBase"), Shown(board));
    }

    [Theory]
    [InlineData("Middle La Noscea", "Rain", "WeatherRainBase")]
    [InlineData("Middle La Noscea", "Clear Skies", "WeatherClearSkiesBase")]
    [InlineData("Middle La Noscea", "Dust Storms", "WeatherDustStormsBase")]
    [InlineData("Middle La Noscea", "Umbral Static", "WeatherUmbralStaticBase")]
    [InlineData("Middle La Noscea", "A weather of a later patch", "WeatherUnknownBase")]
    [InlineData("Mare Lamentorum", "Moon Dust", "WeatherMoonDustBase")]
    [InlineData(null, "Rain", "WeatherRainBase")]
    public async Task Weather_ShowsTheStillColourWhenAnimationsAreOff(string? zone, string weather, string colour)
    {
        Effects.effect_reactiveweather = false;
        var board = await PlugAsync(Keys);
        Background(board, BaseLayerType.ReactiveWeather);
        Tick(2);
        Assert.Equal(All(Keys, "WeatherFairSkiesBase"), Shown(board));

        (Game.Zone, Game.Weather) = (zone, weather);
        Tick();
        Assert.Equal(All(Keys, colour), Shown(board));

        for (int tick = 0; tick < 20; tick++) Tick();
        Assert.Equal(All(Keys, colour), Shown(board));

        (Game.Zone, Game.Weather) = ("Middle La Noscea", "Fair Skies");
        Tick();
        Assert.Equal(All(Keys, "WeatherFairSkiesBase"), Shown(board));
    }

    // The game has no weather name until its data files are found, and while a zone loads.
    [Fact]
    public async Task Weather_WithoutAWeatherName_IsStillPainted()
    {
        var board = await PlugAsync(Keys);
        Background(board, BaseLayerType.ReactiveWeather);
        Game.Weather = null;

        Tick(3);

        Assert.DoesNotContain(Below, Shown(board));
    }

    [Fact]
    public async Task Weather_KeepsItsColourWhileTheWeatherIsUnknown()
    {
        Effects.effect_reactiveweather = false;
        var board = await PlugAsync(Keys);
        Background(board, BaseLayerType.ReactiveWeather);
        Game.Weather = "Rain";
        Tick(2);

        Game.Weather = null;
        Tick(3);
        Assert.Equal(All(Keys, "WeatherRainBase"), Shown(board));

        Game.Weather = "Rain";
        Tick();
        Assert.Equal(All(Keys, "WeatherRainBase"), Shown(board));
    }

    [Fact]
    public async Task Weather_EditedWhileTheWeatherIsUnknown_ShowsTheWeatherOnceItIsBack()
    {
        Effects.effect_reactiveweather = false;
        var board = await PlugAsync(Keys);
        var layer = Background(board, BaseLayerType.ReactiveWeather);
        Game.Weather = "Rain";
        Tick(2);

        Game.Weather = null;
        Tick();
        Edit(layer, _ => { });
        Tick(2);
        Game.Weather = "Rain";
        Tick(2);

        Assert.Equal(All(Keys, "WeatherRainBase"), Shown(board));
    }

    // Rain has an animation. It plays between the base colour of rain and its animation colour.
    [Fact]
    public async Task Weather_AnimatesOnlyWhileTheSettingAndTheDeviceAllowIt()
    {
        Effects.effect_reactiveweather = true;
        Effects.weather_rain_animation = true;
        var board = await PlugAsync(Keys);
        var layer = Background(board, BaseLayerType.ReactiveWeather);
        var effects = EffectLayer(board);
        Game.Weather = "Rain";
        Tick(2);
        Assert.True(IsAnimated(layer), "Rain does not animate.");

        // The toggle for all weather animations.
        Effects.effect_reactiveweather = false;
        Tick(2);
        Assert.False(IsAnimated(layer));
        Assert.Equal(All(Keys, "WeatherRainBase"), Shown(board));

        Effects.effect_reactiveweather = true;
        Tick(2);
        Assert.True(IsAnimated(layer));

        // The effect layer of a device switches its animations off.
        Edit(effects, l => l.Enabled = false);
        MappingLayers.MarkDeviceLayersForUpdate(board.Id);
        Tick(2);
        Assert.False(IsAnimated(layer));
        Assert.Equal(All(Keys, "WeatherRainBase"), Shown(board));

        Edit(effects, l => l.Enabled = true);
        MappingLayers.MarkDeviceLayersForUpdate(board.Id);
        Tick(2);
        Assert.True(IsAnimated(layer));

        // Weather without an animation stops it.
        Game.Weather = "Fair Skies";
        Tick();
        Assert.False(IsAnimated(layer));
        Assert.Equal(All(Keys, "WeatherFairSkiesBase"), Shown(board));

        Game.Weather = "Rain";
        Tick();
        Assert.True(IsAnimated(layer));
        Edit(layer, l => l.Enabled = false);
        Tick(2);
        Assert.False(IsAnimated(layer));
        Assert.Equal(All(Keys, Black), Shown(board));
    }

    private static bool IsAnimated(Layer layer) =>
        Chromatics.Core.RGBController.GetLiveLayerGroups().TryGetValue(layer.layerID, out var groups) && groups.Any(g => g.Decorators.Length > 0);
}
