using Chromatics.Enums;
using Chromatics.Layers;
using RGB.NET.Core;

namespace Chromatics.Tests.Layers;

/// <summary>What happens to a half-full bar when its layer, its device or the session changes.</summary>
[Collection("Effects")]
public sealed class BarLayerLifeTests : LayerBench
{
    private const int Keys = 12;
    private const string Below = TestPalette.Below;

    private static readonly Bar[] _ofThePlayer = [Bar.Hp, Bar.Mp, Bar.Cp, Bar.Gp, Bar.Castbar, Bar.Experience];

    private Bar _bar;
    private Board _board = null!, _twin = null!;
    private Layer _layer = null!;

    public static TheoryData<Bar, LayerModes> Bars() =>
        new MatrixTheoryData<Bar, LayerModes>(BarLayers.All, [LayerModes.Interpolate, LayerModes.Fade]);

    public static TheoryData<Bar, bool> Interpolated() => new MatrixTheoryData<Bar, bool>(BarLayers.All, [false, true]);

    private async Task StartAsync(Bar bar, LayerModes mode, bool bleed = false, DynamicLayerType? type = null)
    {
        _bar = bar;
        await PlugAsync();
        _layer = Dynamic(_board, type ?? BarLayers.TypeOf(bar), mode, bleed);
        Half();
        Tick(3);
    }

    // The second device is where a new layer shows what a bar should look like.
    private async Task PlugAsync()
    {
        var boards = await PlugTogetherAsync(Keys, Keys + 1);
        (_board, _twin) = (boards[0], boards[1]);
    }

    private void Half() => BarLayers.Set(Game, _bar, BarLayers.FullOf(_bar) / 2, BarLayers.FullOf(_bar));

    private string[] HalfOf(int keys, bool bleed)
    {
        int full = BarLayers.FullOf(_bar);
        return Filled(keys / 2, keys, BarLayers.FullOf(_bar, full / 2, full), bleed ? Below : BarLayers.EmptyOf(_bar));
    }

    // Interpolate lights known keys. The blend of Fade is not written down anywhere,
    // so there the measure is a new layer with the same settings.
    private async Task AssertShowsHalfAsync(Layer? layer = null, Board? board = null)
    {
        layer ??= _layer;
        board ??= _board;
        Tick(2);
        var keys = layer.deviceLeds.Values.ToArray();
        if (layer.layerModes == LayerModes.Interpolate)
        {
            Assert.Equal(HalfOf(keys.Length, layer.allowBleed), Shown(board, keys));
            return;
        }

        var twinKeys = _twin.Keys.Take(keys.Length).ToArray();
        var twin = Dynamic(_twin, (DynamicLayerType)layer.layerTypeindex, layer.layerModes, layer.allowBleed, keys: twinKeys);
        Tick(3);
        var expected = Shown(_twin, twinKeys);
        Delete(twin);
        Tick();
        Assert.DoesNotContain(Below, expected);
        Assert.Equal(expected, Shown(board, keys));
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task DisabledAndEnabledAgain(Bar bar, LayerModes mode)
    {
        await StartAsync(bar, mode);

        Edit(_layer, l => l.Enabled = false);
        Tick(2);
        Assert.Equal(All(Keys, Below), Shown(_board));

        Edit(_layer, l => l.Enabled = true);
        await AssertShowsHalfAsync();
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task EnabledAgainAfterTheValueChanged(Bar bar, LayerModes mode)
    {
        await StartAsync(bar, mode);
        BarLayers.Set(Game, bar, BarLayers.FullOf(bar), BarLayers.FullOf(bar));
        Tick(2);

        Edit(_layer, l => l.Enabled = false);
        Tick(2);
        Half();
        Tick(2);
        Assert.Equal(All(Keys, Below), Shown(_board));

        Edit(_layer, l => l.Enabled = true);
        await AssertShowsHalfAsync();
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task ModeChanged(Bar bar, LayerModes mode)
    {
        await StartAsync(bar, mode);
        var other = mode == LayerModes.Interpolate ? LayerModes.Fade : LayerModes.Interpolate;

        Edit(_layer, l => l.layerModes = other);
        await AssertShowsHalfAsync();

        Edit(_layer, l => l.layerModes = mode);
        await AssertShowsHalfAsync();
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task BleedChanged(Bar bar, LayerModes mode)
    {
        await StartAsync(bar, mode);

        Edit(_layer, l => l.allowBleed = true);
        await AssertShowsHalfAsync();

        Edit(_layer, l => l.allowBleed = false);
        await AssertShowsHalfAsync();
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task PaletteChanged(Bar bar, LayerModes mode)
    {
        await StartAsync(bar, mode);
        int full = BarLayers.FullOf(bar);

        Palette.Recolor(BarLayers.FullOf(bar, full / 2, full), 250, 10, 250);
        Palette.Recolor(BarLayers.EmptyOf(bar), 10, 250, 10);
        PaletteSaved();

        await AssertShowsHalfAsync();
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task KeysChanged(Bar bar, LayerModes mode)
    {
        await StartAsync(bar, mode);
        var left = _board.Keys.Take(6).ToArray();

        Edit(_layer, l => l.deviceLeds = left.Select((k, i) => (k, i)).ToDictionary(k => k.i, k => k.k));
        await AssertShowsHalfAsync();
        Assert.Equal(All(6, Below), Shown(_board, _board.Keys.Skip(6)));

        // The other way round fills from the other end.
        Edit(_layer, l => l.deviceLeds = _board.Keys.Reverse().Select((k, i) => (k, i)).ToDictionary(k => k.i, k => k.k));
        await AssertShowsHalfAsync();
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task ARequestWithoutAChange(Bar bar, LayerModes mode)
    {
        await StartAsync(bar, mode);

        Edit(_layer, _ => { });
        await AssertShowsHalfAsync();
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task LoggedOutAndBackIn(Bar bar, LayerModes mode)
    {
        await StartAsync(bar, mode);

        LogOut();
        Assert.Equal(All(Keys, Below), Shown(_board));

        LogIn();
        await AssertShowsHalfAsync();
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task ThePlayerIsMissingForSomeTicks(Bar bar, LayerModes mode)
    {
        await StartAsync(bar, mode);
        var before = Shown(_board);
        var player = Game.Player;

        // A zone change: the game has no player for a while.
        Game.Player = null;
        Tick(5);
        if (_ofThePlayer.Contains(bar)) Assert.Equal(before, Shown(_board));

        Game.Player = player;
        await AssertShowsHalfAsync();
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task EditedWhileThePlayerIsMissing(Bar bar, LayerModes mode)
    {
        await StartAsync(bar, mode);
        var player = Game.Player;

        Game.Player = null;
        Tick(2);
        Edit(_layer, l => l.allowBleed = !l.allowBleed);
        Tick(2);
        Edit(_layer, l => l.allowBleed = !l.allowBleed);
        Tick(2);

        Game.Player = player;
        await AssertShowsHalfAsync();
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task TheGameCannotBeReadForSomeTicks(Bar bar, LayerModes mode)
    {
        await StartAsync(bar, mode);
        var before = Shown(_board);

        Game.CanRead = false;
        Tick(5);
        Assert.Equal(before, Shown(_board));

        Game.CanRead = true;
        await AssertShowsHalfAsync();
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task TheDeviceIsPluggedInAgain(Bar bar, LayerModes mode)
    {
        await StartAsync(bar, mode);

        await ReplugAsync(_board);

        await AssertShowsHalfAsync();
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task TheValueChangesWhileTheDeviceIsUnplugged(Bar bar, LayerModes mode)
    {
        await StartAsync(bar, mode);
        BarLayers.Set(Game, bar, BarLayers.FullOf(bar), BarLayers.FullOf(bar));
        Tick(2);

        Half();
        await ReplugAsync(_board);

        await AssertShowsHalfAsync();
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task TwoDevicesWithTheSameLayer(Bar bar, LayerModes mode)
    {
        await StartAsync(bar, mode);
        var second = await PlugAsync(4, "second");
        var other = Dynamic(second, BarLayers.TypeOf(bar), mode);

        await AssertShowsHalfAsync();
        await AssertShowsHalfAsync(other, second);

        // One device loses its layer and the other keeps it.
        Edit(other, l => l.Enabled = false);
        Tick(2);
        Assert.Equal(All(4, Below), Shown(second));
        await AssertShowsHalfAsync();
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task TwoLayersOfOneTypeOnOneDevice(Bar bar, LayerModes mode)
    {
        _bar = bar;
        await PlugAsync();
        var left = Dynamic(_board, BarLayers.TypeOf(bar), mode, keys: _board.Keys.Take(6));
        var right = Dynamic(_board, BarLayers.TypeOf(bar), mode, z: 6, keys: _board.Keys.Skip(6));
        Half();
        Tick(3);

        await AssertShowsHalfAsync(left);
        await AssertShowsHalfAsync(right);

        Delete(left);
        Tick(2);
        Assert.Equal(All(6, Below), Shown(_board, _board.Keys.Take(6)));
        await AssertShowsHalfAsync(right);
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task TheTypeChanged(Bar bar, LayerModes mode)
    {
        await StartAsync(bar, mode, type: DynamicLayerType.Highlight);
        Assert.Equal(All(Keys, "HighlightColor"), Shown(_board));

        Edit(_layer, l => l.layerTypeindex = (int)BarLayers.TypeOf(bar));
        await AssertShowsHalfAsync();

        Edit(_layer, l => l.layerTypeindex = (int)DynamicLayerType.Highlight);
        Tick(2);
        Assert.Equal(All(Keys, "HighlightColor"), Shown(_board));

        Edit(_layer, l => l.layerTypeindex = (int)BarLayers.TypeOf(bar));
        await AssertShowsHalfAsync();

        Edit(_layer, l => l.layerTypeindex = (int)DynamicLayerType.None);
        Tick(2);
        Assert.Equal(All(Keys, Below), Shown(_board));
    }

    [Theory]
    [MemberData(nameof(Bars))]
    public async Task Deleted(Bar bar, LayerModes mode)
    {
        await StartAsync(bar, mode);

        Delete(_layer);
        Tick(2);

        Assert.Equal(All(Keys, Below), Shown(_board));
    }

    // The empty half of the bar lies over a highlight layer.
    [Theory]
    [MemberData(nameof(Interpolated))]
    public async Task TheLayerBelowShowsThroughEmptyKeysOnlyWithBleed(Bar bar, bool bleed)
    {
        _bar = bar;
        await PlugAsync();
        var under = Dynamic(_board, DynamicLayerType.Highlight, z: 4, keys: _board.Keys.Skip(6));
        _layer = Dynamic(_board, BarLayers.TypeOf(bar), LayerModes.Interpolate, bleed);
        Half();
        Tick(3);
        int full = BarLayers.FullOf(bar);
        string lit = BarLayers.FullOf(bar, full / 2, full);

        Assert.Equal(Filled(6, Keys, lit, bleed ? "HighlightColor" : BarLayers.EmptyOf(bar)), Shown(_board));

        // Dragged above the bar, the highlight covers it whatever the bleed.
        Edit(under, l => l.zindex = 6);
        Tick(2);
        Assert.Equal(Filled(6, Keys, lit, "HighlightColor"), Shown(_board));

        Edit(under, l => l.zindex = 4);
        Tick(2);
        Assert.Equal(Filled(6, Keys, lit, bleed ? "HighlightColor" : BarLayers.EmptyOf(bar)), Shown(_board));
    }

    // Taking a key off a layer and adding it again puts it last, not back in its old place.
    [Fact]
    public async Task ABarFollowsTheNumbersOfItsKeys()
    {
        var board = await PlugAsync(4, "order");
        var layer = Dynamic(board, DynamicLayerType.HPTracker);
        (Game.Me.HPCurrent, Game.Me.HPMax) = (50, 100);

        // A dictionary fills the gap a removed entry left, so this one lists 9 before 1.
        var keys = new Dictionary<int, LedId> { [0] = board.Keys[0], [5] = board.Keys[3], [1] = board.Keys[1], [2] = board.Keys[2] };
        keys.Remove(5);
        keys[9] = board.Keys[3];
        Edit(layer, l => l.deviceLeds = keys);
        Tick(2);

        Assert.Equal(Filled(2, 4, "HpFull", "HpEmpty"), Shown(board));
    }
}
