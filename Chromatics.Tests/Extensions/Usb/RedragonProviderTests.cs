using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Devices.Redragon;
using RGB.NET.Core;

namespace Chromatics.Tests.Extensions.Usb;

[Collection("MappingLayers")]
public class RedragonProviderTests : ProviderTest
{
    private readonly FakeUsbBus _usb = new();
    private readonly RedragonSimulator _mouse = new();

    private async Task<RedragonRGBDeviceProvider> StartAsync(params FakeUsbDevice[] devices)
    {
        _usb.Plug(devices);
        var provider = new RedragonRGBDeviceProvider(_usb);
        await StartAsync((IRGBDeviceProvider)provider);
        return provider;
    }

    private async Task PaintAsync(byte r, byte g, byte b)
    {
        Paint(Rgb.Of(r, g, b));
        await Wait.UntilAsync(() => _mouse.Shown == (r, g, b));
    }

    [Theory]
    [InlineData(200, 10, 20)]
    [InlineData(0, 0, 0)]
    public async Task ShowsTheColourInsteadOfItsOwnEffect(byte r, byte g, byte b)
    {
        var provider = await StartAsync(_mouse);
        await PaintAsync(r, g, b);

        await provider.StopAsync(Cancel);
        Assert.Equal(0, _mouse.OpenNow);
    }

    [Fact]
    public async Task InterfaceWithLongerReports_GetsFullOnes()
    {
        var mouse = new RedragonSimulator { ReportLength = 64 };
        await StartAsync(mouse);
        Paint(Rgb.Of(200, 0, 0));
        await Wait.UntilAsync(() => mouse.Shown == (200, 0, 0));
    }

    // The light dips on every apply.
    [Fact]
    public async Task ColourThatStays_IsSentOnce()
    {
        await StartAsync(_mouse);
        await PaintAsync(200, 0, 0);
        var applies = _mouse.Applies;
        for (var i = 0; i < 5; i++)
        {
            Paint(Rgb.Of(200, 0, 0));
            await Task.Delay(80, Cancel);
        }
        Assert.Equal(applies, _mouse.Applies);
    }

    [Theory]
    [InlineData(0)] // while it is taken over
    [InlineData(5)] // the apply after the first colour
    public async Task ReportThatFails_IsSentAgain(int reportsBefore)
    {
        lock (_mouse.WriteErrors)
        {
            for (var i = 0; i < reportsBefore; i++) _mouse.WriteErrors.Enqueue(null);
            _mouse.WriteErrors.Enqueue(new TimeoutException("busy"));
        }
        await StartAsync(_mouse);
        await PaintAsync(200, 0, 0);
        Assert.Equal(1, _mouse.Opens);
    }

    [Fact]
    public async Task LostConnection_IsOpenedAgain()
    {
        await StartAsync(_mouse);
        await PaintAsync(0, 0, 50);

        lock (_mouse.WriteErrors) _mouse.WriteErrors.Enqueue(new IOException("lost"));
        Paint(Rgb.Of(200, 0, 0));
        await Wait.UntilAsync(() => Devices[0].ConnectionState == DeviceConnectionState.Disconnected);

        await Wait.UntilAsync(() => Devices is [{ ConnectionState: DeviceConnectionState.Connected }]);
        await PaintAsync(200, 0, 0);
        Assert.Equal(1, _mouse.OpenNow);
    }

    [Fact]
    public async Task BlockedMouse_IsPickedUpOnceTheOtherAppCloses()
    {
        _mouse.IsBlocked = true;
        await StartAsync(_mouse);
        Assert.Empty(Devices);

        _mouse.IsBlocked = false;
        await Wait.UntilAsync(() => Devices.Count == 1);
    }

    [Fact]
    public async Task TurnedOffInMappings_IsLeftAloneUntilItIsTurnedOn()
    {
        await StartAsync(_mouse);
        await PaintAsync(200, 0, 0);
        var device = (RedragonDevice)Devices[0];

        await TurnOffAsync(device);
        var applies = _mouse.Applies;
        Paint(Rgb.Of(0, 200, 0));
        await Task.Delay(200, Cancel);
        Assert.Equal(applies, _mouse.Applies);

        Paint(Rgb.Of(200, 0, 0));
        await TurnOnAsync(device);
        await Wait.UntilAsync(() => _mouse.Applies == applies + 3);
    }

    [Fact]
    public async Task TurnedOffInMappings_IsLeftAloneFromTheStart()
    {
        TurnOffInMappings("Cobra Mouse");
        await StartAsync(_mouse);
        Paint(Rgb.Of(200, 0, 0));
        await Task.Delay(200, Cancel);
        Assert.Equal(0, _mouse.Applies);
    }

    [Fact]
    public async Task Replugged_ComesBackPaintedUnderTheSameId()
    {
        await StartAsync(_mouse);
        await PaintAsync(200, 0, 0);
        var id = Devices[0].Id;

        _usb.Unplug(_mouse);
        await Wait.UntilAsync(() => Devices.All(d => d.ConnectionState == DeviceConnectionState.Disconnected));
        var again = new RedragonSimulator(@"\\?\hid#vid_04d9&pid_fc30&mi_02&col03#8&5e6f7a8b&0&0002#{hid}");
        _usb.Plug(again);

        await Wait.UntilAsync(() => Devices is [{ ConnectionState: DeviceConnectionState.Connected }]);
        Assert.Equal(id, Devices[0].Id);
        Paint(Rgb.Of(200, 0, 0));
        await Wait.UntilAsync(() => again.Shown == (200, 0, 0));
    }

    [Fact]
    public async Task InterfaceThatDoesNotSayWhatItIsFor_IsOnlyUsedOnceItDoes()
    {
        _mouse.IsUnreadable = true;
        await StartAsync(_mouse);
        Assert.Equal(0, _mouse.Opens);

        _mouse.IsUnreadable = false;
        await Wait.UntilAsync(() => Devices.Count == 1);
    }

    [Fact]
    public async Task InterfaceThatNeverSaysWhatItIsFor_IsNotAskedForever()
    {
        _mouse.IsUnreadable = true;
        await StartAsync(_mouse);

        await Wait.UntilAsync(() => _mouse.Reads >= 11);
        await Task.Delay(_usb.RetryInterval * 3, Cancel);
        Assert.Equal(11, _mouse.Reads);

        // A change on the bus is worth another look.
        _mouse.IsUnreadable = false;
        _usb.Plug();
        await Wait.UntilAsync(() => Devices.Count == 1);
    }

    // Commands for a mouse can break other hardware with the same vendor id.
    [Fact]
    public async Task OnlyTheLightingInterfaceOfKnownMice_IsOpened()
    {
        FakeUsbDevice[] others =
        [
            new RedragonSimulator(@"\\?\hid#vid_04d9&pid_fc30&mi_01&col03#8&1a2b3c4d&0&0002#{hid}"),
            new RedragonSimulator(@"\\?\hid#vid_04d9&pid_fc30&mi_02&col01#8&1a2b3c4d&0&0000#{hid}") { UsagePage = 0x01 },
            new RedragonSimulator(@"\\?\hid#vid_04d9&pid_fc30&mi_02&col04#8&1a2b3c4d&0&0003#{hid}") { ReportLength = 8 },
            new RedragonSimulator(@"\\?\hid#vid_04d9&pid_0001&mi_02&col03#8&1a2b3c4d&0&0002#{hid}", 0x0001, "Headset"),
        ];
        await StartAsync([.. others, _mouse]);

        Assert.Single(Devices);
        Assert.Equal(1, _mouse.Opens);
        Assert.All(others, other => Assert.Equal(0, other.Opens));
    }
}
