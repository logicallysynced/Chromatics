using Chromatics.Core;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Devices.Hue;
using HueApi;
using RGB.NET.Core;

namespace Chromatics.Tests.Extensions.SmartLights;

[Collection("MappingLayers")]
public sealed class HueProviderTests : SmartLightTest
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
    public async Task ABridgeThatIsAwayAtTheStart_IsFoundLater()
    {
        _bridge.IsAway = true;
        var provider = await StartAsync();
        Assert.Empty(Devices);

        _bridge.IsAway = false;
        provider.RequestRescan();

        await Wait.UntilAsync(() => Devices.Count == 1);
    }

    [Fact]
    public async Task ABulbThatLostItsPower_GetsTheColourAgain()
    {
        var provider = await StartAsync();
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => _bridge.X > 0.6);

        _bridge.IsBulbConnected = false;
        var asked = provider.Checks;
        provider.RequestRescan();
        await Wait.UntilAsync(() => provider.Checks > asked);
        _bridge.ShowOwnColour();
        _bridge.IsBulbConnected = true;
        provider.RequestRescan();
        await Wait.UntilAsync(() => provider.Checks > asked + 1);
        NextFrame();

        await Wait.UntilAsync(() => _bridge.X > 0.6);
    }

    [Fact]
    public async Task ABulbThatStaysConnected_IsNotPaintedAgain()
    {
        var provider = await StartAsync();
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => _bridge.X > 0.6);

        provider.RequestRescan();
        await Wait.UntilAsync(() => provider.Checks > 1);
        NextFrame();
        await Task.Delay(300, Cancel);

        Assert.Single(_bridge.Writes);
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

        protected override LocalHueApi CreateBridge(string ip, string key) => new(ip, key, new HttpClient(bridge, disposeHandler: false));

        protected override async Task CheckOpenDevicesAsync(CancellationToken cancellationToken)
        {
            await base.CheckOpenDevicesAsync(cancellationToken);
            Checks++;
        }
    }
}
