using System.Net;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Devices.LIFX;
using RGB.NET.Core;
using static Chromatics.Tests.Extensions.SmartLights.LifxSimulator;

namespace Chromatics.Tests.Extensions.SmartLights;

[Collection("MappingLayers")]
public sealed class LifxProviderTests : ProviderTest
{
    private const uint ZStrip = 32;

    [Fact]
    public async Task ABulbThatWasOff_LightsUpAndGoesBackToOff()
    {
        using var bulb = new LifxSimulator { IsOn = false };
        var provider = await StartAsync(bulb);

        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => bulb.IsOn && bulb.Zones[0] == Red);

        await provider.StopAsync(Cancel);
        Assert.Equal(WarmWhite, bulb.Zones[0]);
        Assert.False(bulb.IsOn);
    }

    [Fact]
    public async Task AStrip_IsPaintedAndPutBackZoneByZone()
    {
        using var strip = new LifxSimulator(zones: 50);
        Hsbk[] before = [.. Enumerable.Range(0, 50).Select(i => new Hsbk((ushort)(i * 1000), 65535, 20000, 3500))];
        strip.Zones = before;
        var provider = await StartAsync(strip, ZStrip);
        Assert.Equal(50, Assert.Single(Devices).Leds.Count());

        Paint(led => led.Id >= LedId.Custom31 ? Rgb.Of(255, 0, 0) : Rgb.Of(0, 0, 0));
        await Wait.UntilAsync(() => strip.Zones[30..].All(z => z == Red) && strip.Zones[..30].All(z => z.Brightness == 0));

        await provider.StopAsync(Cancel);
        Assert.Equal(before, strip.Zones);
    }

    [Fact]
    public async Task AStripThatDoesNotTellItsZones_ShowsOneColourEverywhere()
    {
        using var strip = new LifxSimulator(zones: 16) { TellsZones = false };
        var provider = await StartAsync(strip, ZStrip);

        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => strip.Zones.All(z => z == Red));

        await provider.StopAsync(Cancel);
        Assert.All(strip.Zones, z => Assert.Equal(WarmWhite, z));
    }

    // 511 first asks how many zones there are, 101 for the colour, and 511 again for every zone.
    [Theory]
    [InlineData(511, 101)]
    [InlineData(511, 511)]
    public async Task ALostPacketWhileReadingTheState_DoesNotCostTheRestore(int first, int second)
    {
        using var strip = new LifxSimulator(zones: 2) { IsOn = false, ToLose = new([first, second]) };
        strip.Zones = [WarmWhite, Red];
        var provider = await StartAsync(strip, ZStrip, zones: 2);

        Paint(Rgb.Of(0, 0, 255));
        await Wait.UntilAsync(() => strip.IsOn && strip.Zones.All(z => z.Hue > 40000));

        await provider.StopAsync(Cancel);
        Assert.Equal([WarmWhite, Red], strip.Zones);
        Assert.False(strip.IsOn);
    }

    [Fact]
    public async Task ABulbThatLostItsPower_GetsTheColourAgain()
    {
        using var bulb = new LifxSimulator();
        await StartAsync(bulb);
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => bulb.Zones[0] == Red);

        bulb.IsUnplugged = true;
        bulb.Zones = [WarmWhite];
        bulb.IsUnplugged = false;

        await Wait.UntilAsync(() => bulb.Zones[0] == Red);
    }

    [Fact]
    public async Task ABulbThatIsOffAtTheStart_IsFoundLater()
    {
        using var bulb = new LifxSimulator { IsUnplugged = true };
        await StartAsync(bulb);
        Assert.Empty(Devices);

        bulb.IsUnplugged = false;

        await Wait.UntilAsync(() => Devices.Count == 1);
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => bulb.Zones[0] == Red);
    }

    [Fact]
    public async Task ABulbTurnedOffInMappings_IsOnlyRead()
    {
        TurnOffInMappings("Sleeping bulb");
        using var bulb = new LifxSimulator { IsOn = false };
        await StartAsync(bulb, label: "Sleeping bulb", mac: "d0:73:d5:0a:0b:0c");

        Paint(Rgb.Of(255, 0, 0));
        await Task.Delay(300, Cancel);

        Assert.DoesNotContain(bulb.Received, type => type is 102 or 117 or 510);
        Assert.False(bulb.IsOn);
    }

    [Fact]
    public async Task TurningABulbOffAndOn_PutsItBackAndPaintsItAgain()
    {
        using var bulb = new LifxSimulator { IsOn = false };
        await StartAsync(bulb);
        var device = Assert.IsType<LifxDevice>(Assert.Single(Devices));
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => bulb.Zones[0] == Red);

        await TurnOffAsync(device);
        await Wait.UntilAsync(() => bulb is { IsOn: false } && bulb.Zones[0] == WarmWhite);

        await TurnOnAsync(device);
        await Wait.UntilAsync(() => bulb is { IsOn: true } && bulb.Zones[0] == Red);
    }

    [Fact]
    public async Task AColourChosenWhileTheBulbIsOffInMappings_IsKept()
    {
        using var bulb = new LifxSimulator();
        var provider = await StartAsync(bulb);
        var device = Assert.IsType<LifxDevice>(Assert.Single(Devices));
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => bulb.Zones[0] == Red);
        await TurnOffAsync(device);
        await Wait.UntilAsync(() => bulb.Zones[0] == WarmWhite);

        Hsbk chosen = new(12345, 65535, 1000, 3500);
        bulb.Zones = [chosen];
        await provider.StopAsync(Cancel);

        Assert.Equal(chosen, bulb.Zones[0]);
    }

    [Fact]
    public async Task ABulbThatWasNeverPainted_IsLeftAlone()
    {
        TurnOffInMappings("Resting bulb");
        using var bulb = new LifxSimulator { IsOn = false };
        var provider = await StartAsync(bulb, label: "Resting bulb", mac: "d0:73:d5:0a:0b:0d");

        bulb.IsOn = true;
        await provider.StopAsync(Cancel);
        await Task.Delay(100, Cancel);

        Assert.True(bulb.IsOn);
    }

    [Fact]
    public async Task TurningABulbOffAndRightBackOn_LeavesItPainted()
    {
        using var bulb = new LifxSimulator { IsOn = false };
        await StartAsync(bulb);
        var device = Assert.IsType<LifxDevice>(Assert.Single(Devices));
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => bulb.Zones[0] == Red);

        await TurnOffAndRightBackOnAsync(device);
        NextFrame();

        await Wait.UntilAsync(() => bulb.IsOn && bulb.Zones[0] == Red);
        await Task.Delay(600, Cancel);
        Assert.True(bulb.IsOn && bulb.Zones[0] == Red);
    }

    [Fact]
    public async Task AMatrix_IsPaintedCellByCell()
    {
        using var candle = new LifxSimulator(zones: 30) { IsMatrix = true };
        var provider = await StartAsync(candle, product: 57);
        Assert.Equal(30, Assert.Single(Devices).Leds.Count());

        Paint(led => led.Id == LedId.Custom7 ? Rgb.Of(255, 0, 0) : Rgb.Of(0, 0, 0));
        await Wait.UntilAsync(() => candle.Zones[6] == Red && candle.Zones.Where((_, i) => i != 6).All(z => z.Brightness == 0));

        await provider.StopAsync(Cancel);
        Assert.All(candle.Zones, z => Assert.Equal(WarmWhite, z));
    }

    [Fact]
    public async Task ABulb_IsNotAskedForZones()
    {
        using var bulb = new LifxSimulator();
        await StartAsync(bulb);

        Assert.DoesNotContain(511, bulb.Received);
    }

    [Fact]
    public async Task ABulbThatMoved_IsPaintedAtItsNewAddress()
    {
        using var before = new LifxSimulator();
        using var after = new LifxSimulator();
        var provider = await StartAsync(before);
        provider.NewAddress = after.Endpoint;
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => before.Zones[0] == Red);

        before.IsUnplugged = true;

        await Wait.UntilAsync(() => after.Zones[0] == Red);
    }

    // The switch on the wall can stay off for days.
    [Fact]
    public async Task ABulbThatStaysAway_IsSearchedForLessAndLess()
    {
        using var bulb = new LifxSimulator();
        var provider = await StartAsync(bulb);
        bulb.IsUnplugged = true;
        await Wait.UntilAsync(() => provider.Searches >= 3);
        int checks = provider.Checks, searches = provider.Searches;

        await Wait.UntilAsync(() => provider.Checks >= checks + 6);

        Assert.InRange(provider.Searches - searches, 0, 2);
    }

    private async Task<Provider> StartAsync(LifxSimulator light, uint product = 1, string label = "Bulb", ushort zones = 0, string mac = Mac)
    {
        var provider = new Provider { ClientDefinitions = { new LifxClientDefinition(mac, label, light.Endpoint, product, zones) } };
        await StartAsync(provider);
        return provider;
    }

    private sealed class Provider : LifxRGBDeviceProvider
    {
        protected override TimeSpan SearchInterval => TimeSpan.FromMilliseconds(50);

        protected override TimeSpan Heartbeat => TimeSpan.FromMilliseconds(200);

        /// <summary>What the next search finds.</summary>
        public volatile IPEndPoint? NewAddress;

        public volatile int Checks, Searches;

        protected override async Task CheckOpenDevicesAsync(CancellationToken cancellationToken)
        {
            await base.CheckOpenDevicesAsync(cancellationToken);
            Checks++;
        }

        // The real search would find the lights of whoever runs the tests.
        protected override Task RefreshEndpointsAsync(CancellationToken cancellationToken)
        {
            Searches++;
            if (NewAddress != null) ClientDefinitions[0].Endpoint = NewAddress;
            return Task.CompletedTask;
        }
    }
}
