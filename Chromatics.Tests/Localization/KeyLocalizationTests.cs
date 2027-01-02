using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using Chromatics.Localization;
using Chromatics.Tests.Effects;
using RGB.NET.Core;

namespace Chromatics.Tests.Localization;

public class KeyLocalizationTests
{
    [Theory]
    [InlineData(KeyboardLocalization.qwerty)]
    [InlineData(KeyboardLocalization.qwertz)]
    [InlineData(KeyboardLocalization.azerty)]
    public void GetLocalizedKeys_AllDefinedLocales_ReturnNonEmptyLayout(KeyboardLocalization locale)
    {
        var keys = KeyLocalization.GetLocalizedKeys(locale);

        Assert.NotNull(keys);
        Assert.NotEmpty(keys);
    }

    [Fact]
    public void GetLocalizedKeys_UnknownLocale_FallsBackToQwerty()
    {
        var qwerty = KeyLocalization.GetLocalizedKeys(KeyboardLocalization.qwerty);
        var fallback = KeyLocalization.GetLocalizedKeys((KeyboardLocalization)999);

        Assert.Same(qwerty, fallback);
    }

    [Theory]
    [InlineData(KeyboardLocalization.qwerty)]
    [InlineData(KeyboardLocalization.qwertz)]
    [InlineData(KeyboardLocalization.azerty)]
    public void GetLocalizedKeys_ContainsNoDuplicateLedIds(KeyboardLocalization locale)
    {
        // Regression guard: a duplicate LedId in the layout would mean two keycaps
        // light the same LED, which would look "stuck" during input-driven effects.
        var keys = KeyLocalization.GetLocalizedKeys(locale);
        var ledIds = keys.Select(k => k.LedType).ToList();

        Assert.Equal(ledIds.Count, ledIds.Distinct().Count());
    }

    // Without a place of their own, effects that move across the keyboard skip these keys.
    [Fact]
    public void EffectsReachTheTwoKeysOnlyIsoKeyboardsHave()
    {
        var (surface, leds) = TestBoard.Create(RGBDeviceType.Keyboard,
            [(LedId.Keyboard_A, 0, 0), (LedId.Keyboard_NonUsTilde, 0, 1), (LedId.Keyboard_NonUsBackslash, 0, 2)]);
        using var _ = surface;

        var (grid, maxRow, maxCol) = DeviceGridHelper.GetGrid(new EffectLedGroup(surface, leds));

        Assert.All(leds, l => Assert.Contains(l.Id, grid));
        Assert.Equal(grid.Count, grid.Values.Select(p => (p[0], p[1])).Distinct().Count());
        Assert.Equal((KeyLocalization.QWERTY_Grid.Values.Max(p => p[0]), KeyLocalization.QWERTY_Grid.Values.Max(p => p[1])), (maxRow, maxCol));
    }
}
