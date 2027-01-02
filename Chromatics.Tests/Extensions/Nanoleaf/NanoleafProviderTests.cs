using System.Net;
using Chromatics.Core;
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

    // Each request is tried three times: one to switch on, one to start the stream.
    [Fact]
    public async Task AControllerThatRefusesTheStreamAtFirst_IsAskedAgainAtOnce()
    {
        using var panels = new NanoleafSimulator { FailNextWrites = 6 };
        panels.SeedHexWall(1);
        await StartAsync(new QuickProvider { ClientDefinitions = { Definition(panels) }, Check = TimeSpan.FromDays(365) });
        Assert.False(panels.Streaming);

        Paint(Rgb.Of(255, 0, 0));

        await Wait.UntilAsync(() =>
        {
            NextFrame();
            return Shown(panels) is [(100, 255, 0, 0)];
        });
    }

    // Tests must not find the panels of whoever runs them.
    private sealed class QuickProvider : NanoleafRGBDeviceProvider
    {
        public IReadOnlyList<IPEndPoint> OnTheNetwork { get; set; } = [];

        protected override TimeSpan SearchInterval => TimeSpan.FromMilliseconds(50);

        public TimeSpan Check { get; init; } = TimeSpan.FromMilliseconds(300);

        protected override TimeSpan CheckEvery => Check;

        protected override Task<IReadOnlyList<IPEndPoint>> FindControllersAsync(CancellationToken cancellationToken) => Task.FromResult(OnTheNetwork);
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

    [Fact]
    public async Task ASceneChosenWhileThePanelsAreOffInMappings_IsKept()
    {
        using var panels = new NanoleafSimulator();
        panels.SeedHexWall(1);
        var provider = await StartAsync(panels);
        var device = Assert.IsType<NanoleafDevice>(Assert.Single(Devices));
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => Shown(panels) is [(100, 255, 0, 0)]);
        await TurnOffAsync(device);

        (panels.SelectedEffect, panels.Brightness) = ("Beatdrop", 20);
        await provider.StopAsync(Cancel);

        Assert.Equal(("Beatdrop", 20), (panels.SelectedEffect, panels.Brightness));
    }

    [Fact]
    public async Task TurningPanelsOffAndRightBackOn_LeavesThemPainted()
    {
        using var panels = new NanoleafSimulator { On = false };
        panels.SeedHexWall(1);
        await StartAsync(panels);
        var device = Assert.IsType<NanoleafDevice>(Assert.Single(Devices));
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => Shown(panels) is [(100, 255, 0, 0)]);

        await TurnOffAndRightBackOnAsync(device);
        panels.Frames.Clear();
        NextFrame();

        await Wait.UntilAsync(() => panels is { On: true, Streaming: true } && Shown(panels) is [(100, 255, 0, 0)]);
        await Task.Delay(600, Cancel);
        Assert.Equal((true, true), (panels.On, panels.Streaming));
    }

    [Theory]
    [InlineData("hs")]
    [InlineData("ct")]
    public async Task PanelsThatShowedAPlainColour_GetItBack(string mode)
    {
        using var panels = new NanoleafSimulator { SelectedEffect = "*Solid*", ColorMode = mode, Hue = 120, Saturation = 80, ColorTemperature = 3200 };
        panels.SeedHexWall(1);
        var provider = await StartAsync(panels);
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => Shown(panels) is [(100, 255, 0, 0)]);

        await provider.StopAsync(Cancel);

        Assert.Equal((false, mode, 120, 80, 3200), (panels.Streaming, panels.ColorMode, panels.Hue, panels.Saturation, panels.ColorTemperature));
    }

    [Fact]
    public async Task PanelsThatLeaveStreaming_ArePaintedAgain()
    {
        using var panels = new NanoleafSimulator();
        panels.SeedHexWall(1);
        await StartAsync(panels);
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => Shown(panels) is [(100, 255, 0, 0)]);

        panels.Streaming = false;
        panels.Frames.Clear();

        await Wait.UntilAsync(() =>
        {
            NextFrame();
            return panels.Streaming && Shown(panels) is [(100, 255, 0, 0)];
        });
    }

    [Fact]
    public async Task AControllerThatIsUnplugged_IsReportedOnceAndStillPutBackLater()
    {
        using var panels = new NanoleafSimulator();
        panels.SeedHexWall(1);
        using var console = new ConsoleLog();
        var provider = await StartAsync(panels);
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => Shown(panels) is [(100, 255, 0, 0)]);

        panels.IsAway = true;
        await Wait.UntilAsync(() => Devices.SingleOrDefault()?.ConnectionState != DeviceConnectionState.Connected);
        await Wait.UntilAsync(() => console.Lines.Any(line => line.StartsWith("[Nanoleaf]")));
        await Task.Delay(500, Cancel);
        Assert.Single(console.Lines, line => line.StartsWith("[Nanoleaf]"));

        // It still shows our stream, and that is not what the user had.
        panels.IsAway = false;
        await Wait.UntilAsync(() => Devices.SingleOrDefault()?.ConnectionState == DeviceConnectionState.Connected);
        panels.Frames.Clear();
        Paint(Rgb.Of(0, 0, 255));
        await Wait.UntilAsync(() => Shown(panels) is [(100, 0, 0, 255)]);

        await provider.StopAsync(Cancel);
        Assert.Equal("Northern Lights", panels.SelectedEffect);
    }

    [Fact]
    public async Task AControllerThatMoved_IsFoundAtItsNewAddress()
    {
        using var panels = new NanoleafSimulator();
        panels.SeedHexWall(1);
        var definition = Definition(panels);
        var moved = definition.Endpoint;
        definition.Endpoint = new IPEndPoint(IPAddress.Loopback, 1);
        var settings = AppSettings.GetSettings();
        settings.deviceNanoleafAdoptedDevices = [new NanoleafAdoptedDevice { Id = "SIM", LastIp = "127.0.0.1", Port = 1 }];
        try
        {
            await StartAsync(new QuickProvider { ClientDefinitions = { definition }, OnTheNetwork = [moved] });

            Assert.Single(Devices);
            Assert.Equal(moved.Port, Assert.Single(settings.deviceNanoleafAdoptedDevices).Port);
        }
        finally { settings.deviceNanoleafAdoptedDevices = []; }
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
        var provider = new QuickProvider { ClientDefinitions = { Definition(panels) } };
        await StartAsync(provider);
        return provider;
    }
}
