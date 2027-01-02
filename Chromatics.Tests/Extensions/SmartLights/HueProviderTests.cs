using Chromatics.Core;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Devices.Hue;
using RGB.NET.Core;

namespace Chromatics.Tests.Extensions.SmartLights;

[Collection("MappingLayers")]
public sealed class HueProviderTests : ProviderTest
{
    private HueSimulator _bridge = new();

    public HueProviderTests() => AppSettings.GetSettings().deviceHueBridgeClientKey = "test key";

    public override void Dispose()
    {
        base.Dispose();
        AppSettings.GetSettings().deviceHueBridgeClientKey = AppSettings.GetSettings().deviceHueBridgeId = "";
        _bridge.Dispose();
    }

    [Fact]
    public async Task ABulbThatWasOff_LightsUpAndGoesBackToOff()
    {
        _bridge.IsOn = false;
        var provider = await StartAsync();

        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => _bridge is { IsOn: true, Brightness: 100, X: > 0.6 });

        await provider.StopAsync(Cancel);
        Assert.Equal((false, 40.0, 0.5), (_bridge.IsOn, _bridge.Brightness, _bridge.X));
    }

    [Fact]
    public async Task Black_SwitchesTheBulbOff()
    {
        await StartAsync();

        Paint(Rgb.Of(0, 0, 0));

        await Wait.UntilAsync(() => !_bridge.IsOn);
    }

    [Fact]
    public async Task ABusyBridge_StillGetsTheColourAndTheRestore()
    {
        var provider = await StartAsync();
        _bridge.WritesToRefuse = 2;
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => _bridge.X > 0.6);

        _bridge.WritesToRefuse = 2;
        await provider.StopAsync(Cancel);

        Assert.Equal((40.0, 0.5), (_bridge.Brightness, _bridge.X));
    }

    [Fact]
    public async Task AReplyWithErrors_IsSentAgain()
    {
        var provider = await StartAsync();
        _bridge.WritesWithErrors = 2;
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => _bridge.X > 0.6);

        _bridge.WritesWithErrors = 1;
        await provider.StopAsync(Cancel);

        Assert.Equal((40.0, 0.5), (_bridge.Brightness, _bridge.X));
    }

    [Fact]
    public async Task ABulbThatRefusesEverything_StaysConnectedAndGetsEachColourOnce()
    {
        var provider = await StartAsync();
        _bridge.IsBulbConnected = false;
        await provider.CheckedTwiceAsync();
        _bridge.WritesWithErrors = int.MaxValue;
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => _bridge.Errors >= 3);

        for (var i = 1; i <= 12; i++)
        {
            Paint(i % 2 == 0 ? Rgb.Of(255, 0, 0) : Rgb.Of(0, 0, 255));
            await Wait.UntilAsync(() => _bridge.Errors >= 3 + i);
        }

        await Task.Delay(500, Cancel);
        Assert.Equal(15, _bridge.Errors);

        _bridge.WritesWithErrors = 0;
        Paint(Rgb.Of(0, 255, 0));
        await Wait.UntilAsync(() => _bridge.X < 0.3);
    }

    // Nothing else would send a colour that stays.
    [Fact]
    public async Task ABulbThatRefusedAColour_GetsItAtTheNextCheck()
    {
        await StartAsync();
        _bridge.WritesWithErrors = 4;
        Paint(Rgb.Of(255, 0, 0));

        await Wait.UntilAsync(() => _bridge.X > 0.6);
    }

    [Fact]
    public async Task ABridgeThatIsAwayAtTheStart_IsFoundLater()
    {
        _bridge.IsAway = true;
        await StartAsync();
        Assert.Empty(Devices);

        _bridge.IsAway = false;

        await Wait.UntilAsync(() => Devices.Count == 1);
    }

    [Fact]
    public async Task ABulbThatLostItsPower_GetsTheColourAgain()
    {
        var provider = await StartAsync();
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => _bridge.X > 0.6);

        _bridge.IsBulbConnected = false;
        await provider.CheckedTwiceAsync();
        _bridge.ShowOwnColour();
        _bridge.IsBulbConnected = true;
        await provider.CheckedTwiceAsync();
        NextFrame();

        await Wait.UntilAsync(() => _bridge.X > 0.6);
    }

    [Fact]
    public async Task ABulbThatStaysConnected_IsNotPaintedAgain()
    {
        var provider = await StartAsync();
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => _bridge.X > 0.6);

        await provider.CheckedTwiceAsync();
        NextFrame();
        await Task.Delay(300, Cancel);

        Assert.Single(_bridge.Writes);
    }

    // A bulb can lose its power while the bridge is busy, and come back after.
    [Fact]
    public async Task ABridgeThatIsAwayForAMoment_StillKnowsWhichBulbLostItsPower()
    {
        var provider = await StartAsync();
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => _bridge.X > 0.6);
        _bridge.IsBulbConnected = false;
        await provider.CheckedTwiceAsync();

        _bridge.IsAway = true;
        await provider.CheckedTwiceAsync();
        Assert.Equal(DeviceConnectionState.Connected, Devices.Single().ConnectionState);
        _bridge.ShowOwnColour();
        _bridge.IsBulbConnected = true;
        _bridge.IsAway = false;
        await provider.CheckedTwiceAsync();
        NextFrame();

        await Wait.UntilAsync(() => _bridge.X > 0.6);
    }

    // RGB.NET tries a lost light again after a second, and each time it is listed the user is told it is back.
    [Fact]
    public async Task ABridgeThatIsGone_KeepsItsLightsLostUntilItAnswers()
    {
        await StartAsync();
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => _bridge.X > 0.6);

        _bridge.IsAway = true;
        Paint(Rgb.Of(0, 0, 255));
        var bulb = Devices.Single();
        await Wait.UntilAsync(() => bulb.ConnectionState == DeviceConnectionState.Disconnected);
        var end = DateTime.UtcNow.AddSeconds(3);
        while (DateTime.UtcNow < end)
        {
            Assert.Equal(DeviceConnectionState.Disconnected, bulb.ConnectionState);
            await Task.Delay(10, Cancel);
        }

        _bridge.IsAway = false;
        await Wait.UntilAsync(() => Devices.Single().ConnectionState == DeviceConnectionState.Connected);
        NextFrame();
        await Wait.UntilAsync(() => _bridge.X < 0.3);
    }

    [Fact]
    public async Task ABulbTurnedOffInMappings_IsOnlyRead()
    {
        TurnOffInMappings("Hue bulb");
        await StartAsync();

        Paint(Rgb.Of(255, 0, 0));
        await Task.Delay(300, Cancel);

        Assert.Empty(_bridge.Writes);
    }

    [Fact]
    public async Task AColourChosenWhileTheBulbIsOffInMappings_IsKept()
    {
        var provider = await StartAsync();
        var device = Assert.IsType<HueDevice>(Assert.Single(Devices));
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => _bridge.X > 0.6);
        await TurnOffAsync(device);
        Assert.Equal(0.5, _bridge.X);

        _bridge.IsOn = false;
        await provider.StopAsync(Cancel);

        Assert.False(_bridge.IsOn);
    }

    [Fact]
    public async Task TurningABulbOffAndRightBackOn_LeavesItPainted()
    {
        _bridge.IsOn = false;
        await StartAsync();
        var device = Assert.IsType<HueDevice>(Assert.Single(Devices));
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => _bridge.X > 0.6);

        await TurnOffAndRightBackOnAsync(device);
        NextFrame();

        await Wait.UntilAsync(() => _bridge is { IsOn: true, X: > 0.6 });
        await Task.Delay(600, Cancel);
        Assert.True(_bridge is { IsOn: true, X: > 0.6 });
    }

    [Fact]
    public async Task ADarkColour_IsDim()
    {
        await StartAsync();

        Paint(Rgb.Of(51, 0, 0));

        await Wait.UntilAsync(() => _bridge is { X: > 0.6, Brightness: > 19 and < 21 });
    }

    [Fact]
    public async Task AWhiteBulb_GetsOnlyTheBrightness()
    {
        _bridge.TakeColoursAway();
        var provider = await StartAsync();

        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => _bridge.Brightness == 100);
        await provider.StopAsync(Cancel);

        Assert.Equal((0, 40.0), (_bridge.Errors, _bridge.Brightness));
    }

    // The bridge answers with error pages above about ten requests a second.
    [Fact]
    public async Task SeveralBulbs_ShareTheLimitOfTheBridge()
    {
        _bridge = new HueSimulator(bulbs: 4);
        await StartAsync();
        _bridge.Requests.Clear();

        var end = DateTime.UtcNow.AddSeconds(2);
        for (var i = 0; DateTime.UtcNow < end; i++)
        {
            Paint(i % 2 == 0 ? Rgb.Of(255, 0, 0) : Rgb.Of(0, 0, 255));
            await Task.Delay(20, Cancel);
        }

        // The checks of the test provider are not limited, but those are reads.
        Assert.InRange(_bridge.Writes.Count, 12, 23);
    }

    [Fact]
    public async Task ABridgeThatHangs_DoesNotHoldUpClosing()
    {
        _bridge = new HueSimulator(bulbs: 6);
        var provider = await StartAsync();
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => _bridge.Writes.Count >= 6);

        _bridge.IsHanging = true;
        var start = DateTime.UtcNow;
        await provider.StopAsync(Cancel);

        // One time limit for the whole bridge, and the pause between two bulbs.
        Assert.InRange((DateTime.UtcNow - start).TotalSeconds, 0, 4);
    }

    // Its bulbs could not be put back later.
    [Fact]
    public async Task ABulbThatCannotBeReadYet_IsNotPaintedUntilItCan()
    {
        _bridge.IsHangingOnBulbs = true;
        var provider = await StartAsync();
        Assert.Empty(Devices);

        _bridge.IsHangingOnBulbs = false;
        await Wait.UntilAsync(() => Devices.Count == 1);
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => _bridge.X > 0.6);
        await provider.StopAsync(Cancel);

        Assert.Equal((40.0, 0.5), (_bridge.Brightness, _bridge.X));
    }

    [Fact]
    public async Task ABridgeThatWasSlowOnce_StillPutsItsBulbsBack()
    {
        var provider = await StartAsync();
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => _bridge.X > 0.6);
        ((HueDevice)Devices.Single()).Bridge.IsSilent = true;

        await provider.StopAsync(Cancel);

        Assert.Equal((40.0, 0.5), (_bridge.Brightness, _bridge.X));
    }

    [Theory]
    [InlineData(100, 150)]
    [InlineData(300, 450)]
    [InlineData(900, 600)]
    [InlineData(5000, 150)]
    public void AFade_LastsUntilTheNextColour(int sinceLastMs, int fadeMs) =>
        Assert.Equal(fadeMs, HueBridge.FadeFor(TimeSpan.FromMilliseconds(sinceLastMs)).TotalMilliseconds);

    [Fact]
    public async Task AnotherBridgeOnTheNetwork_IsNotGivenOurKey()
    {
        AppSettings.GetSettings().deviceHueBridgeId = "ours";

        await StartAsync(address: "127.0.0.9");

        Assert.Empty(Devices);
        Assert.Empty(_bridge.Requests);
    }

    [Fact]
    public async Task ABridgeThatNoLongerKnowsUs_SaysWhatToDo()
    {
        using var console = new ConsoleLog();
        _bridge.IsPairingGone = true;

        var provider = await StartAsync();
        await provider.CheckedTwiceAsync();

        Assert.Equal("[Hue] The Hue Bridge no longer accepts Chromatics. Pair it again in Settings.", Assert.Single(console.Lines, l => l.StartsWith("[Hue]")));
    }

    [Fact]
    public async Task ABridgeThatMovedBeforeTheStart_IsFoundAtItsNewAddress()
    {
        var settings = AppSettings.GetSettings();
        var saved = settings.deviceHueBridgeIP;
        try
        {
            await StartAsync(address: "127.0.0.9");

            Assert.Single(Devices);
            Assert.Equal(HueSimulator.Address, settings.deviceHueBridgeIP);
        }
        finally { settings.deviceHueBridgeIP = saved; }
    }

    private async Task<Provider> StartAsync(string address = HueSimulator.Address)
    {
        var provider = new Provider(_bridge) { ClientDefinitions = { new HueClientDefinition(address, "app") } };
        await StartAsync(provider);
        return provider;
    }

    private sealed class Provider(HueSimulator bridge) : HueRGBDeviceProvider
    {
        /// <summary>How often it asked which bulbs have power.</summary>
        public volatile int Checks;

        /// <summary>The second check began after the call, so it sees what the test changed.</summary>
        public async Task CheckedTwiceAsync()
        {
            var before = Checks;
            await Wait.UntilAsync(() => Checks >= before + 2);
        }

        protected override TimeSpan SearchInterval => TimeSpan.FromMilliseconds(50);

        protected override TimeSpan RequestTimeout => TimeSpan.FromSeconds(1);

        // The real search asks Philips.
        protected override Task<IReadOnlyList<HueBridgeDiscovery.DiscoveredBridge>> FindBridgesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<HueBridgeDiscovery.DiscoveredBridge>>([new() { Id = "other", InternalIp = HueSimulator.Address }]);

        protected override HttpClient CreateClient(string ip) =>
            new(ip == HueSimulator.Address ? bridge : new HueSimulator { IsAway = true }, disposeHandler: false) { Timeout = RequestTimeout };

        protected override async Task CheckOpenDevicesAsync(CancellationToken cancellationToken)
        {
            await base.CheckOpenDevicesAsync(cancellationToken);
            Checks++;
        }
    }
}
