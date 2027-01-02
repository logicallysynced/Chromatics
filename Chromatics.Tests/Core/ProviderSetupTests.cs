using System.Reflection;
using Chromatics.Core.Providers;
using Chromatics.Extensions.RGB.NET.Devices.Hue;
using Chromatics.Extensions.RGB.NET.Devices.LIFX;
using Chromatics.Extensions.RGB.NET.Devices.Nanoleaf;
using Chromatics.Extensions.RGB.NET.Devices.Yeelight;
using Chromatics.Extensions.RGB.NET.Devices.QmkRawHid;
using Chromatics.Extensions.RGB.NET.Devices.Alienware;
using Chromatics.Models;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using RGB.NET.Devices.Corsair;
using RGB.NET.Devices.OpenRGB;
using RGB.NET.Devices.Razer;

namespace Chromatics.Tests.Core;

// Creates the real providers but never starts one, so nothing is contacted.
public class ProviderSetupTests
{
    [Fact]
    public void Corsair_AsksForExclusiveControl()
    {
        var options = Options<CorsairDeviceProviderOptions>(ProviderSetup.Corsair());

        Assert.True(options.ExclusiveAccess);
        Assert.Single(options.LibrarySearchPaths, path => Path.IsPathRooted(path) && path.EndsWith(@"x64\CUESDK.dll"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Razer_EmulatesDevicesOnlyWhenAsked(bool emulate)
    {
        var options = Options<RazerDeviceProviderOptions>(ProviderSetup.Razer(new SettingsModel { showEmulatorDevices = emulate }));
#if DEBUG
        emulate = true;
#endif
        Assert.Equal(emulate ? RazerEndpointType.All : RazerEndpointType.None, options.LoadEmulatorDevices);
    }

    [Theory]
    [InlineData(null, "127.0.0.1")]
    [InlineData("  ", "127.0.0.1")]
    [InlineData(" 192.0.2.5 ", "192.0.2.5")]
    public void OpenRgb_UsesTheSavedServer(string? saved, string expected)
    {
        var options = Options<OpenRGBDeviceProviderOptions>(ProviderSetup.OpenRgb(new SettingsModel { openRgbServerIp = saved }));

        var server = Assert.Single(options.Servers);
        Assert.Equal((expected, 6742), (server.Host, server.Port));
    }

    [Fact]
    public void Hue_NeedsABridge() =>
        Assert.Null(ProviderSetup.Hue(new SettingsModel { deviceHueBridgeIP = "" }));

    [Fact]
    public void Hue_AddsTheBridge()
    {
        var settings = new SettingsModel { deviceHueBridgeIP = "192.0.2.9" };
        var provider = Assert.IsType<HueRGBDeviceProvider>(ProviderSetup.Hue(settings));

        Assert.Equal("192.0.2.9", Assert.Single(provider.ClientDefinitions).Ip);
    }

    [Fact]
    public void Lifx_KeepsALightWhoseAddressIsUnknown()
    {
        var settings = new SettingsModel
        {
            deviceLifxAdoptedDevices =
            [
                new LifxAdoptedDevice { Mac = "aa", LastIp = "192.0.2.1" },
                new LifxAdoptedDevice { Mac = "bb", LastIp = "" },
            ],
        };
        var lights = Assert.IsType<LifxRGBDeviceProvider>(ProviderSetup.Lifx(settings)).ClientDefinitions;

        Assert.Equal(["aa", "bb"], lights.Select(l => l.Mac));
        Assert.Equal("192.0.2.1:56700", lights[0].Endpoint.ToString());
        Assert.Null(lights[1].Endpoint);
    }

    [Fact]
    public void Nanoleaf_SkipsWallsThatAreNotPaired()
    {
        var settings = new SettingsModel
        {
            nanoleafUpdateRateHz = 12,
            deviceNanoleafAdoptedDevices =
            [
                new NanoleafAdoptedDevice { Id = "paired", AuthToken = "t", LastIp = "192.0.2.2", PanelOrder = [3, 1] },
                new NanoleafAdoptedDevice { Id = "no token", LastIp = "192.0.2.3" },
                new NanoleafAdoptedDevice { Id = "no address", AuthToken = "t" },
            ],
        };
        var provider = Assert.IsType<NanoleafRGBDeviceProvider>(ProviderSetup.Nanoleaf(settings));
        var wall = Assert.Single(provider.ClientDefinitions);

        Assert.Equal("paired", wall.Id);
        Assert.Equal(16021, wall.Endpoint.Port);
        Assert.Equal([3, 1], wall.PanelOrder);
        Assert.Equal(12, provider.UpdateRateHz);
    }

    [Fact]
    public void Yeelight_UsesTheSavedPortOrTheUsualOne()
    {
        var settings = new SettingsModel
        {
            deviceYeelightAdoptedDevices =
            [
                new YeelightAdoptedDevice { Id = "a", LastIp = "192.0.2.4", LastPort = 1234 },
                new YeelightAdoptedDevice { Id = "b", LastIp = "192.0.2.5", LastPort = 0 },
            ],
        };
        var lights = Assert.IsType<YeelightRGBDeviceProvider>(ProviderSetup.Yeelight(settings)).ClientDefinitions;

        Assert.Equal([1234, 55443], lights.Select(l => l.Endpoint.Port));
    }

    [Fact]
    public void QmkAndAlienware_LoadTheSavedDevices()
    {
        var settings = new SettingsModel
        {
            deviceQmkRawHidAdoptedDevices = [new QmkRawHidAdoptedDevice { VendorId = 1, ProductId = 2, Manufacturer = "m", Product = "p" }],
            deviceAlienwareAdoptedDevices =
            [
                new AlienwareAdoptedDevice { VendorId = 3, ApiVersion = "PerKeyV5" },
                new AlienwareAdoptedDevice { VendorId = 4, ApiVersion = "from a newer version" },
            ],
        };
        Assert.Single(Assert.IsType<QmkRawHidRGBDeviceProvider>(ProviderSetup.Qmk(settings)).AdoptedDevices);
        var chassis = Assert.IsType<AlienwareRGBDeviceProvider>(ProviderSetup.Alienware(settings)).ClientDefinitions;
        Assert.Equal(["PerKeyV5", "Unknown"], chassis.Select(c => c.ApiVersion.ToString()));
    }

    // Turning a provider off and on again needs a new one, because a stopped one cannot start.
    [Fact]
    public void EverySetup_CreatesANewProvider() =>
        Assert.All(DeviceProviders.All, entry =>
        {
            var settings = Everything();
            var first = Assert.IsType<IRGBDeviceProvider>(entry.Prepare(settings), exactMatch: false);
            Assert.NotSame(first, entry.Prepare(settings));
        });

    // With something adopted for each, so no setup searches for devices.
    private static SettingsModel Everything() => new()
    {
        deviceHueBridgeIP = "192.0.2.9",
        deviceYeelightAdoptedDevices = [new YeelightAdoptedDevice { Id = "a" }],
        deviceQmkRawHidAdoptedDevices = [new QmkRawHidAdoptedDevice()],
        deviceAlienwareAdoptedDevices = [new AlienwareAdoptedDevice()],
    };

    private static T Options<T>(object provider) where T : RGBDeviceProviderOptions =>
        Assert.IsType<T>(provider.GetType().GetProperty("Options", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(provider));
}
