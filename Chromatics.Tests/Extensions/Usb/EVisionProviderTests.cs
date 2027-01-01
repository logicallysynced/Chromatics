using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Devices.EVision;
using RGB.NET.Core;

namespace Chromatics.Tests.Extensions.Usb;

[Collection("MappingLayers")]
public class EVisionProviderTests : ProviderTest
{
    private readonly FakeUsbBus _usb = new();
    private readonly EVisionSimulator _keyboard = new();

    private async Task<EVisionRGBDeviceProvider> StartAsync(params FakeUsbDevice[] devices)
    {
        _usb.Plug(devices);
        var provider = new EVisionRGBDeviceProvider(_usb);
        await StartAsync((IRGBDeviceProvider)provider);
        return provider;
    }

    [Fact]
    public async Task LightsEachKey()
    {
        var provider = await StartAsync(_keyboard);
        Paint(led => Rgb.Of((byte)((LedId)led.Id - LedId.Custom1), 1, 2));

        await Wait.UntilAsync(() => Devices[0].Leds.All(led => _keyboard.Flash.AsSpan(((LedId)led.Id - LedId.Custom1) * 3, 3)
            .SequenceEqual(new byte[] { (byte)((LedId)led.Id - LedId.Custom1), 1, 2 })));

        await provider.StopAsync(Cancel);
        Assert.Equal(0, _keyboard.OpenNow);
    }

    // The flash still has the colours from the last time Chromatics ran.
    [Fact]
    public async Task KeysThatStartBlackAreSentToo()
    {
        await StartAsync(_keyboard);
        Paint(Rgb.Of(0, 0, 0));
        await Wait.UntilAsync(() => _keyboard.Shows(0, 0, 0));
    }

    // Each write wears the keyboard out a little.
    [Fact]
    public async Task ColourThatStays_IsWrittenOnce()
    {
        await StartAsync(_keyboard);
        for (var i = 0; i < 5; i++)
        {
            Paint(Rgb.Of(0, 0, 0));
            await Task.Delay(120, Cancel);
        }
        Assert.Equal(1, _keyboard.FlashWrites);
    }

    [Fact]
    public async Task TurnedOffInMappings_IsPaintedInFullOnceItIsTurnedOn()
    {
        await StartAsync(_keyboard);
        Paint(Rgb.Of(0, 0, 0));
        await Wait.UntilAsync(() => _keyboard.Shows(0, 0, 0));
        var device = (EVisionDevice)Devices[0];

        await TurnOffAsync(device);
        Paint(Rgb.Of(0, 200, 0));
        await Task.Delay(250, Cancel);
        Assert.Equal(1, _keyboard.FlashWrites);

        _keyboard.Flash.AsSpan().Fill(77); // the user picked an effect on the keyboard
        Paint(Rgb.Of(0, 0, 0));
        await TurnOnAsync(device);
        await Wait.UntilAsync(() => _keyboard.Shows(0, 0, 0));
    }

    [Fact]
    public async Task TurnedOffInMappings_IsLeftAloneFromTheStart()
    {
        TurnOffInMappings("Sonix Board");
        var provider = await StartAsync(_keyboard);
        Paint(Rgb.Of(200, 0, 0));
        await Task.Delay(250, Cancel);
        await provider.StopAsync(Cancel);

        Assert.Equal(0, _keyboard.FlashWrites);
    }

    [Fact]
    public async Task ClosingInTheMiddleOfAFrame_FinishesIt()
    {
        using var isReached = new ManualResetEventSlim();
        _keyboard.InTheMiddle = () =>
        {
            isReached.Set();
            Thread.Sleep(300);
        };
        var provider = await StartAsync(_keyboard);
        Paint(Rgb.Of(200, 0, 0));
        await Task.Run(() => isReached.Wait(Cancel), Cancel);

        await provider.StopAsync(Cancel);

        Assert.False(_keyboard.IsHalfWritten);
        Assert.Equal(1, _keyboard.FlashWrites);
        Assert.Equal(0, _keyboard.OpenNow);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FrameThatFails_IsSentAgainOnANewConnection(bool isUnanswered)
    {
        await StartAsync(_keyboard);
        Paint(Rgb.Of(0, 0, 50));
        await Wait.UntilAsync(() => _keyboard.Shows(0, 0, 50));

        if (isUnanswered) _keyboard.Unanswered = 1;
        else lock (_keyboard.WriteErrors) _keyboard.WriteErrors.Enqueue(new IOException("lost"));
        Paint(Rgb.Of(200, 0, 0));
        await Wait.UntilAsync(() => Devices[0].ConnectionState == DeviceConnectionState.Disconnected);

        _usb.Plug(); // Windows reports a change
        await Wait.UntilAsync(() => Devices is [{ ConnectionState: DeviceConnectionState.Connected }]);
        Paint(Rgb.Of(200, 0, 0));
        await Wait.UntilAsync(() => _keyboard.Shows(200, 0, 0));
        Assert.Equal(1, _keyboard.OpenNow);
    }

    [Fact]
    public async Task Replugged_ComesBackPaintedUnderTheSameId()
    {
        await StartAsync(_keyboard);
        Paint(Rgb.Of(200, 0, 0));
        await Wait.UntilAsync(() => _keyboard.Shows(200, 0, 0));
        var id = Devices[0].Id;

        _usb.Unplug(_keyboard);
        await Wait.UntilAsync(() => Devices.All(d => d.ConnectionState == DeviceConnectionState.Disconnected));
        var again = new EVisionSimulator(@"\\?\hid#vid_0c45&pid_652f&mi_01&col05#8&5e6f7a8b&0&0004#{hid}");
        _usb.Plug(again);

        await Wait.UntilAsync(() => Devices is [{ ConnectionState: DeviceConnectionState.Connected }]);
        Assert.Equal(id, Devices[0].Id);
        Paint(Rgb.Of(200, 0, 0));
        await Wait.UntilAsync(() => again.Shows(200, 0, 0));
    }

    // Windows splits the keyboard into one device for typing and several for the rest.
    [Fact]
    public async Task OnlyTheLightingInterfaceOfKnownKeyboards_IsOpened()
    {
        FakeUsbDevice[] others =
        [
            new EVisionSimulator(@"\\?\hid#vid_0c45&pid_652f&mi_00#8&1a2b3c4d&0&0000#{hid}"),
            new EVisionSimulator(@"\\?\hid#vid_0c45&pid_652f&mi_01&col01#8&1a2b3c4d&0&0000#{hid}") { UsagePage = 0x0C },
            new EVisionSimulator(@"\\?\hid#vid_0c45&pid_652f&mi_01&col04#8&1a2b3c4d&0&0003#{hid}") { ReportLength = 8 },
            new EVisionSimulator(@"\\?\hid#vid_0c45&pid_0001&mi_01&col05#8&1a2b3c4d&0&0004#{hid}", 0x0001, "Webcam"),
        ];
        await StartAsync([.. others, _keyboard]);

        Assert.Single(Devices);
        Assert.Equal(1, _keyboard.Opens);
        Assert.All(others, other => Assert.Equal(0, other.Opens));
    }

    [Fact]
    public async Task TwoOfTheSameKeyboard_AreBothUsed()
    {
        var second = new EVisionSimulator(@"\\?\hid#vid_0c45&pid_652f&mi_01&col05#8&5e6f7a8b&0&0004#{hid}");
        await StartAsync(_keyboard, second);
        Paint(Rgb.Of(200, 0, 0));
        await Wait.UntilAsync(() => _keyboard.Shows(200, 0, 0) && second.Shows(200, 0, 0));
    }

    [Fact]
    public async Task BlockedKeyboard_IsPickedUpOnceTheOtherAppCloses()
    {
        _keyboard.IsBlocked = true;
        await StartAsync(_keyboard);
        Assert.Empty(Devices);

        _keyboard.IsBlocked = false;
        _usb.Plug();
        await Wait.UntilAsync(() => Devices.Count == 1);
    }
}
