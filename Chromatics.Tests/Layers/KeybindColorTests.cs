using Chromatics.Helpers;
using Chromatics.Layers;
using Chromatics.Models;
using RGB.NET.Core;
using Sharlayan.Core;

namespace Chromatics.Tests.Layers;

public class KeybindColorTests
{
    private const int General = 57, Main = 59, Waymark = 64;

    private readonly PaletteColorModel _palette = new();

    private static ActionItem Ready() => Command(2, 1);

    private static ActionItem Command(int kind, int id) =>
        new() { Name = "Fire", Category = kind, ID = id, IsAvailable = true, InRange = true, ChargeReady = true };

    private Color? Of(ActionItem action, bool bleed = false) => KeybindsProcessor.GetActionColor(action, _palette, bleed);

    private static Color Rgb(ColorMapping mapping) => ColorHelper.ColorToRGBColor(mapping.Color);

    // The number of a command in the game's own tables, and its palette entry.
    [Theory]
    [InlineData(General, 3, nameof(PaletteColorModel.KeybindLimitBreak))]
    [InlineData(General, 4, nameof(PaletteColorModel.KeybindSprint))]
    [InlineData(General, 6, nameof(PaletteColorModel.KeybindRepair))]
    [InlineData(General, 7, nameof(PaletteColorModel.KeybindTeleport))]
    [InlineData(General, 8, nameof(PaletteColorModel.KeybindReturn))]
    [InlineData(General, 20, nameof(PaletteColorModel.KeybindDig))]
    [InlineData(General, 26, nameof(PaletteColorModel.KeybindDutyAction))]
    [InlineData(General, 27, nameof(PaletteColorModel.KeybindDutyAction))]
    [InlineData(Main, 10, nameof(PaletteColorModel.KeybindInventory))]
    [InlineData(Main, 16, nameof(PaletteColorModel.KeybindMap))]
    [InlineData(Main, 17, nameof(PaletteColorModel.KeybindEmotes))]
    [InlineData(Main, 18, nameof(PaletteColorModel.KeybindSigns))]
    [InlineData(Main, 28, nameof(PaletteColorModel.KeybindLinkshells))]
    [InlineData(Main, 35, nameof(PaletteColorModel.KeybindTeleport))]
    [InlineData(Main, 36, nameof(PaletteColorModel.KeybindReturn))]
    [InlineData(Main, 58, nameof(PaletteColorModel.KeybindWaymarks))]
    [InlineData(Main, 59, nameof(PaletteColorModel.KeybindReadyCheck))]
    [InlineData(Main, 67, nameof(PaletteColorModel.KeybindAetherCurrents))]
    [InlineData(Main, 73, nameof(PaletteColorModel.KeybindCountdown))]
    [InlineData(Main, 74, nameof(PaletteColorModel.KeybindContacts))]
    [InlineData(Main, 79, nameof(PaletteColorModel.KeybindRecordReadyCheck))]
    [InlineData(Main, 80, nameof(PaletteColorModel.KeybindCrossWorldLS))]
    [InlineData(Waymark, 1, nameof(PaletteColorModel.KeybindWaymarks))]
    public void EachCommandHasItsOwnColour(int kind, int id, string entry)
    {
        var mapping = (ColorMapping)typeof(PaletteColorModel).GetField(entry)!.GetValue(_palette)!;
        Assert.Equal(Rgb(mapping), Of(Command(kind, id)));
        Assert.Equal(Rgb(mapping), Of(Command(kind, id), bleed: true));
    }

    [Theory]
    [InlineData(General)]
    [InlineData(Main)]
    public void ACommandWithoutAColourShowsNothing(int kind) => Assert.Null(Of(Command(kind, 9999)));

    // Emotes, items and crafting actions have a state like any other action.
    [Theory]
    [InlineData(49)]
    [InlineData(51)]
    [InlineData(56)]
    public void OtherKindsShowTheirState(int kind) => Assert.Equal(Rgb(_palette.HotbarReady), Of(Command(kind, 4)));

    [Fact]
    public void ACommandOnCooldownIsNotAvailable()
    {
        var sprint = Command(General, 4);
        sprint.CoolDownPercent = 10;
        Assert.Equal(Rgb(_palette.HotbarNotAvailable), Of(sprint));
    }

    [Theory]
    [InlineData("Q", "", "Q")]
    [InlineData("+", "", "+")]
    [InlineData("NUM+", "", "NUM+")]
    [InlineData("Ctrl+Q", "Ctrl", "Q")]
    [InlineData("Ctrl++", "Ctrl", "+")]
    [InlineData("Ctrl+NUM+", "Ctrl", "NUM+")]
    [InlineData(" Strg+Alt+Umsch+0 ", "Strg Alt Umsch", "0")]
    public void AKeyBindIsTakenApart(string text, string modifiers, string key)
    {
        var split = KeybindsProcessor.SplitKeyBind(text);
        Assert.Equal((modifiers, key), (string.Join(" ", split!.Value.Modifiers), split.Value.Key));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void NoKeyBindIsNoKey(string? text) => Assert.Null(KeybindsProcessor.SplitKeyBind(text!));

    [Fact]
    public void AnActionShowsItsState()
    {
        Assert.Equal(Rgb(_palette.HotbarReady), Of(Ready()));
        Assert.Equal(Color.Transparent, Of(Ready(), bleed: true));

        var action = Ready();
        action.CoolDownPercent = 10;
        Assert.Equal(Rgb(_palette.HotbarCd), Of(action));

        action.IsProcOrCombo = true;
        Assert.Equal(Rgb(_palette.HotbarProc), Of(action));

        action.InRange = false;
        Assert.Equal(Rgb(_palette.HotbarOutRange), Of(action));

        action.ChargeReady = false;
        Assert.Equal(Rgb(_palette.HotbarNotAvailable), Of(action));
    }
}
