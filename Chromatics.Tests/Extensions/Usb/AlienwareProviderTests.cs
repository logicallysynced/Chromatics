using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Devices.Alienware;
using Chromatics.Extensions.RGB.NET.Devices.Alienware.Protocol;
using RGB.NET.Core;

namespace Chromatics.Tests.Extensions.Usb;

[Collection("MappingLayers")]
public class AlienwareProviderTests : ProviderTest
{
    private readonly FakeUsbBus _usb = new();
    private readonly List<AlienwareClientDefinition> _saved = [];

    private static AlienwareSimulator Create(string kind, string port = "a") => kind switch
    {
        "zones" => new AlienwareZones($"{kind} {port}"),
        "notebook" => new AlienwareNotebookKeys($"{kind} {port}"),
        _ => new AlienwareDeskKeys($"{kind} {port}"),
    };

    /// <summary>Saves the device the way Chromatics does when the user turns Alienware on.</summary>
    private void Save(FakeUsbDevice device, string? path = null)
    {
        var (api, lights, length) = device.VendorID switch
        {
            0x187C => (AlienwareApiVersion.ZoneV4, 16, 34),
            0x0D62 => (AlienwareApiVersion.PerKeyV5, 100, 65),
            _ => (AlienwareApiVersion.PerKeyV8, 105, 65),
        };
        _saved.Add(new AlienwareClientDefinition(device.VendorID, device.ProductID, "Alienware", device.GetProductName(), api, lights, length, path ?? device.DevicePath));
    }

    private async Task<AlienwareRGBDeviceProvider> StartAsync(params FakeUsbDevice[] devices)
    {
        _usb.Plug(devices);
        var provider = new AlienwareRGBDeviceProvider(_usb);
        provider.ClientDefinitions.AddRange(_saved);
        await StartAsync((IRGBDeviceProvider)provider);
        return provider;
    }

    private async Task<AlienwareSimulator> StartAsync(string kind)
    {
        var device = Create(kind);
        Save(device);
        await StartAsync(device);
        return device;
    }

    private async Task PaintAsync(AlienwareSimulator device, byte r, byte g, byte b)
    {
        Paint(Rgb.Of(r, g, b));
        await Wait.UntilAsync(() => device.Shows(r, g, b));
    }

    [Theory]
    [InlineData("zones")]
    [InlineData("notebook")]
    [InlineData("desk")]
    public async Task LightsEachLight(string kind)
    {
        var device = await StartAsync(kind);
        var leds = Devices[0].Leds.ToList();
        Paint(led => Rgb.Of((byte)leds.IndexOf(led), 1, 2));

        await Wait.UntilAsync(() => device.Shown.Index().All(light => light.Item == ((byte)light.Index, 1, 2)));
    }

    // They still show what another app painted.
    [Theory]
    [InlineData("zones")]
    [InlineData("notebook")]
    [InlineData("desk")]
    public async Task LightsThatStartBlackAreSentToo(string kind) => await PaintAsync(await StartAsync(kind), 0, 0, 0);

    [Theory]
    [InlineData("zones")]
    [InlineData("notebook")]
    [InlineData("desk")]
    public async Task ReportThatFails_IsSentAgain(string kind)
    {
        var device = await StartAsync(kind);
        await PaintAsync(device, 0, 0, 50);

        lock (device.WriteErrors)
        {
            device.WriteErrors.Enqueue(null); // the first report arrives
            device.WriteErrors.Enqueue(new TimeoutException("busy"));
        }
        await PaintAsync(device, 200, 0, 0);
        Assert.Equal(1, device.Opens);
    }

    [Fact]
    public async Task ColoursThatStay_AreSentOnce()
    {
        var device = await StartAsync("zones");
        await PaintAsync(device, 200, 0, 0);
        for (var i = 0; i < 5; i++)
        {
            Paint(Rgb.Of(200, 0, 0));
            await Task.Delay(50, Cancel);
        }
        Assert.Equal(1, device.Frames);
    }

    // The firmware drops commands when it gets too many.
    [Theory]
    [InlineData("zones")]
    [InlineData("notebook")]
    [InlineData("desk")]
    public async Task OnlyLightsThatChanged_AreSent(string kind)
    {
        var device = await StartAsync(kind);
        await PaintAsync(device, 200, 0, 0);
        var before = device.LightsSent;

        var first = Devices[0].Leds.First();
        Paint(led => led == first ? Rgb.Of(0, 200, 0) : Rgb.Of(200, 0, 0));
        await Wait.UntilAsync(() => device.Shown[0] == (0, 200, 0));

        Assert.Equal(before + 1, device.LightsSent);
    }

    [Fact]
    public async Task TurnedOffInMappings_IsPaintedInFullOnceItIsTurnedOn()
    {
        var device = await StartAsync("desk");
        await PaintAsync(device, 200, 0, 0);
        var keyboard = (AlienwareDevice)Devices[0];

        await TurnOffAsync(keyboard);
        Array.Fill(device.Shown, ((byte)7, (byte)7, (byte)7)); // Command Center painted it
        Paint(Rgb.Of(0, 200, 0));
        await Task.Delay(150, Cancel);
        Assert.True(device.Shows(7, 7, 7));

        Paint(Rgb.Of(200, 0, 0));
        await TurnOnAsync(keyboard);
        await Wait.UntilAsync(() => device.Shows(200, 0, 0));
    }

    [Fact]
    public async Task TurnedOffInMappings_IsLeftAloneFromTheStart()
    {
        TurnOffInMappings("Desk Keys");
        var device = await StartAsync("desk");
        Paint(Rgb.Of(200, 0, 0));
        await Task.Delay(150, Cancel);
        Assert.Equal(0, device.Frames);
    }

    [Theory]
    [InlineData("zones")]
    [InlineData("notebook")]
    [InlineData("desk")]
    public async Task Replugged_ComesBackPaintedUnderTheSameId(string kind)
    {
        var device = await StartAsync(kind);
        await PaintAsync(device, 200, 0, 0);
        var id = Devices[0].Id;

        _usb.Unplug(device);
        await Wait.UntilAsync(() => Devices.All(d => d.ConnectionState == DeviceConnectionState.Disconnected));
        var again = Create(kind, "b");
        _usb.Plug(again);

        await Wait.UntilAsync(() => Devices is [{ ConnectionState: DeviceConnectionState.Connected }]);
        Assert.Equal(id, Devices[0].Id);
        await PaintAsync(again, 200, 0, 0);
        Assert.Equal(0, device.OpenNow);
    }

    // Darfon and Chicony also make ordinary keyboards.
    [Fact]
    public async Task OtherInterfacesOfTheKeyboard_AreNotPainted()
    {
        var typing = new AlienwareDeskKeys("typing", 8);
        var lights = new AlienwareDeskKeys("lights");
        Save(typing);
        Save(lights);
        await StartAsync(typing, lights);
        await PaintAsync(lights, 200, 0, 0);

        Assert.Single(Devices);
        Assert.Equal(0, typing.Frames);

        // Older builds opened both and numbered them, and layers are saved under that number.
        Assert.Equal("Desk Keys1", ((AlienwareDevice)Devices[0]).DeviceInfo.IdentityName);
    }

    // It is only opened to see whether it counts, and that can disturb other apps.
    [Fact]
    public async Task SearchingAgain_LeavesOtherInterfacesAlone()
    {
        var typing = new AlienwareDeskKeys("typing", 8);
        var lights = new AlienwareDeskKeys("lights");
        var late = new AlienwareZones();
        Save(typing);
        Save(lights);
        Save(late);
        await StartAsync(typing, lights);

        _usb.Plug(late);
        await Wait.UntilAsync(() => Devices.Count == 2);

        Assert.Equal((1, 1), (typing.Opens, lights.Opens));
    }

    [Fact]
    public async Task OlderAlienFx_IsNotUsedButKeepsItsNumber()
    {
        var old = new AlienwareZones("old", reportLength: 12);
        var current = new AlienwareZones("current");
        Save(old);
        Save(current);
        await StartAsync(old, current);

        Assert.Equal("AW-ELC1", ((AlienwareDevice)Assert.Single(Devices)).DeviceInfo.IdentityName);
        Assert.Equal(0, old.Opens);
    }

    [Fact]
    public async Task BlockedDevice_IsPickedUpOnceTheOtherAppCloses()
    {
        var device = new AlienwareZones { IsBlocked = true };
        Save(device);
        await StartAsync(device);
        Assert.Empty(Devices);

        device.IsBlocked = false;
        _usb.Plug();
        await Wait.UntilAsync(() => Devices.Count == 1);
    }
}
