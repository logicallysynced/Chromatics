using System.Reflection;
using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Helpers;
using Chromatics.Layers;
using Chromatics.Models;
using Sharlayan.Core;
using Sharlayan.Core.Enums;

namespace Chromatics.Tests.Layers;

/// <summary>HP, MP and experience of the player's own job.</summary>
[Collection("Effects")]
public sealed class PlayerLayerTests : LayerBench
{
    private const int Keys = 12;
    private const string Below = TestPalette.Below;

    private static readonly Actor.Job[] _crafters =
    [
        Actor.Job.CPT, Actor.Job.BSM, Actor.Job.ARM, Actor.Job.GSM, Actor.Job.LTW, Actor.Job.WVR, Actor.Job.ALC, Actor.Job.CUL,
    ];

    private static readonly Actor.Job[] _gatherers = [Actor.Job.MIN, Actor.Job.BTN, Actor.Job.FSH];

    public static TheoryData<Actor.Job> Jobs() => [.. Enum.GetValues<Actor.Job>().Where(j => j != Actor.Job.Unknown)];

    [Theory]
    [InlineData(19_999, "HpCritical")]
    [InlineData(20_000, "HpFull")]
    [InlineData(20_001, "HpFull")]
    public async Task Hp_IsCriticalBelowTwentyPercent(int hp, string colour)
    {
        var board = await PlugAsync(10);
        Dynamic(board, DynamicLayerType.HPTracker);

        BarLayers.Set(Game, Bar.Hp, hp, 100_000);
        Tick(2);

        Assert.Equal(Filled(hp >= 20_000 ? 2 : 1, 10, colour, "HpEmpty"), Shown(board));
    }

    [Fact]
    public async Task Hp_FollowsTheThresholdInSettings()
    {
        var board = await PlugAsync(10);
        Dynamic(board, DynamicLayerType.HPTracker);
        var settings = AppSettings.GetSettings();
        double before = settings.criticalHpPercentage;
        BarLayers.Set(Game, Bar.Hp, 40_000, 100_000);
        Tick(2);
        Assert.Equal(Filled(4, 10, "HpFull", "HpEmpty"), Shown(board));

        settings.criticalHpPercentage = 50;
        try
        {
            Tick();
            Assert.Equal(Filled(4, 10, "HpCritical", "HpEmpty"), Shown(board));
        }
        finally
        {
            settings.criticalHpPercentage = before;
        }

        Tick();
        Assert.Equal(Filled(4, 10, "HpFull", "HpEmpty"), Shown(board));
    }

    [Theory]
    [InlineData(LayerModes.Interpolate)]
    [InlineData(LayerModes.Fade)]
    public async Task Hp_DeadAndRaised(LayerModes mode)
    {
        var board = await PlugAsync(10);
        Dynamic(board, DynamicLayerType.HPTracker, mode);
        BarLayers.Set(Game, Bar.Hp, 100_000, 100_000);
        Tick(2);
        AssertAllNear(board, "HpFull");

        BarLayers.Set(Game, Bar.Hp, 0, 100_000);
        Tick();
        AssertAllNear(board, "HpEmpty");

        BarLayers.Set(Game, Bar.Hp, 100_000, 100_000);
        Tick();
        AssertAllNear(board, "HpFull");
    }

    // MP is full, CP is at half and GP at a quarter, so the keys tell which one is shown.
    [Theory]
    [MemberData(nameof(Jobs))]
    public async Task Mp_ShowsCpForCraftersAndGpForGatherers(Actor.Job job)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, DynamicLayerType.MPTracker);
        var me = Game.Me;
        (me.Job, me.MPCurrent, me.MPMax, me.CPCurrent, me.CPMax, me.GPCurrent, me.GPMax) = (job, 10_000, 10_000, 300, 600, 200, 800);

        Tick(2);

        var expected = _crafters.Contains(job) ? Filled(6, Keys, "CpFull", "CpEmpty")
            : _gatherers.Contains(job) ? Filled(3, Keys, "GpFull", "GpEmpty")
            : All(Keys, "MpFull");
        Assert.Equal(expected, Shown(board));
    }

    [Theory]
    [InlineData(LayerModes.Interpolate, false)]
    [InlineData(LayerModes.Interpolate, true)]
    [InlineData(LayerModes.Fade, false)]
    public async Task Mp_ChangesBothColoursWithTheJob(LayerModes mode, bool bleed)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, DynamicLayerType.MPTracker, mode, bleed);
        var twin = await PlugAsync(Keys, "twin");

        // Each resource is half full, so the number of lit keys stays the same.
        foreach (var bar in new[] { Bar.Mp, Bar.Cp, Bar.Gp, Bar.Mp })
        {
            BarLayers.Set(Game, bar, BarLayers.FullOf(bar) / 2, BarLayers.FullOf(bar));
            Tick(2);

            if (mode == LayerModes.Interpolate)
            {
                Assert.Equal(Filled(6, Keys, BarLayers.FullOf(bar, 1, 1), bleed ? Below : BarLayers.EmptyOf(bar)), Shown(board));
                continue;
            }

            // The blend of Fade is what a new layer shows for the same job.
            var fresh = Dynamic(twin, DynamicLayerType.MPTracker, mode, bleed);
            Tick(3);
            var expected = Shown(twin);
            Delete(fresh);
            Tick();
            Assert.Equal(expected, Shown(board));
        }
    }

    private static string ExperienceOf(Actor.Job job) => job switch
    {
        Actor.Job.PLD => "GLD",
        Actor.Job.MNK => "PGL",
        Actor.Job.WAR => "MRD",
        Actor.Job.DRG => "LNC",
        Actor.Job.BRD => "ARC",
        Actor.Job.WHM => "CNJ",
        Actor.Job.BLM => "THM",
        Actor.Job.SMN or Actor.Job.SCH => "ACN",
        Actor.Job.NIN => "ROG",
        _ => job.ToString(),
    };

    // A job shares its experience with the class it grew out of.
    [Theory]
    [MemberData(nameof(Jobs))]
    public async Task Experience_IsThatOfTheCurrentJob(Actor.Job job)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, DynamicLayerType.ExperienceTracker);
        (Game.Me.Job, Game.Me.Level) = (job, 50);
        var field = typeof(PlayerInfo).GetProperty(ExperienceOf(job) + "_CurrentEXP");
        Assert.True(field != null, $"The game has no experience for {job}.");
        field.SetValue(Game.Info, 25_000);

        Tick(2);

        Assert.Equal(Filled(6, Keys, "ExpFull", "ExpEmpty"), Shown(board));
    }

    [Theory]
    [InlineData(LayerModes.Interpolate)]
    [InlineData(LayerModes.Fade)]
    public async Task Experience_StartsAgainAfterALevelUp(LayerModes mode)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, DynamicLayerType.ExperienceTracker, mode);
        (Game.Me.Job, Game.Me.Level, Game.Info.MRD_CurrentEXP) = (Actor.Job.WAR, 50, 50_000);
        Tick(2);
        AssertAllNear(board, "ExpFull");

        (Game.Me.Level, Game.Info.MRD_CurrentEXP) = (51, 0);
        Tick();
        AssertAllNear(board, "ExpEmpty");

        // Level 51 takes 51,000 in the table of the fake game.
        Game.Info.MRD_CurrentEXP = 25_500;
        Tick();
        if (mode == LayerModes.Interpolate) Assert.Equal(Filled(6, Keys, "ExpFull", "ExpEmpty"), Shown(board));
    }

    // Empty or full at the cap is the maintainer's call. Dark is not.
    [Theory]
    [InlineData(LayerModes.Interpolate)]
    [InlineData(LayerModes.Fade)]
    public async Task Experience_AtTheLevelCap_IsStillPainted(LayerModes mode)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, DynamicLayerType.ExperienceTracker, mode);
        (Game.Me.Job, Game.Me.Level, Game.Info.MRD_CurrentEXP) = (Actor.Job.WAR, 100, 0);

        Tick(2);

        var shown = Shown(board);
        Assert.DoesNotContain(Below, shown);
        Assert.Single(shown.Distinct());
    }

    [Fact]
    public async Task Experience_FollowsAJobChange()
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, DynamicLayerType.ExperienceTracker);
        (Game.Me.Job, Game.Me.Level, Game.Info.MRD_CurrentEXP, Game.Info.CNJ_CurrentEXP) = (Actor.Job.WAR, 50, 50_000, 12_500);
        Tick(2);
        Assert.Equal(All(Keys, "ExpFull"), Shown(board));

        Game.Me.Job = Actor.Job.WHM;
        Tick();
        Assert.Equal(Filled(3, Keys, "ExpFull", "ExpEmpty"), Shown(board));
    }

    public static TheoryData<Bar> Unclamped() => [Bar.Hp, Bar.Mp, Bar.Cp, Bar.Gp, Bar.TargetHp, Bar.FocusTargetHp, Bar.TargetCastbar, Bar.FocusTargetCastbar];

    // With the colours Chromatics ships. A value can pass its maximum for a tick,
    // as when a cast ends or the maximum drops, and that must not stop the game loop.
    [Theory]
    [MemberData(nameof(Unclamped))]
    public async Task Fade_JustAboveTheMaximum_ShowsTheFullColour(Bar bar)
    {
        var defaults = new PaletteColorModel();
        int full = BarLayers.FullOf(bar);
        foreach (string name in new[] { BarLayers.FullOf(bar, full, full), BarLayers.EmptyOf(bar) })
        {
            var color = ((ColorMapping)typeof(PaletteColorModel).GetField(name)!.GetValue(defaults)!).Color;
            Palette.Recolor(name, color.R, color.G, color.B);
        }
        var board = await PlugAsync(3);
        Dynamic(board, BarLayers.TypeOf(bar), LayerModes.Fade);

        foreach (int over in new[] { full / 200, full / 20, full / 2 })
        {
            BarLayers.Set(Game, bar, full + over, full);
            var failure = Record.Exception(() => Tick(2));
            Assert.True(failure == null, $"{full + over}/{full}: {failure?.GetType().Name}: {failure?.Message}");
            var expected = ColorHelper.ColorToRGBColor(Palette.Entry(BarLayers.FullOf(bar, full, full)).Color);
            Assert.All(Colors(board), c => Assert.True(Near(c, expected), $"{full + over}/{full}: shows {c}, expected {expected}"));
        }
    }

    // The level table comes from the game's files, which can be missing.
    [Theory]
    [InlineData(LayerModes.Interpolate)]
    [InlineData(LayerModes.Fade)]
    public async Task Experience_WithoutTheLevelTable_PaintsNothingAndComesBack(LayerModes mode)
    {
        var board = await PlugAsync(Keys);
        Game.HasExpTable = false;
        var layer = Dynamic(board, DynamicLayerType.ExperienceTracker, mode);
        Tick(2);
        Edit(layer, _ => { });
        Tick(2);
        Assert.DoesNotContain("ExpFull", Shown(board));

        Game.HasExpTable = true;
        Tick(2);
        Assert.DoesNotContain(TestPalette.Below, Shown(board));
    }
}
