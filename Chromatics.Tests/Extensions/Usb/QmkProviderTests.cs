using System.Collections.Concurrent;
using Chromatics.Core;
using Chromatics.Models;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Devices.QmkRawHid;
using RGB.NET.Core;

namespace Chromatics.Tests.Extensions.Usb;

[Collection("MappingLayers")]
public class QmkProviderTests : ProviderTest
{
    // Esc, A, and a light without a key. The rest fills a second packet of 20.
    private static readonly (byte X, byte Y, byte Keycode)[] _keys =
        [(0, 0, 0x29), (20, 40, 0x04), (224, 64, 0xB0), .. Enumerable.Range(0, 22).Select(i => ((byte)(i * 8), (byte)30, (byte)(0x1E + i)))];

    private readonly FakeUsbBus _usb = new();
    private readonly ViaSimulator _via = new();
    private readonly OpenRgbQmkSimulator _perKey = new(keys: _keys);

    private static (byte, byte, byte) Red => (200, 0, 0);

    private async Task<QmkRawHidRGBDeviceProvider> StartAsync(params QmkSimulator[] keyboards)
    {
        _usb.Plug(keyboards);
        var provider = new QmkRawHidRGBDeviceProvider(_usb);
        foreach (var keyboard in new QmkSimulator[] { _via, _perKey })
            provider.AdoptedDevices.Add(new QmkRawHidAdoptedDeviceFilter(keyboard.VendorID, keyboard.ProductID, "maker", keyboard.GetProductName().ToUpperInvariant()));
        await StartAsync((IRGBDeviceProvider)provider);
        return provider;
    }

    private Led Key(LedId id) => Devices[0].Leds.Single(led => led.Id.Equals(id));

    private Task PaintedAsync() => Wait.UntilAsync(() => _perKey.Shown?.All(color => color == Red) == true);

    [Fact]
    public async Task Via_ShowsOneColourAndGetsItsEffectBack()
    {
        var before = _via.Lighting;
        var provider = await StartAsync(_via);

        Assert.Equal([LedId.Custom1], Devices[0].Leds.Select(led => led.Id));
        Paint(Rgb.Of(0, 255, 0));
        await Wait.UntilAsync(() => _via.Lighting == (1, 90, 85, 255, 255));

        await provider.StopAsync(Cancel);
        Assert.Equal(before, _via.Lighting);
        Assert.Equal(0, _via.OpenNow);
    }

    [Fact]
    public async Task Via_FadesAllTheWayToBlack()
    {
        await StartAsync(_via);
        foreach (var level in new byte[] { 40, 12, 3, 0 })
        {
            Paint(Rgb.Of(level, level, level));
            await Wait.UntilAsync(() => _via.Val == level);
        }
    }

    [Fact]
    public async Task Via_LightingThatWasOffGoesOffAgain()
    {
        _via.Mode = 0;
        var provider = await StartAsync(_via);
        Paint(Rgb.Of(0, 255, 0));
        await Wait.UntilAsync(() => _via.Mode == 1 && _via.Val == 255);

        await provider.StopAsync(Cancel);

        Assert.Equal(0, _via.Mode);
        _via.Mode = 7;
        Assert.Equal((7, 90, 30, 200, 120), _via.Lighting);
    }

    // The answers to the paint commands are still waiting when the app asks again.
    [Fact]
    public async Task Via_TurnedOffAndOn_ReadsTheEffectTheUserChoseMeanwhile()
    {
        var provider = await StartAsync(_via);
        for (byte i = 1; i <= 20; i++)
        {
            Paint(Rgb.Of(i * 10, 0, 0));
            await Wait.UntilAsync(() => _via.Val == i * 10);
        }
        var device = (QmkRawHidDevice)Devices[0];

        await TurnOffAsync(device);
        Assert.Equal(7, _via.Mode);
        _via.Mode = 12;
        await TurnOnAsync(device);
        await Wait.UntilAsync(() => _via.Mode == 1);

        await provider.StopAsync(Cancel);
        Assert.Equal(12, _via.Mode);
    }

    [Fact]
    public async Task Via_WithoutLightingCommandsStillPaints()
    {
        var plain = new ViaSimulator { HasMatrix = false };
        await StartAsync(plain);
        Paint(Rgb.Of(0, 255, 0));
        await Wait.UntilAsync(() => plain.Commands.Count(command => command == 0x07) == 3);
    }

    [Fact]
    public async Task PerKey_LightsEachKeyAndGetsItsEffectBack()
    {
        var before = _perKey.Lighting;
        var provider = await StartAsync(_perKey);

        Assert.Equal(_keys.Length, Devices[0].Leds.Count());
        Assert.Equal(LedId.Custom3, Devices[0].Leds.ElementAt(2).Id);
        var (esc, a) = (Key(LedId.Keyboard_Escape), Key(LedId.Keyboard_A));
        Paint(led => led == esc ? Rgb.Of(1, 2, 3) : led == a ? Rgb.Of(4, 5, 6) : Rgb.Of(200, 0, 0));

        await Wait.UntilAsync(() => _perKey.Shown is [(1, 2, 3), (4, 5, 6), .. var rest] && rest.All(color => color == Red));

        await provider.StopAsync(Cancel);
        Assert.Equal(before, _perKey.Lighting);
        Assert.Equal(0, _perKey.OpenNow);
    }

    // The firmware still has the colours from the last time Chromatics ran.
    [Fact]
    public async Task PerKey_KeysThatStartBlackAreSentToo()
    {
        await StartAsync(_perKey);
        Paint(Rgb.Of(0, 0, 0));
        await Wait.UntilAsync(() => _perKey.Shown?.All(color => color == (0, 0, 0)) == true);
    }

    [Fact]
    public async Task PerKey_TurnedOffInMappings_GetsItsEffectBackUntilItIsTurnedOn()
    {
        var before = _perKey.Lighting;
        await StartAsync(_perKey);
        Paint(Rgb.Of(200, 0, 0));
        await PaintedAsync();
        var device = (QmkRawHidDevice)Devices[0];

        await TurnOffAsync(device);
        Assert.Equal(before, _perKey.Lighting);
        Paint(Rgb.Of(0, 200, 0));
        await Task.Delay(100, Cancel);
        Assert.Null(_perKey.Shown);

        Paint(Rgb.Of(200, 0, 0));
        await TurnOnAsync(device);
        await PaintedAsync();
    }

    // The restore runs in the background, so a quick second click can overtake it.
    [Fact]
    public async Task RestoreAfterTurningOnAgain_DoesNothing()
    {
        await StartAsync(_perKey);
        Paint(Rgb.Of(200, 0, 0));
        await PaintedAsync();

        await ((QmkRawHidDevice)Devices[0]).RestoreAsync();

        Assert.NotNull(_perKey.Shown);
    }

    [Fact]
    public async Task TurnedOffInMappings_IsLeftAloneFromTheStart()
    {
        TurnOffInMappings("Key Board");
        var before = _perKey.Lighting;
        var provider = await StartAsync(_perKey);
        Paint(Rgb.Of(200, 0, 0));
        await Task.Delay(100, Cancel);
        await provider.StopAsync(Cancel);

        Assert.Equal(before, _perKey.Lighting);
        Assert.DoesNotContain((byte)0x07, _perKey.Commands);
    }

    [Fact]
    public async Task PacketThatFails_IsSentAgain()
    {
        await StartAsync(_perKey);
        Paint(Rgb.Of(0, 0, 50));
        await Wait.UntilAsync(() => _perKey.Shown?.All(color => color == (0, 0, 50)) == true);

        lock (_perKey.WriteErrors) _perKey.WriteErrors.Enqueue(new TimeoutException("busy"));
        Paint(Rgb.Of(200, 0, 0));

        await PaintedAsync();
        Assert.Equal(2, _perKey.Opens);
    }

    [Fact]
    public async Task Replugged_ComesBackPaintedUnderTheSameId()
    {
        await StartAsync(_perKey);
        Paint(Rgb.Of(200, 0, 0));
        await PaintedAsync();
        var id = Devices[0].Id;

        _usb.Unplug(_perKey);
        await Wait.UntilAsync(() => Devices.All(d => d.ConnectionState == DeviceConnectionState.Disconnected));
        var again = new OpenRgbQmkSimulator("another port", 0x2222, _keys);
        _usb.Plug(again);

        await Wait.UntilAsync(() => Devices is [{ ConnectionState: DeviceConnectionState.Connected }]);
        Assert.Equal(id, Devices[0].Id);
        Paint(Rgb.Of(200, 0, 0));
        await Wait.UntilAsync(() => again.Shown?.All(color => color == Red) == true);
        Assert.Equal(0, _perKey.OpenNow);
    }

    // Every search used to open all keyboards and question them.
    [Fact]
    public async Task SearchingAgain_LeavesKeyboardsInUseAndStrangersAlone()
    {
        var stranger = new ViaSimulator("stranger", 0x3333);
        var provider = await StartAsync(_perKey, stranger);
        var (opens, questions) = (_perKey.Opens, _perKey.Commands.Count);

        _usb.Plug(_via);
        await Wait.UntilAsync(() => Devices.Count == 2);

        Assert.Equal((opens, questions), (_perKey.Opens, _perKey.Commands.Count));
        Assert.Equal(0, stranger.Opens);
        await provider.StopAsync(Cancel);
    }

    // Other ids for the same keys would lose the user's layers.
    // Three tries for the first page of eight, or for the second.
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, true, true)]
    public async Task LayoutThatIsNotWhole_IsNotUsed(params bool[] pages)
    {
        foreach (var isLost in pages) _perKey.LostPages.Enqueue(isLost);
        await StartAsync(_perKey);
        Assert.Empty(Devices);
        Assert.Equal(0, _perKey.OpenNow);

        await Wait.UntilAsync(() => Devices.Count == 1);
        Assert.Equal(_keys.Length, Devices[0].Leds.Count());
    }

    [Fact]
    public async Task LayoutPageThatIsLostOnce_IsAskedForAgain()
    {
        _perKey.LostPages.Enqueue(true);
        await StartAsync(_perKey);

        Assert.Contains(LedId.Keyboard_Escape, Devices[0].Leds.Select(led => (LedId)led.Id));
    }

    // It starts like every other page, so it would pass for the next one.
    [Fact]
    public async Task LayoutPageThatIsLate_DoesNotMoveTheKeys()
    {
        await StartAsync(_perKey);
        var keys = Devices[0].Leds.Select(led => (led.Id, led.Location)).ToList();
        var late = new OpenRgbQmkSimulator("late", keys: _keys) { IsNextPageLate = true };

        _usb.Plug(late);
        await Wait.UntilAsync(() => Devices.Count == 2);

        Assert.Equal(keys, Devices[1].Leds.Select(led => (led.Id, led.Location)));
    }

    [Fact]
    public async Task FirmwareThatRefusesTheDirectEffect_TellsTheUser()
    {
        var other = new OpenRgbQmkSimulator(keys: _keys) { Effects = 1, Mode = 0 };
        var lines = new ConcurrentQueue<string>();
        void Listen(object? _, OnConsoleLoggedEventArgs e) => lines.Enqueue(e.Message);
        Logger.OnConsoleLogged += Listen;
        try
        {
            await StartAsync(other);
            Paint(Rgb.Of(200, 0, 0));
            await Wait.UntilAsync(() => lines.Any(line => line.Contains("Key Board refused the OpenRGB direct effect")));
        }
        finally { Logger.OnConsoleLogged -= Listen; }

        Assert.Null(other.Shown);
        Assert.Single(Devices);
    }

    // RGB.NET gives up after three failed frames and the keyboard is opened again, still showing our colours.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OpenedAgainAfterErrors_StillGetsItsOwnEffectBack(bool isPerKey)
    {
        QmkSimulator keyboard = isPerKey ? _perKey : _via;
        var before = keyboard.Lighting;
        var provider = await StartAsync(keyboard);
        Paint(Rgb.Of(200, 0, 0));
        await Wait.UntilAsync(() => keyboard.Mode == 1);
        await Task.Delay(100, Cancel);
        var first = Devices[0];

        lock (keyboard.WriteErrors)
            for (var i = 0; i < 1000; i++) keyboard.WriteErrors.Enqueue(new TimeoutException("busy"));
        Paint(Rgb.Of(0, 200, 0));
        await Wait.UntilAsync(() => keyboard.OpenNow == 0);
        lock (keyboard.WriteErrors) keyboard.WriteErrors.Clear();
        await Wait.UntilAsync(() => Devices is [{ ConnectionState: DeviceConnectionState.Connected } device] && device != first);
        Paint(Rgb.Of(0, 0, 200));
        await Wait.UntilAsync(() => isPerKey ? _perKey.Shown?.All(color => color == (0, 0, 200)) == true : _via.Hue == 170);

        await provider.StopAsync(Cancel);
        Assert.Equal(before, keyboard.Lighting);
    }

    // The port can have another keyboard the next time, or this one with another effect.
    [Fact]
    public async Task PulledOut_IsAskedForItsEffectAgain()
    {
        var provider = await StartAsync(_via);
        Paint(Rgb.Of(200, 0, 0));
        await Wait.UntilAsync(() => _via.Mode == 1);

        _usb.Unplug(_via);
        await Wait.UntilAsync(() => Devices.All(d => d.ConnectionState == DeviceConnectionState.Disconnected));
        var again = new ViaSimulator { Mode = 12 };
        _usb.Plug(again);
        await Wait.UntilAsync(() => Devices is [{ ConnectionState: DeviceConnectionState.Connected }]);
        Paint(Rgb.Of(200, 0, 0));
        await Wait.UntilAsync(() => again.Mode == 1);

        await provider.StopAsync(Cancel);
        Assert.Equal(12, again.Mode);
    }

    [Fact]
    public async Task KeyboardThatDoesNotSayItsEffect_IsStillPainted()
    {
        _perKey.Ignored.Add(0x04);
        var provider = await StartAsync(_perKey);
        Paint(Rgb.Of(200, 0, 0));
        await PaintedAsync();

        await provider.StopAsync(Cancel);
    }

    [Fact]
    public async Task BlockedKeyboard_IsPickedUpOnceTheOtherAppCloses()
    {
        _perKey.IsBlocked = true;
        await StartAsync(_perKey);
        Assert.Empty(Devices);

        _perKey.IsBlocked = false;
        await Wait.UntilAsync(() => Devices.Count == 1);
    }
}
