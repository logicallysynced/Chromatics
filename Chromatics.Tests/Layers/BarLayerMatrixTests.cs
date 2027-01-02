using Chromatics.Enums;
using RGB.NET.Core;

namespace Chromatics.Tests.Layers;

/// <summary>Every bar layer at every value, on short and long rows of keys.</summary>
[Collection("Effects")]
public sealed class BarLayerMatrixTests : LayerBench
{
    private static readonly int[] _keyCounts = [1, 3, 5, 12, 22];

    public static TheoryData<Bar, bool, int> Interpolated() => new MatrixTheoryData<Bar, bool, int>(BarLayers.All, [false, true], _keyCounts);

    public static TheoryData<Bar, int> Faded() => new MatrixTheoryData<Bar, int>(BarLayers.All, _keyCounts);

    public static TheoryData<Bar, LayerModes, bool> Modes() =>
        new MatrixTheoryData<Bar, LayerModes, bool>(BarLayers.All, [LayerModes.Interpolate, LayerModes.Fade], [false, true]);

    // Zero, one, around the value where each key lights up, half, full and more than full.
    private static IEnumerable<int> Values(int full, int keys)
    {
        var values = new SortedSet<int> { 0, 1, full / 2, full - 1, full, full + (full / 5) };
        for (int key = 1; key <= keys; key++)
        {
            int edge = (int)((long)key * full / keys);
            values.UnionWith([edge - 1, edge, edge + 1]);
        }
        return values.Where(v => v >= 0);
    }

    // The keys a bar lights first, and what is wrong with the rest, if anything.
    private static (int Lit, string? Wrong) Read(string[] shown, string full, string empty)
    {
        int lit = shown.TakeWhile(k => k == full).Count();
        var rest = shown.Skip(lit).Where(k => k != empty).Distinct().ToList();
        return (lit, rest.Count == 0 ? null : $"keys after the lit ones show {string.Join(", ", rest)} instead of {empty}");
    }

    [Theory]
    [MemberData(nameof(Interpolated))]
    public async Task Interpolate_LightsAsManyKeysAsTheValue(Bar bar, bool bleed, int keys)
    {
        var board = await PlugAsync(keys);
        Dynamic(board, BarLayers.TypeOf(bar), LayerModes.Interpolate, bleed);
        int full = BarLayers.FullOf(bar);
        string empty = bleed ? TestPalette.Below : BarLayers.EmptyOf(bar);
        var wrong = new List<string>();

        foreach (int value in Values(full, keys))
        {
            BarLayers.Set(Game, bar, value, full);
            Tick(2);
            var shown = Shown(board);
            var (lit, rest) = Read(shown, BarLayers.FullOf(bar, value, full), empty);

            double exact = Math.Min(1, (double)value / full) * keys;
            int fewest = (int)Math.Floor(exact), most = (int)Math.Ceiling(exact);
            if (rest != null) wrong.Add($"{value}/{full}: {rest}. Keys: {string.Join(" ", shown)}");
            else if (lit < fewest || lit > most) wrong.Add($"{value}/{full}: {lit} keys lit, expected {fewest} to {most} of {keys}");
        }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Theory]
    [MemberData(nameof(Faded))]
    public async Task Fade_GoesFromTheEmptyColourToTheFullOne(Bar bar, int keys)
    {
        var board = await PlugAsync(keys);
        Dynamic(board, BarLayers.TypeOf(bar), LayerModes.Fade);
        int full = BarLayers.FullOf(bar);
        var wrong = new List<string>();

        foreach (int value in new[] { 0, full / 2, full })
        {
            BarLayers.Set(Game, bar, value, full);
            Tick(2);
            var colors = Colors(board);
            string at = $"{value}/{full}";

            if (colors.Distinct().Count() > 1) wrong.Add($"{at}: the keys differ, {string.Join(" ", colors.Select(Palette.NameOf))}");
            if (Palette.NameOf(colors[0]) == TestPalette.Below) wrong.Add($"{at}: nothing is painted");

            // Enmity shows the colour of its tier instead of a blend.
            string? expected = value == 0 ? BarLayers.EmptyOf(bar)
                : value >= full || bar == Bar.Enmity ? BarLayers.FullOf(bar, Math.Min(value, full), full)
                : null;
            if (expected != null && !Near(colors[0], TestPalette.Rgb(Palette.Entry(expected))))
                wrong.Add($"{at}: shows {Palette.NameOf(colors[0])}, expected {expected}");
        }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Theory]
    [MemberData(nameof(Faded))]
    public async Task Fade_AboveTheMaximum_IsTheFullColour(Bar bar, int keys)
    {
        var board = await PlugAsync(keys);
        Dynamic(board, BarLayers.TypeOf(bar), LayerModes.Fade);
        int full = BarLayers.FullOf(bar);

        BarLayers.Set(Game, bar, full + (full / 5), full);
        Tick(2);

        AssertAllNear(board, BarLayers.FullOf(bar, full, full));
    }

    [Theory]
    [MemberData(nameof(Faded))]
    public async Task FadeWithBleed_IsTheFullColourWhenFull(Bar bar, int keys)
    {
        var board = await PlugAsync(keys);
        Dynamic(board, BarLayers.TypeOf(bar), LayerModes.Fade, bleed: true);
        int full = BarLayers.FullOf(bar);

        BarLayers.Set(Game, bar, full, full);
        Tick(2);

        Assert.All(Colors(board), c => Assert.True(Near(c, TestPalette.Rgb(Palette.Entry(BarLayers.FullOf(bar, full, full)))), Palette.NameOf(c)));
    }

    // A layer can keep mode None from the type it had before.
    [Theory]
    [MemberData(nameof(Faded))]
    public async Task ModeNone_PaintsNothing(Bar bar, int keys)
    {
        var board = await PlugAsync(keys);
        Dynamic(board, BarLayers.TypeOf(bar), LayerModes.None);
        int full = BarLayers.FullOf(bar);

        BarLayers.Set(Game, bar, full, full);
        Tick(2);

        Assert.Equal(All(keys, TestPalette.Below), Shown(board));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ASteadyValue_KeepsItsColours(Bar bar, LayerModes mode, bool bleed)
    {
        var board = await PlugAsync(5);
        Dynamic(board, BarLayers.TypeOf(bar), mode, bleed);
        int full = BarLayers.FullOf(bar);

        // Enmity is steady at its top tier, where the colour is not the first one.
        BarLayers.Set(Game, bar, bar == Bar.Enmity ? full : full * 3 / 5, full);
        Tick(3);
        var first = Shown(board);
        if (!bleed) Assert.DoesNotContain(TestPalette.Below, first);

        for (int tick = 0; tick < 60; tick++)
        {
            BarLayers.Set(Game, bar, bar == Bar.Enmity ? full : full * 3 / 5, full);
            Tick();
            Assert.Equal(first, Shown(board));
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task RisingAndFalling_ShowsTheSameForTheSameValue(Bar bar, LayerModes mode, bool bleed)
    {
        var board = await PlugAsync(12);
        Dynamic(board, BarLayers.TypeOf(bar), mode, bleed);
        int full = BarLayers.FullOf(bar);
        var steps = Enumerable.Range(0, 41).Select(i => (int)((long)full * i / 40)).ToList();
        var rising = new Dictionary<int, string[]>();
        var wrong = new List<string>();
        int before = 0;

        foreach (int value in steps)
        {
            BarLayers.Set(Game, bar, value, full);
            // A target bar is empty for the first tick of a new layer.
            Tick(2);
            rising[value] = Shown(board);
            int lit = rising[value].Count(k => k == BarLayers.FullOf(bar, value, full));
            // HP counts its lit keys in two colours, so only the others can be compared.
            if (mode == LayerModes.Interpolate && bar != Bar.Hp && bar != Bar.Enmity && lit < before)
                wrong.Add($"rising to {value}: {lit} keys lit after {before}");
            before = lit;
        }

        foreach (int value in Enumerable.Reverse(steps))
        {
            BarLayers.Set(Game, bar, value, full);
            Tick();
            var falling = Shown(board);
            if (!falling.SequenceEqual(rising[value]))
                wrong.Add($"falling to {value}: {string.Join(" ", falling)}, was {string.Join(" ", rising[value])} on the way up");
        }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    public static TheoryData<Bar, LayerModes> Counted() =>
        new MatrixTheoryData<Bar, LayerModes>(BarLayers.Counted, [LayerModes.Interpolate, LayerModes.Fade]);

    [Theory]
    [MemberData(nameof(Counted))]
    public async Task AMaximumOfZero_LeavesTheBarEmpty(Bar bar, LayerModes mode)
    {
        var board = await PlugAsync(5);
        Dynamic(board, BarLayers.TypeOf(bar), mode);

        BarLayers.Set(Game, bar, 0, 0);
        Tick(2);

        Assert.Equal(All(5, BarLayers.EmptyOf(bar)), Shown(board));
    }

    // The game can report a value before its maximum. The bar must not throw or go dark.
    [Theory]
    [MemberData(nameof(Counted))]
    public async Task AValueWithoutAMaximum_IsStillPainted(Bar bar, LayerModes mode)
    {
        var board = await PlugAsync(5);
        Dynamic(board, BarLayers.TypeOf(bar), mode);

        BarLayers.Set(Game, bar, 50, 0);
        Tick(2);

        Assert.DoesNotContain(TestPalette.Below, Shown(board));
    }

    public static TheoryData<Bar, LayerModes> EveryBar() =>
        new MatrixTheoryData<Bar, LayerModes>(BarLayers.All, [LayerModes.Interpolate, LayerModes.Fade]);

    // Nobody casts and nothing is targeted, which is how most layers spend their time.
    [Theory]
    [MemberData(nameof(EveryBar))]
    public async Task ALayerCopiedInWhileTheGameRuns_ShowsItsEmptyBar(Bar bar, LayerModes mode)
    {
        var board = await PlugAsync(5);
        if (BarLayers.Counted.Contains(bar) && bar is not (Bar.TargetHp or Bar.FocusTargetHp)) BarLayers.Set(Game, bar, 0, BarLayers.FullOf(bar));
        if (bar == Bar.Experience) BarLayers.Set(Game, bar, 0, BarLayers.FullOf(bar));
        Copied(board, BarLayers.TypeOf(bar), mode);

        Tick(3);

        AssertAllNear(board, BarLayers.EmptyOf(bar));
    }

    // A short bar still has to show that something is left.
    [Theory]
    [InlineData(Bar.Hp)]
    [InlineData(Bar.Mp)]
    [InlineData(Bar.Cp)]
    [InlineData(Bar.Gp)]
    [InlineData(Bar.TargetHp)]
    [InlineData(Bar.FocusTargetHp)]
    public async Task ALowValueOnAShortBar_KeepsOneKeyLit(Bar bar)
    {
        var board = await PlugAsync(3);
        Dynamic(board, BarLayers.TypeOf(bar));
        int full = BarLayers.FullOf(bar);

        BarLayers.Set(Game, bar, full / 10, full);
        Tick(2);

        Assert.Equal(Filled(1, 3, BarLayers.FullOf(bar, full / 10, full), BarLayers.EmptyOf(bar)), Shown(board));
    }

    // A bar fills in the order the keys were picked, not the order of the device.
    [Theory]
    [MemberData(nameof(BarKinds))]
    public async Task TheBarFillsInTheOrderTheKeysWerePicked(Bar bar)
    {
        var board = await PlugAsync(6);
        var picked = board.Keys.Reverse().ToArray();
        Dynamic(board, BarLayers.TypeOf(bar), keys: picked);
        int full = BarLayers.FullOf(bar);

        BarLayers.Set(Game, bar, full / 2, full);
        Tick(2);

        Assert.Equal(Filled(3, 6, BarLayers.FullOf(bar, full / 2, full), BarLayers.EmptyOf(bar)), Shown(board, picked));
    }

    public static TheoryData<Bar> BarKinds() => [.. BarLayers.All];
}
