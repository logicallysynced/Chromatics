using Chromatics.Helpers;
using Chromatics.Layers;
using Chromatics.Models;
using RGB.NET.Core;
using Sharlayan.Core;

namespace Chromatics.Tests.Layers;

public class KeybindColorTests
{
    private const int Command = 49;

    private readonly PaletteColorModel _palette = new();

    private static ActionItem Ready(string name = "Fire", int category = 2) =>
        new() { Name = name, Category = category, IsAvailable = true, InRange = true, ChargeReady = true };

    private Color? Of(ActionItem action, bool bleed = false) => KeybindsProcessor.GetActionColor(action, _palette, bleed);

    private static Color Rgb(ColorMapping mapping) => ColorHelper.ColorToRGBColor(mapping.Color);

    [Fact]
    public void EachCommandHasItsOwnColour()
    {
        Assert.Equal(Rgb(_palette.KeybindSprint), Of(Ready("Sprint", Command)));
        Assert.Equal(Rgb(_palette.KeybindTeleport), Of(Ready("Teleport", Command)));
        Assert.Equal(Rgb(_palette.KeybindMap), Of(Ready("Map", Command)));
        Assert.Null(Of(Ready("Something new", Command)));
    }

    [Fact]
    public void ACommandOnCooldownIsNotAvailable()
    {
        var sprint = Ready("Sprint", Command);
        sprint.CoolDownPercent = 10;
        Assert.Equal(Rgb(_palette.HotbarNotAvailable), Of(sprint));
    }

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
