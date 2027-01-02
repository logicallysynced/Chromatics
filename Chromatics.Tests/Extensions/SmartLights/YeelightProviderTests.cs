using System.Text;
using Chromatics.Extensions.RGB.NET.Devices.Yeelight.Protocol;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Devices.Yeelight;
using RGB.NET.Core;

namespace Chromatics.Tests.Extensions.SmartLights;

[Collection("MappingLayers")]
public sealed class YeelightProviderTests : ProviderTest
{
    private const string Red = "16711680";
    private const string Blue = "255";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ALampThatWasOff_LightsUpAndGoesBackToOff(bool music)
    {
        using var lamp = new YeelightSimulator { ["power"] = "off" };
        var provider = await StartAsync(lamp, music ? ["set_music"] : []);

        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => lamp["rgb"] == Red && lamp["bright"] == "100");
        Assert.Equal("on", lamp["power"]);
        Assert.Equal(music ? 1 : 0, lamp.MusicConnections);

        await provider.StopAsync(Cancel);
        await Wait.UntilAsync(() => lamp["power"] == "off");
        Assert.Equal(("2", "2700", "50"), (lamp["color_mode"], lamp["ct"], lamp["bright"]));
        Assert.Empty(lamp.Garbage);
    }

    // Without Music Mode a lamp ignores everything after 60 commands in a minute.
    [Fact]
    public async Task ManyColoursWithoutMusicMode_StillEndOnTheLastOneAndAreUndone()
    {
        using var lamp = new YeelightSimulator { ["power"] = "off" };
        var provider = await StartAsync(lamp);
        for (var i = 0; i < 60; i++)
        {
            Paint(Rgb.Of((byte)(255 - i), (byte)(i * 4), 0));
            await Task.Delay(40, Cancel);
        }
        Paint(Rgb.Of(0, 0, 255));
        await Wait.UntilAsync(() => lamp["rgb"] == Blue && lamp["bright"] == "100");
        Assert.InRange(lamp.CommandsLeft, 30, 60);

        await provider.StopAsync(Cancel);
        await Wait.UntilAsync(() => lamp["power"] == "off");
        Assert.Equal(("2", "50"), (lamp["color_mode"], lamp["bright"]));
    }

    [Fact]
    public async Task ALampThatLosesItsPowerWhileItWaits_IsNoticedAtOnce()
    {
        using var lamp = new YeelightSimulator();
        await StartAsync(lamp);
        for (var i = 0; i < 20; i++)
        {
            Paint(Rgb.Of((byte)(255 - i), (byte)(i * 12), 0));
            await Task.Delay(40, Cancel);
        }

        var cut = System.Diagnostics.Stopwatch.StartNew();
        lamp.CutPower();
        await Wait.UntilAsync(() => Devices.Single().ConnectionState == DeviceConnectionState.Disconnected);
        Assert.InRange(cut.Elapsed.TotalSeconds, 0, 3);
    }

    // It would switch itself off.
    [Fact]
    public async Task ABlackLampInMusicMode_KeepsGettingCommands()
    {
        using var lamp = new YeelightSimulator();
        await StartAsync(lamp, ["set_music"], heartbeat: TimeSpan.FromMilliseconds(200));
        Paint(Rgb.Of(0, 0, 0));
        await Wait.UntilAsync(() => lamp["bright"] == "1");

        var before = lamp.Commands.Count(c => c == "set_bright");
        await Wait.UntilAsync(() => lamp.Commands.Count(c => c == "set_bright") >= before + 2);
        Assert.DoesNotContain("set_rgb", lamp.Commands);
    }

    [Fact]
    public async Task ManyColoursInMusicMode_AreAllSent()
    {
        using var lamp = new YeelightSimulator();
        await StartAsync(lamp, ["set_music"]);
        for (var i = 0; i < 40; i++)
        {
            Paint(Rgb.Of(255, (byte)(i * 6), 0));
            var expected = ((255 << 16) + (i * 6 << 8)).ToString();
            await Wait.UntilAsync(() => lamp["rgb"] == expected);
        }
        Assert.InRange(lamp.CommandsLeft, 57, 59);
    }

    [Fact]
    public async Task AFade_OnlyChangesTheBrightness()
    {
        using var lamp = new YeelightSimulator();
        await StartAsync(lamp, ["set_music"]);
        foreach (var (red, bright) in new[] { (255, "100"), (128, "50"), (0, "1") })
        {
            Paint(Rgb.Of((byte)red, 0, 0));
            await Wait.UntilAsync(() => lamp["rgb"] == Red && lamp["bright"] == bright);
        }

        Assert.Single(lamp.Commands, command => command == "set_rgb");
    }

    [Fact]
    public async Task AColouredLamp_GetsItsColourBack()
    {
        using var lamp = new YeelightSimulator { ["color_mode"] = "3", ["hue"] = "120", ["sat"] = "80" };
        var provider = await StartAsync(lamp);
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => lamp["color_mode"] == "1");

        await provider.StopAsync(Cancel);

        await Wait.UntilAsync(() => lamp["bright"] == "50");
        Assert.Equal(("3", "120", "80", "on"), (lamp["color_mode"], lamp["hue"], lamp["sat"], lamp["power"]));
    }

    [Fact]
    public async Task ASecondLight_IsPaintedAndPutBackByItself()
    {
        using var lamp = new YeelightSimulator { ["bg_power"] = "off", ["bg_lmode"] = "1", ["bg_rgb"] = "1234" };
        var provider = await StartAsync(lamp, ["bg_set_rgb"]);

        Paint(led => led.Id == YeelightDevice.BackgroundLight ? Rgb.Of(0, 0, 255) : Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => lamp["rgb"] == Red && lamp["bg_rgb"] == Blue);

        await provider.StopAsync(Cancel);
        await Wait.UntilAsync(() => lamp["bg_power"] == "off");
        Assert.Equal(("1", "1234", "2", "on"), (lamp["bg_lmode"], lamp["bg_rgb"], lamp["color_mode"], lamp["power"]));
    }

    [Fact]
    public async Task ALampThatLostItsPower_IsPaintedAgainAndStillPutBack()
    {
        using var lamp = new YeelightSimulator { ["color_mode"] = "1", ["rgb"] = "1234" };
        var provider = await StartAsync(lamp, ["set_music"]);
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => lamp["rgb"] == Red);

        lamp.CutPower();
        await Wait.UntilAsync(() => Devices.Single().ConnectionState == DeviceConnectionState.Disconnected);
        // RGB.NET searches once after a second. This is longer.
        await Task.Delay(1500, Cancel);
        lamp.ReturnPower();

        await Wait.UntilAsync(() => Devices.Single().ConnectionState == DeviceConnectionState.Connected);
        Paint(Rgb.Of(0, 0, 255));
        await Wait.UntilAsync(() => lamp["rgb"] == Blue);

        await provider.StopAsync(Cancel);
        await Wait.UntilAsync(() => lamp["rgb"] == "1234");
    }

    [Fact]
    public async Task ALampThatIsOffAtTheStart_IsFoundLater()
    {
        using var lamp = new YeelightSimulator();
        lamp.CutPower();
        await StartAsync(lamp);
        Assert.Empty(Devices);

        lamp.ReturnPower();

        await Wait.UntilAsync(() => Devices.Count == 1);
    }

    [Fact]
    public async Task ALampTurnedOffInMappings_IsOnlyRead()
    {
        TurnOffInMappings("Sleeping lamp");
        using var lamp = new YeelightSimulator { ["power"] = "off" };
        await StartAsync(lamp, label: "Sleeping lamp", id: "0x2");

        Paint(Rgb.Of(255, 0, 0));
        await Task.Delay(300, Cancel);

        Assert.Equal(["get_prop"], lamp.Commands);
    }

    [Fact]
    public async Task TurningALampOffAndOn_PutsItBackAndPaintsItAgain()
    {
        using var lamp = new YeelightSimulator { ["power"] = "off" };
        await StartAsync(lamp);
        var device = Assert.IsType<YeelightDevice>(Assert.Single(Devices));
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => lamp["rgb"] == Red);

        await TurnOffAsync(device);
        await Wait.UntilAsync(() => lamp["power"] == "off");
        Assert.Equal("2", lamp["color_mode"]);

        await TurnOnAsync(device);
        await Wait.UntilAsync(() => lamp["power"] == "on" && lamp["color_mode"] == "1" && lamp["bright"] == "100");
    }

    [Fact]
    public async Task AColourChosenWhileTheLampIsOffInMappings_IsKept()
    {
        using var lamp = new YeelightSimulator();
        var provider = await StartAsync(lamp);
        var device = Assert.IsType<YeelightDevice>(Assert.Single(Devices));
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => lamp["rgb"] == Red);
        await TurnOffAsync(device);
        await Wait.UntilAsync(() => lamp["color_mode"] == "2");

        (lamp["color_mode"], lamp["rgb"]) = ("1", "1234");
        await provider.StopAsync(Cancel);

        Assert.Equal(("1", "1234"), (lamp["color_mode"], lamp["rgb"]));
    }

    // The restore runs in the background, so a quick second click can overtake it.
    [Fact]
    public async Task RestoreAfterTurningOnAgain_DoesNothing()
    {
        using var lamp = new YeelightSimulator();
        await StartAsync(lamp);
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => lamp["rgb"] == Red && lamp["bright"] == "100");

        await ((YeelightDevice)Devices.Single()).RestoreAsync();
        await Task.Delay(200, Cancel);

        Assert.Equal(("1", "100"), (lamp["color_mode"], lamp["bright"]));
    }

    // Both run in the background, so two quick clicks overlap.
    [Fact]
    public async Task TurningALampOffAndRightBackOn_LeavesItPainted()
    {
        using var lamp = new YeelightSimulator { ["power"] = "off" };
        await StartAsync(lamp);
        var device = Assert.IsType<YeelightDevice>(Assert.Single(Devices));
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => lamp["rgb"] == Red);

        await TurnOffAndRightBackOnAsync(device);
        NextFrame();

        await Wait.UntilAsync(() => lamp["power"] == "on" && lamp["color_mode"] == "1" && lamp["bright"] == "100");
        await Task.Delay(300, Cancel);
        Assert.Equal(("on", "1", Red), (lamp["power"], lamp["color_mode"], lamp["rgb"]));
    }

    [Fact]
    public async Task AStrangerThatConnectsFirst_DoesNotGetTheColours()
    {
        using var lamp = new YeelightSimulator { HasStranger = true };
        await StartAsync(lamp, ["set_music"]);

        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => lamp["rgb"] == Red);

        Assert.Equal(1, lamp.MusicConnections);
        await Wait.UntilAsync(() => lamp.WasStrangerRefused);
    }

    [Theory]
    [InlineData("yeelight://192.168.1.42:55443", 55443)]
    [InlineData("yeelight://192.168.1.42:99999", null)]
    [InlineData("yeelight://192.168.1.42:-1", null)]
    public void AReplyWithABadPort_DoesNotEndTheSearch(string location, int? port)
    {
        var bulb = YeelightDiscovery.ParseResponse(Encoding.UTF8.GetBytes($"HTTP/1.1 200 OK\r\nLocation: {location}\r\nid: 0x1\r\n\r\n"));

        Assert.Equal(port, bulb.Endpoint?.Port);
    }

    // After a power cut it can say what it shows, but that is not what the user had.
    [Fact]
    public async Task ALampThatDoesNotSayWhatItShows_IsAskedOnlyOnce()
    {
        using var lamp = new YeelightSimulator { IsMute = true };
        await StartAsync(lamp);
        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => lamp["rgb"] == Red);

        lamp.CutPower();
        await Wait.UntilAsync(() => Devices.SingleOrDefault()?.ConnectionState == DeviceConnectionState.Disconnected);
        lamp.ReturnPower();
        await Wait.UntilAsync(() => Devices.SingleOrDefault()?.ConnectionState == DeviceConnectionState.Connected);

        Assert.Single(lamp.Commands, command => command == "get_prop");
    }

    [Fact]
    public async Task ALampThatDoesNotSayWhatItShows_IsStillPainted()
    {
        using var lamp = new YeelightSimulator { IsMute = true };
        var provider = await StartAsync(lamp);

        Paint(Rgb.Of(255, 0, 0));
        await Wait.UntilAsync(() => lamp["rgb"] == Red);

        await provider.StopAsync(Cancel);
        Assert.Equal(Red, lamp["rgb"]);
    }

    private async Task<Provider> StartAsync(YeelightSimulator lamp, string[]? support = null, string label = "Lamp", string id = "0x1", TimeSpan? heartbeat = null)
    {
        var provider = new Provider(heartbeat ?? TimeSpan.FromSeconds(60)) { ClientDefinitions = { new YeelightClientDefinition(id, label, lamp.Endpoint, "color", support: support) } };
        await StartAsync(provider);
        return provider;
    }

    private sealed class Provider(TimeSpan heartbeat) : YeelightRGBDeviceProvider
    {
        protected override TimeSpan Heartbeat => heartbeat;

        protected override TimeSpan SearchInterval => TimeSpan.FromMilliseconds(50);

        // The real search would find the lights of whoever runs the tests.
        protected override Task RefreshEndpointsAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
