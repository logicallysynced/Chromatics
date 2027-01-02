using Chromatics.Core;
using Chromatics.Core.Providers;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Helpers;
using Chromatics.Layers;
using Chromatics.Models;
using Chromatics.Tests.Core;
using Chromatics.Tests.Effects;
using RGB.NET.Core;
using RGB.NET.Devices.Debug;
using Sharlayan.Core;
using Sharlayan.Core.Enums;
using Modifiers = Chromatics.Layers.KeybindsProcessor.Modifiers;

namespace Chromatics.Tests.Layers;

/// <summary>Runs layers on a keyboard in the app's own surface, with made-up game data.</summary>
[Collection("Effects")]
public sealed class LayersOnADeviceTests : IAsyncLifetime
{
    private static int _lastId = 90100;
    private static readonly LedId[] _keys = [LedId.Keyboard_Q, LedId.Keyboard_W, LedId.Keyboard_4, LedId.Keyboard_BracketLeft];

    // Layer processors remember a layer by its id.
    private readonly int _id = ++_lastId;

    private readonly DeviceProviderEntry _entry;
    private readonly TestConfigFolder _config = new();
    private readonly PaletteColorModel _palette = RGBController.GetActivePalette();
    private readonly RGBSurface _surface = RGBController.GetLiveSurfaces();
    private EffectLedGroup? _below;
    private Layer _layer = null!;
    private IRGBDevice _device = null!;

    public LayersOnADeviceTests()
    {
        var provider = new DebugDeviceProvider();
        provider.SimulateArrive(TestBoard.Layout(RGBDeviceType.Keyboard, [.. _keys.Select((k, i) => (k, 0, i))]), "board");
        _entry = new FakeEntry(() => provider).Entry;
    }

    public async ValueTask InitializeAsync()
    {
        await DeviceProviders.Load(_entry);
        await Wait.UntilAsync(() => RGBController.GetLiveDevices().Count > 0);
        (var guid, _device) = RGBController.GetLiveDevices().Single();
        _layer = new Layer("1", _id, 0, LayerType.DynamicLayer, guid, RGBDeviceType.Keyboard, 0, 5, true,
            _keys.Select((k, i) => (k, i)).ToDictionary(k => k.i, k => k.k), false, LayerModes.Interpolate);
        // What shows through once a layer is off.
        _below = new EffectLedGroup(_surface, _device.Leds) { ZIndex = -1, Brush = new SolidColorBrush(Rgb.Of(1, 2, 3)) };
    }

    public async ValueTask DisposeAsync()
    {
        LayerProcessorFactory.Instance.ForgetDeletedLayers([_id]);
        LayerProcessorFactory.Instance.ForgetDeletedLayers([]);
        _below?.Detach();
        await DeviceProviders.Unload(_entry);
        RGBController.ForgetSavedDevices();
        _config.Dispose();
    }

    private const string Nothing = "#010203";

    private string[] Shown()
    {
        _surface.Update();
        return [.. _keys.Select(k => CatalogText.Hex(_device.Leds.First(l => l.Id == k).Output))];
    }

    private static string Hex(ColorMapping mapping) => CatalogText.Hex(ColorHelper.ColorToRGBColor(mapping.Color));

    private static ActionItem Action(string key, params string[] modifiers)
    {
        var action = new ActionItem
        {
            Name = "Fire", Category = 2, IsAvailable = true, InRange = true, ChargeReady = true,
            ActionKey = key, KeyBinds = string.Join("+", [.. modifiers, key]),
        };
        action.Modifiers.AddRange(modifiers);
        return action;
    }

    [Fact]
    public void Keybinds_AKeyGoesOutWhenItsModifierIsLetGo()
    {
        string ready = Hex(_palette.HotbarReady), unused = Hex(_palette.KeybindDisabled);
        ActionItem[] actions = [Action("Q"), Action("W", "Ctrl")];

        KeybindsProcessor.Instance.Show(_layer, actions, Modifiers.None);
        Assert.Equal([ready, unused, unused, unused], Shown());

        // Keys without a binding for Ctrl keep their colour.
        KeybindsProcessor.Instance.Show(_layer, actions, Modifiers.CTRL);
        Assert.Equal([ready, ready, unused, unused], Shown());

        KeybindsProcessor.Instance.Show(_layer, actions, Modifiers.None);
        Assert.Equal([ready, unused, unused, unused], Shown());
    }

    // The keys are at the places of the US keys Q, W, 4 and [.
    [Theory]
    [InlineData(KeyboardLocalization.qwerty, "Q", "W", "4", "[")]
    [InlineData(KeyboardLocalization.qwertz, "Q", "W", "4", "Ü")]
    [InlineData(KeyboardLocalization.qwertz, "q", "w", "4", "ü")]
    [InlineData(KeyboardLocalization.azerty, "A", "Z", "4", "^")]
    [InlineData(KeyboardLocalization.azerty, "A", "Z", "'", "^")]
    public void Keybinds_LightTheKeyWithThatNamePrintedOnIt(KeyboardLocalization layout, params string[] names)
    {
        string ready = Hex(_palette.HotbarReady), unused = Hex(_palette.KeybindDisabled);
        var settings = AppSettings.GetSettings();
        var before = settings.keyboardLayout;
        settings.keyboardLayout = layout;
        try
        {
            foreach (var name in names)
            {
                KeybindsProcessor.Instance.Show(_layer, [Action(name)], Modifiers.None);
                Assert.Equal(names.Select(n => n == name ? ready : unused), Shown());
            }
        }
        finally
        {
            settings.keyboardLayout = before;
        }
    }

    [Fact]
    public void Keybinds_WithoutGameData_TheKeysStay()
    {
        KeybindsProcessor.Instance.Show(_layer, [Action("Q")], Modifiers.None);
        var before = Shown();
        KeybindsProcessor.Instance.Show(_layer, null, Modifiers.None);
        Assert.Equal(before, Shown());
    }

    [Theory]
    [InlineData(LayerModes.Interpolate)]
    [InlineData(LayerModes.Fade)]
    public void TargetCastbar_EmptiesWithoutATarget(LayerModes mode)
    {
        _layer.layerModes = mode;
        TargetCastbarProcessor.Instance.Show(_layer, 1);
        Assert.All(Shown(), c => Assert.Equal(Hex(_palette.TargetCastbar), c));

        Assert.Equal(0, TargetCastbarProcessor.ProgressOf(null));
        TargetCastbarProcessor.Instance.Show(_layer, TargetCastbarProcessor.ProgressOf(new TargetInfo()));
        Assert.All(Shown(), c => Assert.Equal(Hex(_palette.TargetCastbarEmpty), c));
    }

    [Theory]
    [InlineData(100, 4, false)]
    [InlineData(74, 2, false)]
    [InlineData(22, 1, false)]
    [InlineData(20, 1, false)]
    [InlineData(19, 1, true)]
    [InlineData(1, 1, true)]
    [InlineData(0, 0, true)]
    public void HpBar_ShowsTheWarningUntilThePlayerIsDead(int hp, int lit, bool isCritical)
    {
        HPTrackerProcessor.Instance.Show(_layer, (hp * 1000, 100_000));
        var colour = Hex(isCritical ? _palette.HpCritical : _palette.HpFull);
        Assert.Equal(Enumerable.Range(0, 4).Select(i => i < lit ? colour : Hex(_palette.HpEmpty)), Shown());
    }

    // The number of lit keys is the same before and after.
    [Fact]
    public void HpBar_ChangesColourWithoutLosingAKey()
    {
        var hp = HPTrackerProcessor.Instance;
        hp.Show(_layer, (30, 100));
        Assert.Equal(Hex(_palette.HpFull), Shown()[0]);
        hp.Show(_layer, (10, 100));
        Assert.Equal(Hex(_palette.HpCritical), Shown()[0]);
        hp.Show(_layer, (30, 100));
        Assert.Equal(Hex(_palette.HpFull), Shown()[0]);
    }

    [Theory]
    [InlineData(LayerModes.Interpolate)]
    [InlineData(LayerModes.Fade)]
    public void HpBar_IsPaintedAgainAfterAChange(LayerModes mode)
    {
        _layer.layerModes = mode;
        HPTrackerProcessor.Instance.Show(_layer, (100, 100));
        _layer.requestUpdate = true;
        HPTrackerProcessor.Instance.Show(_layer, null);
        HPTrackerProcessor.Instance.Show(_layer, (100, 100));
        Assert.All(Shown(), c => Assert.Equal(Hex(_palette.HpFull), c));
    }

    [Fact]
    public void HpBar_IsPaintedAgainInEveryMode()
    {
        foreach (var mode in new[] { LayerModes.Interpolate, LayerModes.Fade, LayerModes.Interpolate, LayerModes.Fade })
        {
            _layer.layerModes = mode;
            HPTrackerProcessor.Instance.Show(_layer, (100, 100));
            Assert.All(Shown(), c => Assert.Equal(Hex(_palette.HpFull), c));
        }
    }

    public static TheoryData<char, LayerModes> Gauges() => new MatrixTheoryData<char, LayerModes>(['A', 'B', 'C'], [LayerModes.Interpolate, LayerModes.Fade]);

    private void ShowGauge(char gauge, Actor.Job? job, JobGaugeResponse? value)
    {
        _layer.BeginFrame();
        switch (gauge)
        {
            case 'A': JobGaugeAProcessor.Instance.Show(_layer, job, value); break;
            case 'B': JobGaugeBProcessor.Instance.Show(_layer, job, value); break;
            case 'C': JobGaugeCProcessor.Instance.Show(_layer, job, value); break;
        }
    }

    private static JobGaugeResponse Full(Color color) => new() { currentValue = 5, maxValue = 5, fullColor = color, emptyColor = Rgb.Of(0, 0, 50) };

    [Theory]
    [MemberData(nameof(Gauges))]
    public void JobGauge_IsPaintedAgainAfterAChange(char gauge, LayerModes mode)
    {
        _layer.layerModes = mode;
        ShowGauge(gauge, Actor.Job.WAR, Full(Rgb.Of(200, 0, 0)));
        Assert.All(Shown(), c => Assert.Equal("#C80000", c));

        // The request has to wait until the game can be read.
        _layer.requestUpdate = true;
        ShowGauge(gauge, null, null);
        Assert.True(_layer.requestUpdate);
        ShowGauge(gauge, Actor.Job.WAR, Full(Rgb.Of(200, 0, 0)));
        Assert.All(Shown(), c => Assert.Equal("#C80000", c));
        Assert.False(_layer.requestUpdate);
    }

    [Theory]
    [MemberData(nameof(Gauges))]
    public void JobGauge_FollowsTheJob(char gauge, LayerModes mode)
    {
        _layer.layerModes = mode;
        ShowGauge(gauge, Actor.Job.WAR, Full(Rgb.Of(200, 0, 0)));
        ShowGauge(gauge, Actor.Job.MIN, null);
        Assert.All(Shown(), c => Assert.Equal(Nothing, c));

        ShowGauge(gauge, Actor.Job.WAR, Full(Rgb.Of(200, 0, 0)));
        Assert.All(Shown(), c => Assert.Equal("#C80000", c));
    }

    // Any effect processor can clear the request first, which takes the bell's group away.
    [Fact]
    public void DutyFinderBell_KeepsFlashingWhenItsGroupIsRebuilt()
    {
        var bell = DutyFinderBellProcessor.Instance;
        var settings = RGBController.GetEffectsSettings();
        bool wasOn = settings.effect_dfbell;
        settings.effect_dfbell = true;
        try
        {
            bell.Show(_layer, false);
            bell.Show(_layer, true);
            var flash = Brush();
            Assert.NotEmpty(flash.Decorators);

            RGBController.RemoveLayerGroup(_id);
            bell.Show(_layer, true);
            Assert.Same(flash, Brush());

            bell.Show(_layer, false);
            Assert.Empty(Brush().Decorators);
        }
        finally
        {
            bell.Show(_layer, false);
            settings.effect_dfbell = wasOn;
        }

        SolidColorBrush Brush() => Assert.IsType<SolidColorBrush>(Assert.Single(RGBController.GetLiveLayerGroups()[_id]).Brush);
    }

    private static readonly RaidScene _flash = new(RaidSceneKind.RedFlash);

    [Fact]
    public void RaidEffects_AreForEveryBackgroundTheUserHasOn()
    {
        var raid = RaidEffectProcessor.Instance;
        var settings = RGBController.GetEffectsSettings();

        raid.Show(_layer, _flash);
        Assert.All(Shown(), c => Assert.Equal("#FF0000", c));

        settings.effect_raideffects = false;
        try { raid.Show(_layer, _flash); }
        finally { settings.effect_raideffects = true; }
        Assert.All(Shown(), c => Assert.Equal(Nothing, c));

        raid.Show(_layer, _flash);
        _layer.Enabled = false;
        raid.Show(_layer, _flash);
        Assert.All(Shown(), c => Assert.Equal(Nothing, c));

        _layer.Enabled = true;
        raid.Show(_layer, _flash);
        raid.Show(_layer, default);
        Assert.All(Shown(), c => Assert.Equal(Nothing, c));
    }

    [Fact]
    public void ADeletedLayerTakesItsRaidEffectAlong()
    {
        LayerProcessorFactory.Instance.ForgetDeletedLayers([_id]);
        RaidEffectProcessor.Instance.Show(_layer, _flash);
        Assert.All(Shown(), c => Assert.Equal("#FF0000", c));

        LayerProcessorFactory.Instance.ForgetDeletedLayers([]);
        Assert.All(Shown(), c => Assert.Equal(Nothing, c));
    }
}
