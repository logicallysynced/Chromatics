using Chromatics.Core;
using Chromatics.Core.Providers;
using Chromatics.DecoratorHarnessUI;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Localization;
using RGB.NET.Core;
using Xunit;

namespace Chromatics.Tests.Harness;

public class VirtualKeyboardTests
{
    [Fact]
    public async Task ItHasEveryKeyTheAppKnows_AndNoneOverlap()
    {
        using var surface = new RGBSurface();
        var host = new DeviceHost(surface, _ => { }, _ => false);
        var keyboard = new VirtualKeyboard();
        keyboard.Plug();
        await host.AddAsync("Virtual keyboard", () => keyboard.Provider);

        var leds = Assert.Single(surface.Devices).Leds.ToList();
        Assert.Empty(KeyLocalization.GetActiveGrid(KeyboardLocalization.qwerty).Keys.Except(leds.Select(l => l.Id)));
        foreach (var a in leds)
            foreach (var b in leds.Where(l => l != a))
                Assert.False(Overlap(a.Boundary, b.Boundary), $"{a.Id} overlaps {b.Id}");

        await host.CloseAsync(TimeSpan.FromSeconds(5));
    }

    private static bool Overlap(Rectangle a, Rectangle b) =>
        a.Location.X + a.Size.Width > b.Location.X + 0.01 && b.Location.X + b.Size.Width > a.Location.X + 0.01
        && a.Location.Y + a.Size.Height > b.Location.Y + 0.01 && b.Location.Y + b.Size.Height > a.Location.Y + 0.01;
}
