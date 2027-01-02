using System.Net;
using Chromatics.Extensions.RGB.NET.Devices.LIFX;
using Chromatics.Extensions.RGB.NET.Devices.Yeelight;
using Chromatics.ViewModels;
using LifxDevice = Chromatics.Extensions.RGB.NET.Devices.LIFX.Protocol.LifxDiscovery.DiscoveredDevice;
using YeelightBulb = Chromatics.Extensions.RGB.NET.Devices.Yeelight.Protocol.YeelightDiscovery.DiscoveredBulb;

namespace Chromatics.Tests.ViewModels;

public class LightAdoptionTests
{
    private static readonly IPEndPoint _address = new(IPAddress.Parse("192.0.2.7"), 55443);

    private static readonly Dictionary<string, LifxAdoptedDevice> _savedLifx = new()
    {
        ["d0:73:d5:00:00:01"] = new() { Mac = "d0:73:d5:00:00:01", Label = "Desk", LastIp = "192.0.2.1", ProductId = 38, ZoneCount = 10 },
    };

    private static readonly Dictionary<string, YeelightAdoptedDevice> _savedYeelight = new()
    {
        ["0x01"] = new() { Id = "0x01", Label = "Shelf", LastIp = "192.0.2.1", LastPort = 55443, Model = "Light Strip 1" },
    };

    [Fact]
    public async Task Lifx_ASilentDeviceKeepsItsAddress()
    {
        using var window = new LifxAdoptionDialogViewModel(_ => Task.FromResult<IReadOnlyList<LifxDevice>>([]));
        await window.StartDiscoveryAsync(_savedLifx, TestContext.Current.CancellationToken);

        var kept = Assert.Single(window.Chosen());
        Assert.Equal(("192.0.2.1", 38u, (ushort)10), (kept.LastIp, kept.ProductId, kept.ZoneCount));
        Assert.False(window.Bulbs[0].IsOnline);
    }

    [Fact]
    public async Task Lifx_ADeviceThatAnswersUpdatesItsRowAndNewOnesStartUnticked()
    {
        using var window = new LifxAdoptionDialogViewModel(_ => Task.FromResult<IReadOnlyList<LifxDevice>>(
        [
            new() { Mac = "D0:73:D5:00:00:01", Label = "Desk strip", Endpoint = _address },
            new() { Mac = "d0:73:d5:00:00:02", Label = "Lamp", Endpoint = _address },
        ]));
        await window.StartDiscoveryAsync(_savedLifx, TestContext.Current.CancellationToken);

        Assert.Equal(2, window.Bulbs.Count);
        var kept = Assert.Single(window.Chosen());
        Assert.Equal(("Desk strip", "192.0.2.7"), (kept.Label, kept.LastIp));
    }

    // Closing the window or searching again cancels the search that is running.
    [Fact]
    public async Task Lifx_ACancelledSearchChangesNothing()
    {
        using var cancel = new CancellationTokenSource();
        using var window = new LifxAdoptionDialogViewModel(_ =>
        {
            cancel.Cancel();
            return Task.FromResult<IReadOnlyList<LifxDevice>>([new() { Mac = "d0:73:d5:00:00:02", Label = "Lamp", Endpoint = _address }]);
        });
        await window.StartDiscoveryAsync(_savedLifx, cancel.Token);

        Assert.Equal("Desk", Assert.Single(window.Bulbs).Label);
    }

    [Fact]
    public async Task Lifx_ADeviceListedTwiceIsSavedOnce()
    {
        using var window = new LifxAdoptionDialogViewModel(_ => Task.FromResult<IReadOnlyList<LifxDevice>>([]));
        await window.StartDiscoveryAsync(_savedLifx, TestContext.Current.CancellationToken);
        window.Bulbs.Add(new LifxBulbItem { Mac = "D0:73:D5:00:00:01", Label = "Desk", IsSelected = true });

        Assert.Single(window.Chosen());
    }

    [Fact]
    public async Task AFailedSearchSaysSoAndCanBeRepeated()
    {
        using var window = new LifxAdoptionDialogViewModel(_ => throw new IOException("no network"));
        await window.StartDiscoveryAsync(_savedLifx, TestContext.Current.CancellationToken);

        Assert.Contains("no network", window.StatusText);
        Assert.False(window.IsDiscovering);
        Assert.Single(window.Chosen());
    }

    // The model decides what kind of device it is, so the name must not be saved in its place.
    [Fact]
    public async Task Yeelight_SavesTheModelAndShowsItsName()
    {
        using var window = new YeelightAdoptionDialogViewModel(_ => Task.FromResult<IReadOnlyList<YeelightBulb>>(
        [
            new() { Id = "0x02", Model = "bslamp2", Endpoint = _address, Support = ["set_rgb"] },
            new() { Id = "0x03", Model = "newone9", Endpoint = _address },
        ]));
        await window.StartDiscoveryAsync(_savedYeelight, TestContext.Current.CancellationToken);
        foreach (var bulb in window.Bulbs) bulb.IsSelected = true;

        Assert.Equal(["Light Strip 1", "Bedside Lamp 2", "Yeelight newone9"], window.Bulbs.Select(b => b.ModelName));
        Assert.Equal(["strip1", "bslamp2", "newone9"], window.Chosen().Select(b => b.Model));
        Assert.Equal(["192.0.2.1", "192.0.2.7", "192.0.2.7"], window.Chosen().Select(b => b.LastIp));
        Assert.Equal(["set_rgb"], window.Chosen()[1].Support);
    }

    [Fact]
    public async Task Yeelight_ACancelledSearchChangesNothing()
    {
        using var cancel = new CancellationTokenSource();
        using var window = new YeelightAdoptionDialogViewModel(_ =>
        {
            cancel.Cancel();
            return Task.FromResult<IReadOnlyList<YeelightBulb>>([new() { Id = "0x02", Model = "color", Endpoint = _address }]);
        });
        await window.StartDiscoveryAsync(_savedYeelight, cancel.Token);

        Assert.Single(window.Bulbs);
    }

    // Versions before 4.5.55 saved these in place of the model.
    [Theory]
    [InlineData("strip1", "strip1")]
    [InlineData("Light Strip 1", "strip1")]
    [InlineData("Yeelight newone9", "newone9")]
    [InlineData("Yeelight Yeelight newone9", "newone9")]
    [InlineData("Yeelight bulb", "")]
    [InlineData(null, "")]
    public void Yeelight_UnderstandsWhatOlderVersionsSaved(string? saved, string model) =>
        Assert.Equal(model, YeelightModelCatalog.GetOrDefault(saved).Model);
}
