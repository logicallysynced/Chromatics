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
    [InlineData("Alienware (Beta)", true)]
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
    public async Task Tile_LoadsAndSaves_ThenUnloadsAndSaves()
    {
        var fake = new FakeEntry(new FakeProvider("Tile Board")) { IsOn = false };
        var tile = _list.Toggle(fake.Entry, "Fake", "tooltip");
        Assert.False(tile.IsEnabled);

        tile.IsEnabled = true;
        await Wait.UntilAsync(() => fake.IsOn);
        Assert.True(tile.IsEnabled);
        Assert.True(IsLive("Tile Board"));
        await Wait.UntilAsync(() => File.Exists(Path.Combine(_folder, "settings.chromatics4")));

        tile.IsEnabled = false;
        await Wait.UntilAsync(() => !fake.IsOn);
        await Wait.UntilAsync(() => !IsLive("Tile Board"));
        Assert.Empty(_messages);
    }

    // G HUB or the OpenRGB server can start later.
    [Fact]
    public async Task Tile_StaysOnWhileTheVendorAppIsClosed()
    {
        var provider = new FakeProvider("Patient Board") { StartError = new IOException("refused") };
        var fake = new FakeEntry(provider) { IsOn = false };
        var tile = _list.Toggle(fake.Entry, "Fake", "tooltip");

        tile.IsEnabled = true;
        await Wait.UntilAsync(() => fake.IsOn);
        Assert.True(tile.IsEnabled);

        await Wait.UntilAsync(() => _messages.Count == 1);
        Assert.Equal("Fake is not running", _messages[0]);

        provider.StartError = null;
        await Wait.UntilAsync(() => IsLive("Patient Board"));
        await DeviceProviders.Unload(fake.Entry);
    }

    [Fact]
    public async Task Tile_TurnsBackOffWhenTheLibraryIsBlocked()
    {
        var fake = new FakeEntry(() => throw new FileLoadException("blocked")) { IsOn = false };
        var tile = _list.Toggle(fake.Entry, "Fake", "tooltip");

        tile.IsEnabled = true;

        await Wait.UntilAsync(() => !tile.IsEnabled);
        Assert.False(fake.IsOn);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Tile_WarnsAboutDynamicLightingBeforeItLoads(bool dynamicLighting)
    {
        AppSettings.GetSettings().deviceDynamicLightingEnabled = dynamicLighting;
        var messagesAtLoad = -1;
        var tile = _list.Toggle(new FakeEntry(() => { messagesAtLoad = _messages.Count; return null; }) { IsOn = false }.Entry, "Razer", "tooltip");

        tile.IsEnabled = true;

        await Wait.UntilAsync(() => messagesAtLoad >= 0);
        Assert.Equal(dynamicLighting ? 1 : 0, messagesAtLoad);
        Assert.Equal(dynamicLighting ? ["Provider conflict"] : [], _messages);
    }

    [Fact]
    public async Task SmartLights_ConnectWithoutHoldingUpTheTile()
    {
        var found = new TaskCompletionSource();
        var fake = new FakeEntry(new FakeProvider("Tile Bulb") { HoldSearch = found.Task }) { IsOn = false };

        Assert.True(DeviceToggleList.ConnectInBackground(fake.Entry));
        Assert.True(fake.IsOn);
        Assert.False(IsLive("Tile Bulb"));

        found.SetResult();
        await Wait.UntilAsync(() => IsLive("Tile Bulb"));
        await DeviceProviders.Unload(fake.Entry);
    }

    private static bool IsLive(string name) => RGBController.GetLiveDevices().Values.Any(d => d.DeviceInfo.DeviceName == name);
}
