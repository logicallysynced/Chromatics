using Chromatics.Core.Providers;
using Chromatics.Models;
using Chromatics.ViewModels;

namespace Chromatics.Tests.ViewModels;

public class DeviceToggleListTests
{
    [Fact]
    public void EveryProvider_HasOneTile()
    {
        var labels = DeviceToggleList.Build().Select(t => t.Label.Replace("Windows ", "").Replace(" (Beta)", ""));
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
}
