using System.Reflection;
using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using Chromatics.Layers;
using RGB.NET.Core;
using Sharlayan.Core;
using Sharlayan.Core.Enums;

namespace Chromatics.Tests.Layers;

/// <summary>
/// The effects of the effect layer. They animate with the real clock, so these tests
/// check when an effect starts and stops, and the colour of the keys while it is idle.
/// </summary>
[Collection("Effects")]
public sealed class EffectLayerTests : LayerBench
{
    private const int Keys = 6;
    private const string Below = TestPalette.Below;

    private Board _board = null!;
    private Layer _background = null!, _effects = null!;

    private async Task StartAsync()
    {
        _board = await PlugAsync(Keys);
        _background = Background(_board, BaseLayerType.Static);
        _effects = EffectLayer(_board);
        Tick(2);
        AssertIdle();
    }

    private void AssertIdle() => Assert.Equal(All(Keys, "BaseColor"), Shown(_board));

    // The flash or ripple that plays on the brush of an effect's group, if any.
    private static T? Playing<T>(Layer layer, int zIndex) where T : class, IDecorator =>
        (GroupAt(layer, zIndex)?.Brush as IDecoratable<IBrushDecorator>)?.Decorators.OfType<T>().FirstOrDefault(d => d.IsEnabled);

    private ShotFlashDecorator? Bell(Layer? layer = null) => Playing<ShotFlashDecorator>(layer ?? _effects, EffectZIndex.DutyFinderBell);

    private ShotFlashDecorator? Flash() => Playing<ShotFlashDecorator>(_effects, EffectZIndex.DamageFlash);

    private RippleBrushDecorator? CastRipple() => Playing<RippleBrushDecorator>(_effects, EffectZIndex.CastingSuccess);

    private RippleBrushDecorator? StatusRipple() => Playing<RippleBrushDecorator>(_effects, EffectZIndex.StatusInflicted);

    private static string ColourOf(RippleBrushDecorator ripple) =>
        CatalogText.Hex((Color)typeof(RippleBrushDecorator).GetField("ringColor", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(ripple)!);

    private string BrushColour(int zIndex) => Palette.NameOf(((SolidColorBrush)GroupAt(_effects, zIndex)!.Brush!).Color);

    // Switching the effect layer of a device off also asks each of its layers for an update.
    private void SetDeviceEffects(bool on)
    {
        Edit(_effects, l => l.Enabled = on);
        MappingLayers.MarkDeviceLayersForUpdate(_board.Id);
    }

    [Fact]
    public async Task Bell_FlashesWhileADutyWaits()
    {
        Effects.effect_dfbell = true;
        await StartAsync();
        Assert.Null(Bell());

        Game.BellPopped = true;
        Tick();
        Assert.NotNull(Bell());
        Assert.Equal("DutyFinderBell", BrushColour(EffectZIndex.DutyFinderBell));

        // It keeps the same flash for as long as the duty waits.
        var flash = Bell();
        Tick(10);
        Assert.Same(flash, Bell());

        // The game cannot be read for a moment.
        Game.CanRead = false;
        Tick(2);
        Assert.Same(flash, Bell());
        Game.CanRead = true;

        // Accepted or withdrawn.
        Game.BellPopped = false;
        Tick();
        Assert.Null(Bell());
        AssertIdle();

        Game.BellPopped = true;
        Tick();
        Assert.NotNull(Bell());
    }

    [Fact]
    public async Task Bell_StopsWithItsSettingAndWithTheEffectsOfTheDevice()
    {
        Effects.effect_dfbell = true;
        await StartAsync();
        Game.BellPopped = true;
        Tick();
        Assert.NotNull(Bell());

        Effects.effect_dfbell = false;
        Tick();
        Assert.Null(Bell());
        AssertIdle();

        // The duty still waits when the setting comes back.
        Effects.effect_dfbell = true;
        Tick(2);
        Assert.NotNull(Bell());

        SetDeviceEffects(false);
        Tick(2);
        Assert.Null(Bell());
        AssertIdle();

        SetDeviceEffects(true);
        Tick(2);
        Assert.NotNull(Bell());
    }

    [Fact]
    public async Task Bell_SurvivesARequestAndALogout_AndFlashesOnEveryDevice()
    {
        Effects.effect_dfbell = true;
        await StartAsync();
        var second = await PlugAsync(3, "second");
        Background(second, BaseLayerType.Static);
        var other = EffectLayer(second);
        Game.BellPopped = true;
        Tick(2);
        Assert.NotNull(Bell());
        Assert.NotNull(Bell(other));

        // A saved palette or an edited layer.
        PaletteSaved();
        Tick(2);
        Assert.NotNull(Bell());
        Assert.NotNull(Bell(other));

        // The duty is still waiting after a relog.
        LogOut();
        LogIn();
        Tick(2);
        Assert.NotNull(Bell());

        Game.BellPopped = false;
        Tick();
        Assert.Null(Bell());
        Assert.Null(Bell(other));
        AssertIdle();
        Assert.Equal(All(3, "BaseColor"), Shown(second));
    }

    private void Hp(int hp, int max = 100_000) => (Game.Me.HPCurrent, Game.Me.HPMax) = (hp, max);

    [Theory]
    [InlineData(98_500, true)]
    [InlineData(50_000, true)]
    [InlineData(0, true)]
    [InlineData(98_501, false)]
    [InlineData(99_999, false)]
    [InlineData(100_000, false)]
    public async Task DamageFlash_FlashesForAHitOfOneAndAHalfPercentOrMore(int hpAfter, bool flashes)
    {
        Effects.effect_damageflash = true;
        Hp(100_000);
        await StartAsync();
        Assert.Null(Flash());

        Hp(hpAfter);
        Tick();

        Assert.Equal(flashes, Flash() != null);
        if (flashes) Assert.Equal("DamageFlashAnimation", BrushColour(EffectZIndex.DamageFlash));
        else AssertIdle();
    }

    [Fact]
    public async Task DamageFlash_DoesNotFlashForAnythingButDamage()
    {
        Effects.effect_damageflash = true;
        Hp(50_000);
        await StartAsync();

        // Healed.
        Hp(100_000);
        Tick();
        Assert.Null(Flash());

        // Another job has another amount of HP.
        Game.Me.Job = Actor.Job.WHM;
        Hp(60_000, 60_000);
        Tick();
        Assert.Null(Flash());

        // A steady value, and a zone change.
        Tick(5);
        var player = Game.Player;
        Game.Player = null;
        Tick(3);
        Game.Player = player;
        Tick();
        Assert.Null(Flash());

        // Switched off while the player takes a hit.
        Effects.effect_damageflash = false;
        Tick();
        Hp(30_000, 60_000);
        Tick();
        Effects.effect_damageflash = true;
        Tick(2);
        Assert.Null(Flash());

        // The next hit flashes again.
        Hp(10_000, 60_000);
        Tick();
        Assert.NotNull(Flash());
    }

    [Fact]
    public async Task DamageFlash_StopsWithItsSettingAndWithTheEffectsOfTheDevice()
    {
        Effects.effect_damageflash = true;
        Hp(100_000);
        await StartAsync();
        Hp(50_000);
        Tick();
        Assert.NotNull(Flash());

        SetDeviceEffects(false);
        Tick(2);
        Assert.Null(Flash());
        AssertIdle();

        SetDeviceEffects(true);
        Tick(2);
        Hp(20_000);
        Tick();
        Assert.NotNull(Flash());
    }

    private bool CutscenePlays()
    {
        var group = GroupAt(_effects, EffectZIndex.Cutscene);
        return group is { Surface: not null, Brush: TextureBrush };
    }

    [Fact]
    public async Task Cutscene_PlaysDuringACutsceneOutsideAnInstance()
    {
        await StartAsync();
        Assert.False(CutscenePlays());

        Game.InCutscene = true;
        Tick();
        Assert.True(CutscenePlays());
        Assert.DoesNotContain("BaseColor", Shown(_board));
        Assert.DoesNotContain(Below, Shown(_board));

        // It keeps playing through the ticks, a request and a player that is gone for a moment.
        Tick(5);
        PaletteSaved();
        Tick(2);
        var player = Game.Player;
        Game.Player = null;
        Tick(2);
        Game.Player = player;
        Tick();
        Assert.True(CutscenePlays());
        Assert.DoesNotContain("BaseColor", Shown(_board));

        Game.InCutscene = false;
        Tick();
        Assert.False(CutscenePlays());
        AssertIdle();
    }

    [Fact]
    public async Task Cutscene_StaysOffInAnInstanceAndDuringTheVictoryFanfare()
    {
        // An instance without music is black while raid effects are on.
        Effects.effect_raideffects = false;
        await StartAsync();

        (Game.InCutscene, Game.InInstance) = (true, true);
        Tick(2);
        Assert.False(CutscenePlays());
        AssertIdle();

        // Back outside, the same cutscene flag plays.
        Game.InInstance = false;
        Tick();
        Assert.True(CutscenePlays());

        Game.Bgm = RaidEffectState.VictoryBgmId;
        Tick();
        Assert.False(CutscenePlays());
        AssertIdle();
        Game.Bgm = 0;
        Tick(2);
        Assert.True(CutscenePlays());
    }

    [Fact]
    public async Task Cutscene_StopsWithItsSettingAndWithTheEffectsOfTheDevice()
    {
        await StartAsync();
        Game.InCutscene = true;
        Tick();
        Assert.True(CutscenePlays());

        Effects.effect_cutscenes = false;
        Tick();
        Assert.False(CutscenePlays());
        AssertIdle();
        Effects.effect_cutscenes = true;
        Tick(2);
        Assert.True(CutscenePlays());

        SetDeviceEffects(false);
        Tick(2);
        Assert.False(CutscenePlays());
        AssertIdle();
        SetDeviceEffects(true);
        Tick(2);
        Assert.True(CutscenePlays());

        LogOut();
        Assert.Equal(All(Keys, Below), Shown(_board));
        LogIn();
        Tick(2);
        Assert.True(CutscenePlays());

        Game.InCutscene = false;
        Tick();
        AssertIdle();
    }

    [Fact]
    public async Task Vegas_ReplacesTheBackgroundInTheGoldSaucer()
    {
        Effects.effect_vegasmode = true;
        await StartAsync();
        Dynamic(_board, DynamicLayerType.Highlight, keys: _board.Keys.Take(2));
        Tick();
        Assert.Equal(Filled(2, Keys, "HighlightColor", "BaseColor"), Shown(_board));

        Game.Zone = "The Gold Saucer";
        Tick(2);
        var inside = Shown(_board);
        // Dynamic layers stay on top of the rainbow.
        Assert.Equal(["HighlightColor", "HighlightColor"], inside.Take(2));
        Assert.DoesNotContain("BaseColor", inside);
        Assert.DoesNotContain(Below, inside);

        Tick(10);
        PaletteSaved();
        Tick(2);
        Assert.DoesNotContain("BaseColor", Shown(_board));
        Assert.DoesNotContain(Below, Shown(_board));

        Game.Zone = "Middle La Noscea";
        Tick(2);
        Assert.Equal(Filled(2, Keys, "HighlightColor", "BaseColor"), Shown(_board));
    }

    // The game loop stops running the layers on the title screen, so nothing is left to take the rainbow away.
    [Fact]
    public async Task Vegas_EndsWhenThePlayerLogsOutInTheGoldSaucer()
    {
        Effects.effect_vegasmode = true;
        await StartAsync();
        Game.Zone = "The Gold Saucer";
        Tick(2);
        Assert.DoesNotContain(Below, Shown(_board));

        LogOut();

        Assert.Equal(All(Keys, Below), Shown(_board));
    }

    [Fact]
    public async Task Vegas_TheBackgroundEditedInTheGoldSaucer_IsBackAfterwards()
    {
        Effects.effect_vegasmode = true;
        await StartAsync();
        Game.Zone = "The Gold Saucer";
        Tick(2);

        Edit(_background, l => l.layerTypeindex = (int)BaseLayerType.JobClasses);
        Tick(2);
        Assert.DoesNotContain("JobWARBase", Shown(_board));
        Assert.DoesNotContain(Below, Shown(_board));

        Game.Zone = "Middle La Noscea";
        Tick(2);
        Assert.Equal(All(Keys, "JobWARBase"), Shown(_board));
    }

    [Fact]
    public async Task TheBellAndADamageFlash_PlayAtTheSameTime_OverACutscene()
    {
        Effects.effect_dfbell = Effects.effect_damageflash = true;
        Hp(100_000);
        await StartAsync();

        Game.InCutscene = true;
        Game.BellPopped = true;
        Tick();
        Hp(40_000);
        Tick();

        Assert.True(CutscenePlays());
        Assert.NotNull(Bell());
        Assert.NotNull(Flash());

        (Game.InCutscene, Game.BellPopped) = (false, false);
        Tick();
        Assert.False(CutscenePlays());
        Assert.Null(Bell());
    }

    [Fact]
    public async Task Vegas_StopsWithItsSettingAndWithTheEffectsOfTheDevice()
    {
        Effects.effect_vegasmode = false;
        await StartAsync();
        Game.Zone = "The Gold Saucer";
        Tick(2);
        AssertIdle();

        Effects.effect_vegasmode = true;
        Tick(2);
        Assert.DoesNotContain("BaseColor", Shown(_board));

        SetDeviceEffects(false);
        Tick(2);
        AssertIdle();

        SetDeviceEffects(true);
        Tick(2);
        Assert.DoesNotContain("BaseColor", Shown(_board));

        Effects.effect_vegasmode = false;
        Tick(2);
        AssertIdle();
    }

    [Fact]
    public async Task Vegas_OnEveryDevice_AndWithAnyBackground()
    {
        Effects.effect_vegasmode = true;
        await StartAsync();
        var second = await PlugAsync(3, "second");
        Background(second, BaseLayerType.JobClasses);
        EffectLayer(second);
        Tick(2);
        Assert.Equal(All(3, "JobWARBase"), Shown(second));

        Game.Zone = "The Gold Saucer";
        Tick(2);
        Assert.DoesNotContain("BaseColor", Shown(_board));
        Assert.DoesNotContain("JobWARBase", Shown(second));

        // The background follows the game again after the Gold Saucer.
        Game.Zone = "Middle La Noscea";
        Game.Me.Job = Actor.Job.WHM;
        Tick(2);
        AssertIdle();
        Assert.Equal(All(3, "JobWHMBase"), Shown(second));
    }

    [Theory]
    [InlineData(0.9, true)]
    [InlineData(1.0, true)]
    [InlineData(0.85, true)]
    [InlineData(0.5, false)]
    [InlineData(0.1, false)]
    public async Task CastingSuccess_PlaysWhenACastEndsNearItsEnd(double lastSeen, bool plays)
    {
        Effects.effect_castingsuccess = true;
        await StartAsync();

        foreach (double part in new[] { 0.05, lastSeen / 2, lastSeen })
        {
            Game.Cast(part);
            Tick();
            Assert.Null(CastRipple());
        }

        Game.Cast(0);
        Tick();

        Assert.Equal(plays, CastRipple() != null);
        if (plays) Assert.Equal(TestPalette.Hex(Palette.Entry("CastingSuccess")), ColourOf(CastRipple()!));
        else AssertIdle();
    }

    [Fact]
    public async Task CastingSuccess_PlaysOncePerCast_AndStopsWithItsSetting()
    {
        Effects.effect_castingsuccess = true;
        await StartAsync();
        Game.Cast(0.95);
        Tick();
        Game.Cast(0);
        Tick();
        var ripple = CastRipple();
        Assert.NotNull(ripple);

        // Standing still after the cast does not start it again.
        Tick(3);
        Assert.Same(ripple, CastRipple());

        Effects.effect_castingsuccess = false;
        Tick();
        Assert.Null(CastRipple());
        AssertIdle();

        // A cast that ends while the effect is off plays nothing once it is on again.
        Game.Cast(0.95);
        Tick();
        Game.Cast(0);
        Tick();
        Effects.effect_castingsuccess = true;
        Tick(2);
        Assert.Null(CastRipple());
    }

    private static StatusItem Debuff(short id, string name, bool harmful = true) =>
        new() { StatusID = id, StatusName = name, StatusNameEnglish = name, StatusCategory = (byte)(harmful ? 2 : 1), CasterID = 5, Duration = 30 };

    [Fact]
    public async Task StatusInflicted_PlaysForANewHarmfulStatusInItsColour()
    {
        Effects.effect_statusinflicted = true;
        // What the player already has when the layer starts plays nothing.
        Game.Me.StatusItems.Add(Debuff(1, "Bind"));
        await StartAsync();
        Assert.Null(StatusRipple());

        // A helpful status plays nothing either.
        Game.Me.StatusItems.Add(Debuff(2, "Regen", harmful: false));
        Tick();
        Assert.Null(StatusRipple());
        AssertIdle();

        Game.Me.StatusItems.Add(Debuff(3, "Vulnerability Up"));
        Tick();
        var ripple = StatusRipple();
        Assert.NotNull(ripple);
        Assert.Equal(TestPalette.Hex(Palette.Entry("VulnerabilityUp")), ColourOf(ripple));

        // It does not start again while the status stays, or for another one within five seconds.
        Tick(3);
        Game.Me.StatusItems.Add(Debuff(4, "Burns"));
        Tick();
        Assert.Same(ripple, StatusRipple());
    }

    [Fact]
    public async Task StatusInflicted_PlaysForAStatusWithoutAPaletteEntry_AndStopsWithItsSetting()
    {
        Effects.effect_statusinflicted = true;
        await StartAsync();

        Game.Me.StatusItems.Add(Debuff(9, "A status of a later patch"));
        Tick();
        Assert.NotNull(StatusRipple());

        Effects.effect_statusinflicted = false;
        Tick();
        Assert.Null(StatusRipple());
        AssertIdle();
    }

    [Fact]
    public async Task StatusInflicted_DoesNotPlayForWhatThePlayerHadBeforeAZoneChangeOrARelog()
    {
        Effects.effect_statusinflicted = true;
        Game.Me.StatusItems.Add(Debuff(1, "Weakness"));
        await StartAsync();
        var player = Game.Player;

        Game.Player = null;
        Tick(3);
        Game.Player = player;
        Tick(2);
        Assert.Null(StatusRipple());

        LogOut();
        LogIn();
        Tick(2);
        Assert.Null(StatusRipple());
        AssertIdle();
    }

    [Fact]
    public async Task EveryEffectIdle_LeavesTheLayersBelowAlone_OnAnySizeOfDevice()
    {
        Effects.effect_dfbell = Effects.effect_damageflash = Effects.effect_vegasmode = true;
        Effects.effect_cutscenes = Effects.effect_castingsuccess = Effects.effect_statusinflicted = true;

        foreach (int keys in new[] { 1, 3, 5, 12, 22 })
        {
            var board = await PlugAsync(keys, $"board {keys}");
            Background(board, BaseLayerType.Static);
            Dynamic(board, DynamicLayerType.Highlight, keys: board.Keys.Take(1));
            EffectLayer(board);

            Tick(5);

            Assert.Equal(Filled(1, keys, "HighlightColor", "BaseColor"), Shown(board));
        }
    }

    // Each switch used to leave a group behind that the game loop still looked after.
    [Fact]
    public async Task SwitchingAnEffectOffAndOn_LeavesNoGroupsBehind()
    {
        Effects.effect_dfbell = true;
        await StartAsync();
        int before = RGBController.GetLiveLayerGroups()[_effects.layerID].Length;

        for (int i = 0; i < 5; i++)
        {
            Effects.effect_dfbell = !Effects.effect_dfbell;
            Tick();
        }
        Effects.effect_dfbell = true;
        Tick();

        Assert.Equal(before, RGBController.GetLiveLayerGroups()[_effects.layerID].Length);
    }

    // Food, gear and level sync change the maximum, and the game lowers HP to fit.
    [Fact]
    public async Task DamageFlash_StaysOffWhenTheMaximumChanges()
    {
        Effects.effect_damageflash = true;
        Hp(100_000, 100_000);
        await StartAsync();

        Hp(60_000, 60_000);
        Tick();
        Assert.Null(Flash());

        Hp(50_000, 60_000);
        Tick();
        Assert.NotNull(Flash());
    }

    [Theory]
    [InlineData(1u)]
    [InlineData(0u)]
    public async Task AnimatedWeather_StopsUnderARaidAndGoesOnAfterIt(uint silence)
    {
        Effects.effect_reactiveweather = true;
        Effects.effect_raideffects = true;
        Game.Weather = "Rain";
        var board = await PlugAsync(Keys);
        var background = Background(board, BaseLayerType.ReactiveWeather);
        EffectLayer(board);
        Tick(2);
        Assert.NotEqual(All(Keys, "black"), Shown(board));
        var decorators = RGBController.GetLiveLayerGroups()[background.layerID].SelectMany(g => g.Decorators).ToList();
        Assert.NotEmpty(decorators);

        // An instance is black until its music starts.
        (Game.InInstance, Game.Bgm) = (true, silence);
        for (int i = 0; i < 5; i++)
        {
            Tick();
            Assert.Equal(All(Keys, "black"), Shown(board));
        }

        // A loading screen still has the old zone.
        (Game.InInstance, Game.IsLoading) = (false, true);
        Tick(2);
        Assert.Equal(All(Keys, "black"), Shown(board));

        Game.IsLoading = false;
        Tick(2);
        Assert.NotEqual(All(Keys, "black"), Shown(board));
        Assert.All(decorators, d => Assert.True(d.IsEnabled));
    }
}
