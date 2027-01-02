using Chromatics.Core;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Devices.Hue;
using HueApi;
using RGB.NET.Core;

namespace Chromatics.Tests.Extensions.SmartLights;

[Collection("MappingLayers")]
public sealed class HueProviderTests : ProviderTest
{
    private readonly HueSimulator _bridge = new();

    public HueProviderTests() => AppSettings.GetSettings().deviceHueBridgeClientKey = "test key";

    public override void Dispose()
    {
        base.Dispose();
        AppSettings.GetSettings().deviceHueBridgeClientKey = "";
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

    private async Task<Provider> StartAsync()
    {
        var provider = new Provider(_bridge) { ClientDefinitions = { new HueClientDefinition("127.0.0.1", "app", "") } };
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

        protected override LocalHueApi CreateBridge(string ip, string key) => new(ip, key, new HttpClient(bridge, disposeHandler: false));

        protected override async Task CheckOpenDevicesAsync(CancellationToken cancellationToken)
        {
            await base.CheckOpenDevicesAsync(cancellationToken);
            Checks++;
        }
    }
}
