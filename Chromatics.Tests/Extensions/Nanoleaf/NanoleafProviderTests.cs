using System.Net;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Devices.Nanoleaf;
using Chromatics.Tests.Extensions.SmartLights;
using RGB.NET.Core;

namespace Chromatics.Tests.Extensions.Nanoleaf;

[Collection("MappingLayers")]
public sealed class NanoleafProviderTests : ProviderTest
{
    [Fact]
    public async Task PanelsThatWereOff_LightUpAndGoBackToTheirSceneAndOff()
    {
        using var panels = new NanoleafSimulator { On = false };
        panels.SeedHexWall(3);
        var provider = await StartAsync(panels);
        Assert.Equal(3, Assert.Single(Devices).Leds.Count());

        Paint(led => led.Id == LedId.Custom2 ? Rgb.Of(255, 0, 0) : Rgb.Of(0, 0, 255));
        await Wait.UntilAsync(() => Shown(panels) is [(100, 0, 0, 255), (101, 255, 0, 0), (102, 0, 0, 255)]);
        Assert.True(panels.On);

        await provider.StopAsync(Cancel);
        Assert.Equal((false, 60, "Northern Lights", false), (panels.On, panels.Brightness, panels.SelectedEffect, panels.Streaming));
    }

    [Fact]
    public async Task AControllerThatIsOffAtTheStart_IsFoundLater()
    {
        using var panels = new NanoleafSimulator();
        panels.SeedHexWall(3);
        var definition = Definition(panels);
        var endpoint = definition.Endpoint;
        definition.Endpoint = new IPEndPoint(IPAddress.Loopback, 1);
        await StartAsync(new QuickProvider { ClientDefinitions = { definition } });
        Assert.Empty(Devices);

        definition.Endpoint = endpoint;

        await Wait.UntilAsync(() => Devices.Count == 1);
    }

    private sealed class QuickProvider : NanoleafRGBDeviceProvider
    {
        protected override TimeSpan SearchInterval => TimeSpan.FromMilliseconds(50);
    }

    [Fact]
    public async Task PanelsTurnedOffInMappings_KeepTheirScene()
    {
        TurnOffInMappings("Wall");
        using var panels = new NanoleafSimulator { On = false };
        panels.SeedHexWall(3);
        await StartAsync(panels);

        Paint(Rgb.Of(255, 0, 0));
        await Task.Delay(300, Cancel);

        Assert.Equal((false, false), (panels.On, panels.Streaming));
        Assert.Empty(panels.Frames);
    }

    [Fact]
    public async Task TurningPanelsOffAndOn_PutsThemBackAndPaintsThemAgain()
    {
        using var panels = new NanoleafSimulator();
        panels.SeedHexWall(1);
        await StartAsync(panels);
        var device = Assert.IsType<NanoleafDevice>(Assert.Single(Devices));
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => Shown(panels) is [(100, 255, 0, 0)]);

        await TurnOffAsync(device);
        Assert.False(panels.Streaming);
        panels.Frames.Clear();

        await TurnOnAsync(device);
        await Wait.UntilAsync(() => panels.Streaming && Shown(panels) is [(100, 255, 0, 0)]);
    }

    // extControl v2: panel count, then id, red, green, blue, white and fade time per panel.
    private static (int, int, int, int)[] Shown(NanoleafSimulator panels)
    {
        if (!panels.Frames.TryPeek(out _)) return [];
        var frame = panels.Frames.Last();
        return [.. Enumerable.Range(0, (frame[0] << 8) | frame[1]).Select(i => 2 + i * 8)
            .Select(o => ((frame[o] << 8) | frame[o + 1], (int)frame[o + 2], (int)frame[o + 3], (int)frame[o + 4]))];
    }

    private static NanoleafClientDefinition Definition(NanoleafSimulator panels) =>
        new("SIM", "Wall", new IPEndPoint(IPAddress.Loopback, panels.HttpPort), panels.Token, "NL42", "7.1.2", panels.Panels.Count);

    private async Task<NanoleafRGBDeviceProvider> StartAsync(NanoleafSimulator panels)
    {
        var provider = new NanoleafRGBDeviceProvider { ClientDefinitions = { Definition(panels) } };
        await StartAsync(provider);
        return provider;
    }
}
