using Chromatics.Enums;
using Chromatics.Layers;
using RGB.NET.Core;
using Sharlayan.Core;

namespace Chromatics.Tests.Layers;

/// <summary>The layers that follow the target or the focus target, as targets come, change and go.</summary>
[Collection("Effects")]
public sealed class TargetLayerTests : LayerBench
{
    private const int Keys = 12;
    private const string Below = TestPalette.Below;

    private static readonly Bar[] _bars = [Bar.TargetHp, Bar.FocusTargetHp, Bar.TargetCastbar, Bar.FocusTargetCastbar, Bar.Enmity];
    private static readonly Bar[] _hpBars = [Bar.TargetHp, Bar.FocusTargetHp];
    private static readonly LayerModes[] _modes = [LayerModes.Interpolate, LayerModes.Fade];

    public static TheoryData<Bar, LayerModes, bool> BarsWithBleed() => new MatrixTheoryData<Bar, LayerModes, bool>(_bars, _modes, [false, true]);

    public static TheoryData<Bar, LayerModes> Bars() => new MatrixTheoryData<Bar, LayerModes>(_bars, _modes);

    public static TheoryData<Bar, LayerModes> HpBars() => new MatrixTheoryData<Bar, LayerModes>(_hpBars, _modes);

    public static TheoryData<Bar, LayerModes, bool> Castbars() =>
        new MatrixTheoryData<Bar, LayerModes, bool>([Bar.Castbar, Bar.TargetCastbar, Bar.FocusTargetCastbar], _modes, [false, true]);

    public static TheoryData<Bar, LayerModes> TargetCastbars() =>
        new MatrixTheoryData<Bar, LayerModes>([Bar.TargetCastbar, Bar.FocusTargetCastbar], _modes);

    private static bool IsFocus(Bar bar) => bar is Bar.FocusTargetHp or Bar.FocusTargetCastbar;

    private void Part(Bar bar, double part) => BarLayers.Set(Game, bar, (int)Math.Round(part * BarLayers.FullOf(bar)), BarLayers.FullOf(bar));

    private void NoTarget(Bar bar)
    {
        if (IsFocus(bar)) Game.Targets!.FocusTarget = null;
        else Game.Targets!.CurrentTarget = null;
        if (bar == Bar.Enmity) Game.Targets.EnmityItems.Clear();
    }

    private ActorItem TargetOf(Bar bar) => IsFocus(bar) ? Game.Targets!.FocusTarget : Game.Targets!.CurrentTarget;

    private void AssertEmpty(Board board, Bar bar, LayerModes mode, bool bleed = false)
    {
        // What Fade shows for an empty bar that may bleed is the maintainer's call.
        if (bleed && mode == LayerModes.Fade) return;
        if (bleed) Assert.Equal(All(board.Keys.Length, Below), Shown(board));
        else AssertAllNear(board, BarLayers.EmptyOf(bar));
    }

    // The keys of a bar at this part of its maximum. Fade only has to be one colour that is not the empty one.
    private void AssertPart(Board board, Bar bar, LayerModes mode, double part, bool bleed = false)
    {
        int full = BarLayers.FullOf(bar), keys = board.Keys.Length;
        string lit = BarLayers.FullOf(bar, (int)Math.Round(part * full), full);
        if (mode == LayerModes.Interpolate)
        {
            Assert.Equal(Filled((int)Math.Round(part * keys), keys, lit, bleed ? Below : BarLayers.EmptyOf(bar)), Shown(board));
            return;
        }

        var colors = Colors(board);
        Assert.Single(colors.Distinct());
        Assert.NotEqual(Below, Palette.NameOf(colors[0]));
        Assert.False(Near(colors[0], TestPalette.Rgb(Palette.Entry(BarLayers.EmptyOf(bar)))), "The bar shows its empty colour.");
        if (part >= 1) AssertAllNear(board, lit);
    }

    [Theory]
    [MemberData(nameof(BarsWithBleed))]
    public async Task NoTarget_ThenATarget_ThenNoneAgain(Bar bar, LayerModes mode, bool bleed)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, BarLayers.TypeOf(bar), mode, bleed);

        Tick(2);
        AssertEmpty(board, bar, mode, bleed);

        Part(bar, 0.5);
        Tick(2);
        AssertPart(board, bar, mode, 0.5, bleed);
        var half = Shown(board);

        NoTarget(bar);
        Tick(2);
        AssertEmpty(board, bar, mode, bleed);

        Part(bar, 0.5);
        Tick(2);
        Assert.Equal(half, Shown(board));
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task SwitchedStraightToAnotherTarget(Bar bar, LayerModes mode)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, BarLayers.TypeOf(bar), mode);
        Part(bar, 0.5);
        Tick(2);
        var half = Shown(board);

        Part(bar, 1);
        TargetOf(bar).ID = 77;
        Tick(2);
        AssertPart(board, bar, mode, 1);

        // Another target with the same value.
        TargetOf(bar).ID = 78;
        Tick(2);
        AssertPart(board, bar, mode, 1);

        Part(bar, 0.5);
        Tick(2);
        Assert.Equal(half, Shown(board));
    }

    [Theory]
    [MemberData(nameof(HpBars))]
    public async Task TheColourFollowsTheStateOfTheTarget(Bar bar, LayerModes mode)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, BarLayers.TypeOf(bar), mode);
        string name = bar == Bar.TargetHp ? "TargetHp" : "FocusTargetHp";
        double part = mode == LayerModes.Interpolate ? 0.5 : 1;

        foreach (var (inCombat, hostile, state) in new[]
        {
            (true, true, "Claimed"), (true, false, "Friendly"), (false, true, "Idle"), (false, false, "Idle"), (true, true, "Claimed"),
        })
        {
            Part(bar, part);
            TargetOf(bar).CombatFlags = (byte)((inCombat ? 2 : 0) | (hostile ? 1 : 0));
            Tick(2);

            if (mode == LayerModes.Interpolate) Assert.Equal(Filled(6, Keys, name + state, name + "Empty"), Shown(board));
            else AssertAllNear(board, name + state);
        }
    }

    [Theory]
    [MemberData(nameof(HpBars))]
    public async Task ATargetWithThreeHundredMillionHp(Bar bar, LayerModes mode)
    {
        var board = await PlugAsync(22);
        Dynamic(board, BarLayers.TypeOf(bar), mode);

        BarLayers.Set(Game, bar, 300_000_000, 300_000_000);
        Tick(2);
        AssertAllNear(board, BarLayers.FullOf(bar, 1, 1));

        BarLayers.Set(Game, bar, 150_000_000, 300_000_000);
        Tick(2);
        if (mode == LayerModes.Interpolate)
            Assert.Equal(Filled(11, 22, BarLayers.FullOf(bar, 1, 1), BarLayers.EmptyOf(bar)), Shown(board));
        else
            Assert.Single(Colors(board).Distinct());

        BarLayers.Set(Game, bar, 1_000_000, 300_000_000);
        Tick(2);
        // A target that is alive keeps its last key.
        if (mode == LayerModes.Interpolate)
            Assert.Equal(Filled(1, 22, BarLayers.FullOf(bar, 1, 1), BarLayers.EmptyOf(bar)), Shown(board));
    }

    // A layer that is added, or a game that connects, while a hurt target is selected.
    [Theory]
    [InlineData(Bar.TargetHp, 1, 0.5)]
    [InlineData(Bar.TargetHp, 5, 0.1)]
    [InlineData(Bar.FocusTargetHp, 1, 0.5)]
    [InlineData(Bar.FocusTargetHp, 5, 0.1)]
    public async Task ATargetThatIsThereFromTheFirstTick_KeepsOneKeyLit(Bar bar, int keys, double part)
    {
        var board = await PlugAsync(keys);
        Part(bar, part);
        Dynamic(board, BarLayers.TypeOf(bar));

        Tick(5);

        Assert.Equal(Filled(1, keys, BarLayers.FullOf(bar, 1, 1), BarLayers.EmptyOf(bar)), Shown(board));
    }

    [Theory]
    [MemberData(nameof(BarsWithBleed))]
    public async Task EditedWithoutATarget_StaysEmpty(Bar bar, LayerModes mode, bool bleed)
    {
        var board = await PlugAsync(Keys);
        var layer = Dynamic(board, BarLayers.TypeOf(bar), mode, bleed);
        Tick(2);

        Edit(layer, _ => { });
        Tick(2);

        AssertEmpty(board, bar, mode, bleed);
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task DisabledAndEnabledWithoutATarget_IsEmptyAgain(Bar bar, LayerModes mode)
    {
        var board = await PlugAsync(Keys);
        var layer = Dynamic(board, BarLayers.TypeOf(bar), mode);
        Tick(2);

        Edit(layer, l => l.Enabled = false);
        Tick(2);
        Assert.Equal(All(Keys, Below), Shown(board));

        Edit(layer, l => l.Enabled = true);
        Tick(2);
        AssertEmpty(board, bar, mode);
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task ModeChangedWithoutATarget_StaysEmpty(Bar bar, LayerModes mode)
    {
        var board = await PlugAsync(Keys);
        var layer = Dynamic(board, BarLayers.TypeOf(bar), mode);
        var other = mode == LayerModes.Interpolate ? LayerModes.Fade : LayerModes.Interpolate;
        Tick(2);

        Edit(layer, l => l.layerModes = other);
        Tick(2);
        AssertEmpty(board, bar, other);

        Part(bar, 0.5);
        Tick(2);
        AssertPart(board, bar, other, 0.5);
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task WithoutTargetData_TheBarStays(Bar bar, LayerModes mode)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, BarLayers.TypeOf(bar), mode);
        Part(bar, 0.5);
        Tick(2);
        var half = Shown(board);
        var targets = Game.Targets;

        Game.Targets = null;
        Tick(4);
        // Enmity and the target castbar count a game without target data as no target.
        if (bar is not (Bar.Enmity or Bar.TargetCastbar)) Assert.Equal(half, Shown(board));

        Game.Targets = targets;
        Tick(2);
        Assert.Equal(half, Shown(board));
    }

    [Theory]
    [MemberData(nameof(Castbars))]
    public async Task ACast_GrowsAndEmptiesWhenItEnds(Bar bar, LayerModes mode, bool bleed)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, BarLayers.TypeOf(bar), mode, bleed);
        Part(bar, 0);
        Tick(2);
        AssertEmpty(board, bar, mode, bleed);

        foreach (double part in new[] { 0.25, 0.5, 0.75, 1 })
        {
            Part(bar, part);
            Tick();
            AssertPart(board, bar, mode, part, bleed);
        }

        Part(bar, 0);
        Tick();
        AssertEmpty(board, bar, mode, bleed);
    }

    [Theory]
    [MemberData(nameof(Castbars))]
    public async Task AnInterruptedCast_EmptiesTheBar(Bar bar, LayerModes mode, bool bleed)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, BarLayers.TypeOf(bar), mode, bleed);
        Part(bar, 0.5);
        Tick(2);
        AssertPart(board, bar, mode, 0.5, bleed);

        Part(bar, 0);
        Tick();
        AssertEmpty(board, bar, mode, bleed);

        // The next cast starts from the beginning.
        Part(bar, 0.25);
        Tick();
        AssertPart(board, bar, mode, 0.25, bleed);
    }

    [Theory]
    [MemberData(nameof(TargetCastbars))]
    public async Task ATargetLostOrSwitchedInTheMiddleOfACast(Bar bar, LayerModes mode)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, BarLayers.TypeOf(bar), mode);
        Part(bar, 0.5);
        Tick(2);
        AssertPart(board, bar, mode, 0.5);

        NoTarget(bar);
        Tick();
        AssertEmpty(board, bar, mode);

        // Back on the caster, then straight to a target that casts nothing.
        Part(bar, 0.75);
        Tick();
        AssertPart(board, bar, mode, 0.75);

        Part(bar, 0);
        TargetOf(bar).ID = 77;
        Tick();
        AssertEmpty(board, bar, mode);

        // And to one that is as far into its own cast as the first was.
        Part(bar, 0.75);
        TargetOf(bar).ID = 78;
        Tick();
        AssertPart(board, bar, mode, 0.75);
    }

    public static TheoryData<int, string, LayerModes> Tiers()
    {
        var data = new TheoryData<int, string, LayerModes>();
        foreach (var mode in _modes)
        {
            data.Add(1, "EmnityGreen", mode);
            data.Add(49, "EmnityGreen", mode);
            data.Add(50, "EmnityYellow", mode);
            data.Add(79, "EmnityYellow", mode);
            data.Add(80, "EmnityOrange", mode);
            data.Add(99, "EmnityOrange", mode);
            data.Add(100, "EmnityRed", mode);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Tiers))]
    public async Task Enmity_HasTheColourOfItsTier(int enmity, string colour, LayerModes mode)
    {
        var board = await PlugAsync(10);
        Dynamic(board, DynamicLayerType.EnmityTracker, mode);

        BarLayers.Set(Game, Bar.Enmity, enmity, 100);
        Tick(3);

        Assert.Equal(Filled(mode == LayerModes.Interpolate ? enmity / 10 : 10, 10, colour, "NoEmnity"), Shown(board));
    }

    // 79 and 80 light the same nine keys of twelve.
    [Theory]
    [InlineData(LayerModes.Interpolate)]
    [InlineData(LayerModes.Fade)]
    public async Task Enmity_ChangesColourWhenOnlyTheTierChanges(LayerModes mode)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, DynamicLayerType.EnmityTracker, mode);
        int lit = mode == LayerModes.Interpolate ? 9 : Keys;

        foreach (var (enmity, colour) in new[] { (79, "EmnityYellow"), (80, "EmnityOrange"), (79, "EmnityYellow") })
        {
            BarLayers.Set(Game, Bar.Enmity, enmity, 100);
            Tick(3);
            Assert.Equal(Filled(lit, Keys, colour, "NoEmnity"), Shown(board));
        }
    }

    // The game fills the target's own list a second or two after a target switch.
    [Theory]
    [InlineData(LayerModes.Interpolate)]
    [InlineData(LayerModes.Fade)]
    public async Task Enmity_IsReadFromThePlayersListUntilTheTargetHasOne(LayerModes mode)
    {
        var board = await PlugAsync(10);
        Dynamic(board, DynamicLayerType.EnmityTracker, mode);
        Game.Targets!.CurrentTarget = FakeGame.Mob(BarLayers.TargetId, 50, 100);
        Game.Info.EnmityItems.Add(new EnmityItem { ID = BarLayers.TargetId, Enmity = 100 });

        Tick(3);

        Assert.Equal(All(10, "EmnityRed"), Shown(board));
    }

    [Theory]
    [InlineData(LayerModes.Interpolate)]
    [InlineData(LayerModes.Fade)]
    public async Task Enmity_IsEmptyOnATargetThatDoesNotHateThePlayer(LayerModes mode)
    {
        var board = await PlugAsync(10);
        Dynamic(board, DynamicLayerType.EnmityTracker, mode);
        BarLayers.Set(Game, Bar.Enmity, 100, 100);
        Tick(3);

        Game.Targets!.CurrentTarget = FakeGame.Mob(99, 50, 100, inCombat: false, hostile: false);
        Game.Targets.EnmityItems.Clear();
        Tick(3);

        Assert.Equal(All(10, "NoEmnity"), Shown(board));
    }
}
