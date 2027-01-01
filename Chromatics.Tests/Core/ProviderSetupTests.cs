using System.Collections;
using Chromatics.Core.Providers;
using Chromatics.Extensions.RGB.NET.Devices.Hue;
using Chromatics.Extensions.RGB.NET.Devices.LIFX;
using Chromatics.Extensions.RGB.NET.Devices.Nanoleaf;
using Chromatics.Extensions.RGB.NET.Devices.Yeelight;
using Chromatics.Extensions.RGB.NET.Devices.QmkRawHid;
using Chromatics.Extensions.RGB.NET.Devices.Alienware;
using Chromatics.Models;
using RGB.NET.Devices.Corsair;

namespace Chromatics.Tests.Core;

// Creates the real providers but never starts one, so nothing is contacted.
// Each setup runs twice, because Settings repeats what launch already did.
// Shares a collection with DeviceProvidersTests, which loads LIFX. With lights
// set up here at the same time, that load would search the real network.
[Collection("MappingLayers")]
public class ProviderSetupTests
{
    [Fact]
    public void Corsair_AsksForExclusiveControl()
    {
        CorsairDeviceProvider.ExclusiveAccess = false;
        ProviderSetup.Corsair();
        ProviderSetup.Corsair();

        Assert.True(CorsairDeviceProvider.ExclusiveAccess);
        Assert.Single(CorsairDeviceProvider.PossibleX64NativePaths, path => Path.IsPathRooted(path) && path.EndsWith(@"x64\CUESDK.dll"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Razer_EmulatesDevicesOnlyWhenAsked(bool emulate)
    {
        dynamic provider = ProviderSetup.Razer(new SettingsModel { showEmulatorDevices = emulate });
#if DEBUG
        emulate = true;
#endif
        Assert.Equal(emulate ? "All" : "None", (string)provider.LoadEmulatorDevices.ToString());
    }

    [Theory]
    [InlineData(null, "127.0.0.1")]
    [InlineData("  ", "127.0.0.1")]
    [InlineData(" 192.0.2.5 ", "192.0.2.5")]
    public void OpenRgb_UsesTheSavedServerOnce(string? saved, string expected)
    {
        var settings = new SettingsModel { openRgbServerIp = saved };
        ProviderSetup.OpenRgb(settings);
        var definitions = Definitions(ProviderSetup.OpenRgb(settings), "DeviceDefinitions");

        dynamic server = Assert.Single(definitions);
        Assert.Equal(expected, (string)server.Ip);
        Assert.Equal(6742, (int)server.Port);
    }

    [Fact]
    public void OpenRgb_ReportsAServerThatNeverAnswered()
    {
        dynamic server = Assert.Single(Definitions(ProviderSetup.OpenRgb(new SettingsModel()), "DeviceDefinitions"));
        Assert.NotNull(ProviderSetup.FindOpenRgbProblem());

        server.LastError = "refused";
        Assert.Equal("refused", ProviderSetup.FindOpenRgbProblem().Message);

        server.Connected = true;
        Assert.Null(ProviderSetup.FindOpenRgbProblem());
    }

    [Fact]
    public void Hue_NeedsABridge() =>
        Assert.Null(ProviderSetup.Hue(new SettingsModel { deviceHueBridgeIP = "" }));

    [Fact]
    public void Hue_AddsTheBridgeOnce()
    {
        var settings = new SettingsModel { deviceHueBridgeIP = "192.0.2.9" };
        ProviderSetup.Hue(settings);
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
        ProviderSetup.Lifx(settings);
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
        ProviderSetup.Nanoleaf(settings);
        var wall = Assert.Single(Assert.IsType<NanoleafRGBDeviceProvider>(ProviderSetup.Nanoleaf(settings)).ClientDefinitions);

        Assert.Equal("paired", wall.Id);
        Assert.Equal(16021, wall.Endpoint.Port);
        Assert.Equal([3, 1], wall.PanelOrder);
        Assert.Equal(12, NanoleafRGBDeviceProvider.UpdateRateHz);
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
        ProviderSetup.Yeelight(settings);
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
        for (int i = 0; i < 2; i++)
        {
            Assert.Single(Assert.IsType<QmkRawHidRGBDeviceProvider>(ProviderSetup.Qmk(settings)).AdoptedDevices);
            var chassis = Definitions(ProviderSetup.Alienware(settings), "ClientDefinitions");
            Assert.Equal(["PerKeyV5", "Unknown"], chassis.Select(c => ((dynamic)c).ApiVersion.ToString()).Cast<string>());
        }
    }

    private static List<object> Definitions(object provider, string property) =>
        ((IEnumerable)provider.GetType().GetProperty(property)!.GetValue(provider)!).Cast<object>().ToList();
}
