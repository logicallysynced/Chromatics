using Chromatics.Core;
using Chromatics.Core.Providers;
using Chromatics.Helpers;
using Chromatics.Models;
using Chromatics.Tests.Core;
using Chromatics.ViewModels;

namespace Chromatics.Tests.ViewModels;

// Saves settings, so it redirects the folder and runs apart from the other tests that do.
[Collection("MappingLayers")]
public class DeviceToggleListTests : IDisposable
{
    private readonly TestConfigFolder _config = new();
    private string _folder => _config.Path;
    private readonly List<string> _messages = [];
    private readonly DeviceToggleList _list;

    public DeviceToggleListTests()
    {
        _list = new DeviceToggleList((title, _) => { _messages.Add(title); return Task.CompletedTask; });
    }

    public void Dispose()
    {
        AppSettings.GetSettings().deviceDynamicLightingEnabled = false;
        _config.Dispose();
    }

    [Fact]
    public void EveryProvider_HasOneTile()
    {
        var labels = _list.Build().Select(t => t.Label.Replace("Windows ", "").Replace(" (Beta)", ""));
        Assert.Equal(DeviceProviders.All.Select(e => e.Name).Order(), labels.Order());
    }

    [Theory]
    [InlineData("Logitech", true)]
    [InlineData("Razer", true)]
    [InlineData("Corsair", false)]
    [InlineData("QMK (Beta)", false)]
    public void VendorTile_WarnsOnlyWhenDynamicLightingCanDriveTheSameDevices(string label, bool warns)
    {
        Assert.Equal(warns, DeviceToggleList.OverlapsFor(label, new SettingsModel { deviceDynamicLightingEnabled = true }).Count > 0);
        Assert.Empty(DeviceToggleList.OverlapsFor(label, new SettingsModel { deviceDynamicLightingEnabled = false }));
    }

    [Fact]
    public void DynamicLightingTile_NamesTheVendorsThatAreOn()
    {
        var settings = new SettingsModel
        {
            deviceRazerEnabled = true, deviceLogitechEnabled = false, deviceAsusEnabled = false,
            deviceMsiEnabled = false, deviceSteelseriesEnabled = false,
        };
        Assert.Equal(["Razer"], DeviceToggleList.OverlapsFor("Windows Dynamic Lighting (Beta)", settings));
    }

    [Fact]
    public void Tile_LoadsAndSaves_ThenUnloadsAndSaves()
    {
        var provider = new FakeProvider("Tile Board");
        var fake = new FakeEntry(provider) { IsOn = false };
        var tile = _list.Toggle(fake.Entry, "Fake", "tooltip");
        Assert.False(tile.IsEnabled);

        tile.IsEnabled = true;
        Assert.True(tile.IsEnabled);
        Assert.True(fake.IsOn);
        Assert.Contains(provider, RGBController.GetDeviceProviders());
        Assert.True(File.Exists(Path.Combine(_folder, "settings.chromatics4")));

        tile.IsEnabled = false;
        Assert.False(fake.IsOn);
        Assert.Equal(1, provider.Disposals);
        Assert.DoesNotContain(provider, RGBController.GetDeviceProviders());
        Assert.Empty(_messages);
    }

    [Fact]
    public void Tile_StaysOffWhenTheLibraryIsBlocked()
    {
        var fake = new FakeEntry(() => throw new FileLoadException("blocked")) { IsOn = false };
        var tile = _list.Toggle(fake.Entry, "Fake", "tooltip");

        tile.IsEnabled = true;

        Assert.False(tile.IsEnabled);
        Assert.False(fake.IsOn);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tile_WarnsAboutDynamicLightingBeforeItLoads(bool dynamicLighting)
    {
        AppSettings.GetSettings().deviceDynamicLightingEnabled = dynamicLighting;
        var messagesAtLoad = -1;
        var tile = _list.Toggle(new FakeEntry(() => { messagesAtLoad = _messages.Count; return null; }) { IsOn = false }.Entry, "Razer", "tooltip");

        tile.IsEnabled = true;

        Assert.Equal(dynamicLighting ? 1 : 0, messagesAtLoad);
        Assert.Equal(dynamicLighting ? ["Provider conflict"] : [], _messages);
    }

    [Fact]
    public async Task OpenRgb_TurnsBackOffWhenTheServerIsNotRunning()
    {
        var provider = new FakeProvider("OpenRGB Board");
        var fake = new FakeEntry(provider, () => new IOException("refused"));

        Assert.False(await _list.TurnOnOpenRgb(fake.Entry));

        Assert.Equal(["OpenRGB SDK server unreachable"], _messages);
        AssertOff(fake, provider);
    }

    [Fact]
    public async Task OpenRgb_TurnsBackOffWhenTheServerHasNoDevices()
    {
        var provider = new FakeProvider("none") { IsEmpty = true };
        var fake = new FakeEntry(provider);

        Assert.False(await _list.TurnOnOpenRgb(fake.Entry));

        Assert.Equal(["No OpenRGB devices found"], _messages);
        AssertOff(fake, provider);
    }

    [Fact]
    public async Task OpenRgb_StaysOnWithDevices()
    {
        var fake = new FakeEntry(new FakeProvider("OpenRGB Board")) { IsOn = false };

        Assert.True(await _list.TurnOnOpenRgb(fake.Entry));

        Assert.True(fake.IsOn);
        Assert.Empty(_messages);
        await DeviceProviders.Unload(fake.Entry);
    }

    [Fact]
    public async Task Logitech_TurnsBackOffWithoutGHub()
    {
        var provider = new FakeProvider("Logitech Board") { StartError = new InvalidOperationException("Failed to initialize Logitech-SDK.") };
        var fake = new FakeEntry(provider);

        Assert.False(await _list.TurnOnLogitech(fake.Entry));

        Assert.Equal(["Logitech G HUB not detected"], _messages);
        AssertOff(fake, provider);
    }

    [Fact]
    public async Task Logitech_StaysOnAfterAnyOtherError()
    {
        var fake = new FakeEntry(new FakeProvider("Logitech Board") { StartError = new InvalidOperationException("one mouse failed") }) { IsOn = false };

        Assert.True(await _list.TurnOnLogitech(fake.Entry));

        Assert.True(fake.IsOn);
        Assert.Empty(_messages);
        await DeviceProviders.Unload(fake.Entry);
    }

    [Fact]
    public async Task SmartLights_ConnectWithoutHoldingUpTheTile()
    {
        using var connected = new ManualResetEventSlim();
        var provider = new FakeProvider("Tile Bulb") { WaitFor = connected };
        var fake = new FakeEntry(provider) { IsOn = false };

        Assert.True(DeviceToggleList.ConnectInBackground(fake.Entry));
        Assert.True(fake.IsOn);
        Assert.DoesNotContain(provider, RGBController.GetDeviceProviders());

        connected.Set();
        await DeviceProviders.Load(fake.Entry).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Contains(provider, RGBController.GetDeviceProviders());
        await DeviceProviders.Unload(fake.Entry);
    }

    private static void AssertOff(FakeEntry fake, FakeProvider provider)
    {
        Assert.False(fake.IsOn);
        Assert.Equal(1, provider.Disposals);
        Assert.DoesNotContain(provider, RGBController.GetDeviceProviders());
    }
}
