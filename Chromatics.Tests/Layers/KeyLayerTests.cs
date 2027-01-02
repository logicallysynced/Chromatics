using Chromatics.Enums;
using Chromatics.Layers;
using RGB.NET.Core;
using Sharlayan.Core;
using Sharlayan.Core.Enums;
using Modifiers = Chromatics.Layers.KeybindsProcessor.Modifiers;

namespace Chromatics.Tests.Layers;

/// <summary>The layers that give every chosen key one colour, and the keybinds.</summary>
[Collection("Effects")]
public sealed class KeyLayerTests : LayerBench
{
    private const int Keys = 6;
    private const string Below = TestPalette.Below;

    /// <summary>The layers that paint their keys in one colour, and what that colour is with the game as it starts.</summary>
    public static TheoryData<DynamicLayerType, string> Plain() => new()
    {
        { DynamicLayerType.Highlight, "HighlightColor" },
        { DynamicLayerType.Black, TestPalette.Black },
        { DynamicLayerType.BattleStance, "BattleNotEngaged" },
        { DynamicLayerType.JobClassesHighlight, "JobWARHighlight" },
        { DynamicLayerType.ReactiveWeatherHighlight, "WeatherFairSkiesHighlight" },
    };

    [Theory]
    [MemberData(nameof(Plain))]
    public async Task OnlyTheChosenKeysArePainted_OnKeyboardsOfAnySize(DynamicLayerType type, string colour)
    {
        foreach (int keys in new[] { 1, 3, 5, 12, 22 })
        {
            var board = await PlugAsync(keys, $"board {keys}");
            var chosen = board.Keys.Where((_, i) => i % 2 == 0).ToArray();
            Dynamic(board, type, keys: chosen);

            Tick(2);

            Assert.Equal(All(chosen.Length, colour), Shown(board, chosen));
            Assert.Equal(All(keys - chosen.Length, Below), Shown(board, board.Keys.Except(chosen)));
        }
    }

    [Theory]
    [MemberData(nameof(Plain))]
    public async Task ThroughTheLifeOfALayer(DynamicLayerType type, string colour)
    {
        var board = await PlugAsync(Keys);
        var layer = Dynamic(board, type);
        var painted = All(Keys, colour);
        Tick(2);
        Assert.Equal(painted, Shown(board));

        for (int tick = 0; tick < 30; tick++)
        {
            Tick();
            Assert.Equal(painted, Shown(board));
        }

        Edit(layer, l => l.Enabled = false);
        Tick(2);
        Assert.Equal(All(Keys, Below), Shown(board));

        Edit(layer, l => l.Enabled = true);
        Tick(2);
        Assert.Equal(painted, Shown(board));

        Edit(layer, l => l.deviceLeds = board.Keys.Take(2).Select((k, i) => (k, i)).ToDictionary(k => k.i, k => k.k));
        Tick(2);
        Assert.Equal(Filled(2, Keys, colour, Below), Shown(board));

        Edit(layer, l => l.deviceLeds = board.Keys.Select((k, i) => (k, i)).ToDictionary(k => k.i, k => k.k));
        Tick(2);
        Assert.Equal(painted, Shown(board));

        LogOut();
        Assert.Equal(All(Keys, Below), Shown(board));
        LogIn();
        Tick(2);
        Assert.Equal(painted, Shown(board));

        // Battle Stance without a player has its own test.
        if (type != DynamicLayerType.BattleStance)
        {
            var player = Game.Player;
            Game.Player = null;
            Tick(4);
            Assert.Equal(painted, Shown(board));
            Game.Player = player;
            Tick();
            Assert.Equal(painted, Shown(board));
        }

        await ReplugAsync(board);
        Tick(2);
        Assert.Equal(painted, Shown(board));

        Delete(layer);
        Tick();
        Assert.Equal(All(Keys, Below), Shown(board));
    }

    [Theory]
    [MemberData(nameof(Plain))]
    public async Task EditedWhileThePlayerIsMissing(DynamicLayerType type, string colour)
    {
        var board = await PlugAsync(Keys);
        var layer = Dynamic(board, type);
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
    [MemberData(nameof(Plain))]
    public async Task ThePaletteChanged(DynamicLayerType type, string colour)
    {
        if (type == DynamicLayerType.Black) return;
        var board = await PlugAsync(Keys);
        Dynamic(board, type);
        Tick(2);

        Palette.Recolor(colour, 250, 10, 250);
        PaletteSaved();
        Tick(2);

        Assert.Equal(All(Keys, colour), Shown(board));
        Assert.All(Colors(board), c => Assert.Equal("#FA0AFA", CatalogText.Hex(c)));
    }

    [Theory]
    [MemberData(nameof(Plain))]
    public async Task TwoDevices_AndTwoLayersOnOne(DynamicLayerType type, string colour)
    {
        var board = await PlugAsync(Keys);
        var second = await PlugAsync(3, "second");
        var left = Dynamic(board, type, keys: board.Keys.Take(3));
        Dynamic(board, type, z: 6, keys: board.Keys.Skip(3));
        var other = Dynamic(second, type);

        Tick(2);
        Assert.Equal(All(Keys, colour), Shown(board));
        Assert.Equal(All(3, colour), Shown(second));

        Edit(left, l => l.Enabled = false);
        Edit(other, l => l.Enabled = false);
        Tick(2);
        Assert.Equal(Filled(3, Keys, Below, colour), Shown(board));
        Assert.Equal(All(3, Below), Shown(second));
    }

    public static TheoryData<DynamicLayerType> Types() => [.. Enum.GetValues<DynamicLayerType>()];

    private void SomethingToShow()
    {
        Game.Targets!.CurrentTarget = FakeGame.Mob(20, 50, 100, cast: 0.5);
        Game.Targets.FocusTarget = FakeGame.Mob(30, 50, 100, cast: 0.5);
        Game.Targets.EnmityItems.Add(new EnmityItem { ID = Game.Me.ID, Enmity = 100 });
        Game.Cast(0.5);
        Game.Actions = [Action("Q")];
    }

    // The Clear button of the Mappings tab leaves a layer without keys.
    [Theory]
    [MemberData(nameof(Types))]
    public async Task ALayerWithoutKeys_PaintsNothing(DynamicLayerType type)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, type, LayerModes.Interpolate, keys: []);
        Dynamic(board, type, LayerModes.Fade, z: 6, keys: []);
        SomethingToShow();

        Tick(3);

        Assert.Equal(All(Keys, Below), Shown(board));
    }

    // Layers stay saved for a device that is unplugged before Chromatics starts.
    [Theory]
    [MemberData(nameof(Types))]
    public async Task ALayerOfADeviceThatIsNotThere_LeavesTheOthersAlone(DynamicLayerType type)
    {
        var board = await PlugAsync(Keys);
        var gone = board with { Id = Guid.NewGuid() };
        Background(gone, BaseLayerType.JobClasses);
        Dynamic(gone, type, LayerModes.Interpolate);
        Dynamic(gone, type, LayerModes.Fade, z: 6);
        EffectLayer(gone);
        Dynamic(board, DynamicLayerType.Highlight);
        SomethingToShow();

        Tick(3);

        Assert.Equal(All(Keys, "HighlightColor"), Shown(board));
    }

    [Fact]
    public async Task Black_HidesTheLayerBelowIt()
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, DynamicLayerType.Highlight, z: 4);
        var mask = Dynamic(board, DynamicLayerType.Black, keys: board.Keys.Take(2));

        Tick(2);
        Assert.Equal(Filled(2, Keys, TestPalette.Black, "HighlightColor"), Shown(board));

        Edit(mask, l => l.Enabled = false);
        Tick(2);
        Assert.Equal(All(Keys, "HighlightColor"), Shown(board));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BattleStance_FollowsCombat(bool bleed)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, DynamicLayerType.BattleStance, bleed: bleed);
        string calm = bleed ? Below : "BattleNotEngaged";

        foreach (bool inCombat in new[] { false, true, true, false, true })
        {
            Game.Me.CombatFlags = (byte)(inCombat ? 2 : 0);
            Tick(2);
            Assert.Equal(All(Keys, inCombat ? "BattleEngaged" : calm), Shown(board));
        }
    }

    // A zone change takes the player away for some ticks.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task BattleStance_KeepsItsColourWhileThePlayerIsMissing(bool inCombat, bool bleed)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, DynamicLayerType.BattleStance, bleed: bleed);
        Game.Me.CombatFlags = (byte)(inCombat ? 2 : 0);
        Tick(2);
        var before = Shown(board);
        var player = Game.Player;

        Game.Player = null;
        for (int tick = 0; tick < 5; tick++)
        {
            Tick();
            Assert.Equal(before, Shown(board));
        }

        Game.Player = player;
        Tick();
        Assert.Equal(before, Shown(board));
    }

    [Theory]
    [InlineData(Actor.Job.PLD, "JobPLDHighlight")]
    [InlineData(Actor.Job.GLD, "JobPLDHighlight")]
    [InlineData(Actor.Job.WHM, "JobWHMHighlight")]
    [InlineData(Actor.Job.CNJ, "JobWHMHighlight")]
    [InlineData(Actor.Job.CUL, "JobCULHighlight")]
    [InlineData(Actor.Job.FSH, "JobFSHHighlight")]
    [InlineData(Actor.Job.PCT, "JobPCTHighlight")]
    [InlineData(Actor.Job.BST, "JobBSTHighlight")]
    public async Task JobClassesHighlight_FollowsTheJob(Actor.Job job, string colour)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, DynamicLayerType.JobClassesHighlight);
        Tick(2);
        Assert.Equal(All(Keys, "JobWARHighlight"), Shown(board));

        Game.Me.Job = job;
        Tick();
        Assert.Equal(All(Keys, colour), Shown(board));

        Game.Me.Job = Actor.Job.WAR;
        Tick();
        Assert.Equal(All(Keys, "JobWARHighlight"), Shown(board));
    }

    [Theory]
    [InlineData("Middle La Noscea", "Rain", "WeatherRainHighlight")]
    [InlineData("Middle La Noscea", "Clear Skies", "WeatherClearSkiesHighlight")]
    [InlineData("Middle La Noscea", "Dust Storms", "WeatherDustStormsHighlight")]
    [InlineData("Middle La Noscea", "Umbral Static", "WeatherUmbralStaticHighlight")]
    [InlineData("Middle La Noscea", "A weather of a later patch", "WeatherUnknownHighlight")]
    [InlineData(null, "Rain", "WeatherRainHighlight")]
    public async Task WeatherHighlight_FollowsTheWeather(string? zone, string weather, string colour)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, DynamicLayerType.ReactiveWeatherHighlight);
        Tick(2);
        Assert.Equal(All(Keys, "WeatherFairSkiesHighlight"), Shown(board));

        (Game.Zone, Game.Weather) = (zone, weather);
        Tick();
        Assert.Equal(All(Keys, colour), Shown(board));

        for (int tick = 0; tick < 20; tick++) Tick();
        Assert.Equal(All(Keys, colour), Shown(board));

        (Game.Zone, Game.Weather) = ("Middle La Noscea", "Fair Skies");
        Tick();
        Assert.Equal(All(Keys, "WeatherFairSkiesHighlight"), Shown(board));
    }

    // The game has no weather name while a zone loads.
    [Fact]
    public async Task WeatherHighlight_KeepsItsColourWhileTheWeatherIsUnknown()
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, DynamicLayerType.ReactiveWeatherHighlight);
        Game.Weather = "Rain";
        Tick(2);

        Game.Weather = null;
        Tick(3);
        Assert.Equal(All(Keys, "WeatherRainHighlight"), Shown(board));

        Game.Weather = "Rain";
        Tick();
        Assert.Equal(All(Keys, "WeatherRainHighlight"), Shown(board));
    }

    [Fact]
    public async Task WeatherHighlight_AddedWhileTheWeatherIsUnknown_IsNotDark()
    {
        var board = await PlugAsync(Keys);
        Game.Weather = null;
        Dynamic(board, DynamicLayerType.ReactiveWeatherHighlight);

        Tick();

        Assert.Equal(All(Keys, "WeatherUnknownHighlight"), Shown(board));
    }

    [Fact]
    public async Task WeatherHighlight_EditedWhileTheWeatherIsUnknown_ShowsTheWeatherOnceItIsBack()
    {
        var board = await PlugAsync(Keys);
        var layer = Dynamic(board, DynamicLayerType.ReactiveWeatherHighlight);
        Game.Weather = "Rain";
        Tick(2);

        Game.Weather = null;
        Tick();
        Edit(layer, _ => { });
        Tick(2);
        Game.Weather = "Rain";
        Tick(2);

        Assert.Equal(All(Keys, "WeatherRainHighlight"), Shown(board));
    }

    private static ActionItem Action(string key, string name = "Fire", int category = 2, params string[] modifiers)
    {
        var action = new ActionItem
        {
            Name = name, Category = category, IsAvailable = true, InRange = true, ChargeReady = true,
            ActionKey = key, KeyBinds = string.Join("+", [.. modifiers, key]),
        };
        action.Modifiers.AddRange(modifiers);
        return action;
    }

    /// <summary>What can be wrong with an action, and the palette entry for it.</summary>
    public static TheoryData<string, string> ActionStates() => new()
    {
        { "ready", "HotbarReady" },
        { "on cooldown", "HotbarCd" },
        { "proc", "HotbarProc" },
        { "out of range", "HotbarOutRange" },
        { "not available", "HotbarNotAvailable" },
        { "no charge", "HotbarNotAvailable" },
    };

    private static ActionItem InState(string state)
    {
        var action = Action("Q");
        switch (state)
        {
            case "on cooldown": action.CoolDownPercent = 50; break;
            case "proc": action.IsProcOrCombo = true; break;
            case "out of range": action.InRange = false; break;
            case "not available": action.IsAvailable = false; break;
            case "no charge": action.ChargeReady = false; break;
        }
        return action;
    }

    // The keys are Q, W, E, R, T and Y. Only Q has an action.
    [Theory]
    [MemberData(nameof(ActionStates))]
    public async Task Keybinds_ShowTheStateOfTheAction(string state, string colour)
    {
        var board = await PlugAsync(Keys);
        var bleeding = await PlugAsync(Keys, "bleeding");
        Dynamic(board, DynamicLayerType.Keybinds);
        Dynamic(bleeding, DynamicLayerType.Keybinds, bleed: true);
        Game.Actions = [InState(state)];

        Tick(2);

        Assert.Equal(Filled(1, Keys, colour, "KeybindDisabled"), Shown(board));
        // With bleed a ready action and a key without one let the layer below show.
        Assert.Equal(Filled(1, Keys, state == "ready" ? Below : colour, Below), Shown(bleeding));
    }

    [Fact]
    public async Task Keybinds_FollowTheActionsFromTickToTick()
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, DynamicLayerType.Keybinds);
        string ready = "HotbarReady", none = "KeybindDisabled";

        Game.Actions = [Action("Q"), Action("E")];
        Tick();
        Assert.Equal([ready, none, ready, none, none, none], Shown(board));

        // Used, so it is on cooldown.
        Game.Actions[0].CoolDownPercent = 80;
        Tick();
        Assert.Equal(["HotbarCd", none, ready, none, none, none], Shown(board));

        // Moved to another key.
        Game.Actions = [Action("W"), Action("E")];
        Tick();
        Assert.Equal([none, ready, ready, none, none, none], Shown(board));

        // Taken off the hotbars.
        Game.Actions = [];
        Tick();
        Assert.Equal(All(Keys, none), Shown(board));

        // The last action bound to a key is the one shown.
        var second = Action("Q");
        second.IsAvailable = false;
        Game.Actions = [Action("Q"), second];
        Tick();
        Assert.Equal(Filled(1, Keys, "HotbarNotAvailable", none), Shown(board));
    }

    [Theory]
    [InlineData(4, "KeybindSprint")]
    [InlineData(7, "KeybindTeleport")]
    [InlineData(3, "KeybindLimitBreak")]
    [InlineData(9999, "KeybindDisabled")]
    public async Task Keybinds_GiveGeneralActionsTheirOwnColour(int command, string colour)
    {
        var board = await PlugAsync(Keys);
        Dynamic(board, DynamicLayerType.Keybinds);
        Game.Actions = [Action("Q", category: 57)];
        Game.Actions[0].ID = command;

        Tick(2);
        Assert.Equal(Filled(1, Keys, colour, "KeybindDisabled"), Shown(board));

        if (colour == "KeybindDisabled") return;
        Game.Actions[0].IsAvailable = false;
        Tick();
        Assert.Equal(Filled(1, Keys, "HotbarNotAvailable", "KeybindDisabled"), Shown(board));
    }

    [Fact]
    public async Task Keybinds_ThroughTheLifeOfALayer()
    {
        var board = await PlugAsync(Keys);
        var layer = Dynamic(board, DynamicLayerType.Keybinds);
        Game.Actions = [Action("Q"), Action("W", "Fire", 2, "Ctrl")];
        var painted = Filled(1, Keys, "HotbarReady", "KeybindDisabled");
        Tick(2);
        Assert.Equal(painted, Shown(board));

        for (int tick = 0; tick < 30; tick++) Tick();
        Assert.Equal(painted, Shown(board));

        Game.Pushed = Modifiers.CTRL;
        Tick();
        Assert.Equal(Filled(2, Keys, "HotbarReady", "KeybindDisabled"), Shown(board));
        Game.Pushed = Modifiers.None;
        Tick();
        Assert.Equal(painted, Shown(board));

        Edit(layer, l => l.Enabled = false);
        Tick(2);
        Assert.Equal(All(Keys, Below), Shown(board));
        Edit(layer, l => l.Enabled = true);
        Tick(2);
        Assert.Equal(painted, Shown(board));

        Edit(layer, l => l.allowBleed = true);
        Tick(2);
        Assert.Equal(All(Keys, Below), Shown(board));
        Edit(layer, l => l.allowBleed = false);
        Tick(2);
        Assert.Equal(painted, Shown(board));

        // The game has no hotbars to read for a while.
        Game.CanRead = false;
        Tick(3);
        Assert.Equal(painted, Shown(board));
        Edit(layer, _ => { });
        Tick(2);
        Game.CanRead = true;
        Tick(2);
        Assert.Equal(painted, Shown(board));

        LogOut();
        LogIn();
        Tick(2);
        Assert.Equal(painted, Shown(board));

        Edit(layer, l => l.deviceLeds = board.Keys.Skip(1).Select((k, i) => (k, i)).ToDictionary(k => k.i, k => k.k));
        Tick(2);
        Assert.Equal(Filled(1, Keys, Below, "KeybindDisabled"), Shown(board));
    }

    [Fact]
    public async Task Keybinds_PaintNothingOnADeviceThatIsNotAKeyboard()
    {
        var pad = await PlugAsync(Keys, type: RGBDeviceType.Mousepad);
        Dynamic(pad, DynamicLayerType.Keybinds);
        Game.Actions = [Action("Q")];

        Tick(2);

        Assert.Equal(All(Keys, Below), Shown(pad));
    }

    [Fact]
    public async Task Keybinds_OnTwoKeyboards_AndTwoLayersOnOne()
    {
        var board = await PlugAsync(Keys);
        var second = await PlugAsync(2, "second");
        Dynamic(board, DynamicLayerType.Keybinds, keys: board.Keys.Take(3));
        Dynamic(board, DynamicLayerType.Keybinds, z: 6, keys: board.Keys.Skip(3));
        Dynamic(second, DynamicLayerType.Keybinds);
        Game.Actions = [Action("Q"), Action("R")];

        Tick(2);

        string ready = "HotbarReady", none = "KeybindDisabled";
        Assert.Equal([ready, none, none, ready, none, none], Shown(board));
        Assert.Equal([ready, none], Shown(second));
    }
}
