using System.Runtime.InteropServices;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Devices.DynamicLighting;
using Chromatics.Models;
using RGB.NET.Core;
using Windows.Devices.Lights;
using Windows.System;

namespace Chromatics.Tests.Extensions.DynamicLighting;

[Collection("MappingLayers")]
public class DynamicLightingProviderTests : ProviderTest
{
    private const int Hp = 0x03F0;
    private const int Razer = 0x1532;

    private readonly FakeWindowsLamps _windows = new();
    private readonly FakeLamps _mouse = new("mouse", "Omen Mouse", Hp, 4);
    private readonly HashSet<int> _owned = [];

    private async Task<DynamicLightingRGBDeviceProvider> StartAsync(params FakeLamps[] devices)
    {
        _windows.Plug(devices);
        var provider = new DynamicLightingRGBDeviceProvider(_windows, (vendor, _) => _owned.Contains(vendor) ? "Razer" : null);
        await StartAsync((IRGBDeviceProvider)provider);
        return provider;
    }

    private async Task PaintMouseAsync(byte r, byte g, byte b)
    {
        Paint(Rgb.Of(r, g, b));
        await Wait.UntilAsync(() => _mouse.Shows(r, g, b));
    }

    [Theory]
    [InlineData(200, 10, 20)]
    [InlineData(0, 0, 0)]
    public async Task IsPaintedAndGoesDarkWhenChromaticsCloses(byte r, byte g, byte b)
    {
        var provider = await StartAsync(_mouse);
        await PaintMouseAsync(r, g, b);

        await provider.StopAsync(Cancel);

        Assert.True(_mouse.Shows(0, 0, 0));
        Assert.False(_windows.IsWatching);
    }

    // Layers are saved under these ids.
    [Fact]
    public async Task Keyboard_LampsGetTheirKeyAndTheRestANumber()
    {
        var keyboard = new FakeLamps("keyboard", "Board", Hp, 5, LampArrayKind.Keyboard)
        {
            Keys = { [VirtualKey.A] = [3], [VirtualKey.Space] = [1, 2], [VirtualKey.B] = [3], [VirtualKey.C] = [99] },
        };
        await StartAsync(keyboard);

        var leds = Devices[0].Leds.ToDictionary(led => (LedId)led.Id);
        Assert.Equal([LedId.Keyboard_A, LedId.Keyboard_Space, LedId.Custom1, LedId.Custom2, LedId.Custom3], leds.Keys.Order());

        Paint(led => led == leds[LedId.Keyboard_A] ? Rgb.Of(1, 1, 1) : led == leds[LedId.Keyboard_Space] ? Rgb.Of(2, 2, 2) : Rgb.Of(3, 3, 3));
        await Wait.UntilAsync(() => keyboard.Shown.Select(c => (int)c.R).SequenceEqual([3, 2, 3, 1, 3]));
    }

    // Each row lists the US key at a place. The codes are what Windows calls the key there.
    private static readonly string[][] _places =
    [
        ["GraveAccentAndTilde", "MinusAndUnderscore", "EqualsAndPlus"],
        ["Q", "W", "T", "Y", "BracketLeft", "BracketRight", "Backslash"],
        ["A", "G", "SemicolonAndColon", "ApostropheAndDoubleQuote"],
        ["Z", "B", "M", "CommaAndLessThan", "PeriodAndBiggerThan", "SlashAndQuestionMark"],
    ];

    [Theory]
    [InlineData("")]
    [InlineData("Q=A A=Q W=Z Z=W SemicolonAndColon=M M=CommaAndLessThan CommaAndLessThan=PeriodAndBiggerThan " +
        "PeriodAndBiggerThan=SlashAndQuestionMark SlashAndQuestionMark= MinusAndUnderscore=BracketLeft BracketLeft=BracketRight " +
        "BracketRight=SemicolonAndColon ApostropheAndDoubleQuote=GraveAccentAndTilde GraveAccentAndTilde=ApostropheAndDoubleQuote")]
    [InlineData("Y=Z Z=Y BracketLeft=SemicolonAndColon SemicolonAndColon=GraveAccentAndTilde GraveAccentAndTilde=Backslash " +
        "Backslash=SlashAndQuestionMark SlashAndQuestionMark=MinusAndUnderscore MinusAndUnderscore=BracketLeft " +
        "BracketRight=EqualsAndPlus EqualsAndPlus=BracketRight")]
    public void KeysAreNamedByTheirPlaceWhicheverWayWindowsFindsThem(string moved)
    {
        var codes = moved.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(m => m.Split('=')).ToDictionary(m => m[0], m => m[1]);
        var places = _places.SelectMany((row, y) => row.Select((name, x) => (Name: name, X: (float)x, Y: (float)y))).ToList();
        var lamps = new FakeLamps("keyboard", "Board", Hp, places.Count, LampArrayKind.Keyboard) { Place = lamp => (places[lamp].X, places[lamp].Y) };
        var keys = new Dictionary<LedId, int>();
        for (int lamp = 0; lamp < places.Count; lamp++)
            if (codes.GetValueOrDefault(places[lamp].Name, places[lamp].Name) is { Length: > 0 } code) keys[Key(code)] = lamp;

        var old = new Dictionary<LedId, int>(keys);
        var renamed = DynamicLightingDevice.NameKeysByPlace(keys, lamps);

        var expected = places.Select((place, lamp) => (place.Name, lamp)).Where(p => codes.GetValueOrDefault(p.Name) != "");
        Assert.Equal(expected.Select(p => (Key(p.Name), p.lamp)), keys.Select(k => (k.Key, k.Value)).OrderBy(k => k.Value));
        // A saved layer follows its light.
        Assert.Equal(old.Where(k => !keys.Contains(k)).Select(k => k.Key).Order(), renamed.Keys.Order());
        Assert.All(renamed, r => Assert.Equal(old[r.Key], keys[r.Value]));

        static LedId Key(string name) => Enum.Parse<LedId>("Keyboard_" + name);
    }

    // The call always takes as many entries as there are lamps.
    [Fact]
    public async Task OnlyLampsThatChanged_AreSent()
    {
        await StartAsync(_mouse);
        await PaintMouseAsync(200, 0, 0);

        var last = Devices[0].Leds.Last();
        Paint(led => led == last ? Rgb.Of(0, 200, 0) : Rgb.Of(200, 0, 0));
        await Wait.UntilAsync(() => _mouse.Shown[3].G == 200);

        Assert.Equal([3], _mouse.LastFrame);
        Assert.All(_mouse.Shown[..3], lamp => Assert.Equal((200, 0), (lamp.R, lamp.G)));
    }

    [Fact]
    public async Task LightsThatAnotherAppHad_ArePaintedOnceTheyAreBack()
    {
        await StartAsync(_mouse);
        await PaintMouseAsync(200, 0, 0);

        _mouse.IsEnabled = false;
        _mouse.ShowWindowsEffect();
        Paint(Rgb.Of(0, 200, 0));
        await Task.Delay(150, Cancel);
        _mouse.IsEnabled = true;

        // Nothing changes any more, so only the heartbeat can notice.
        await Wait.UntilAsync(() => _mouse.Shows(0, 200, 0));
    }

    [Fact]
    public async Task AnotherAppInTheMiddleOfAFrame_IsNotAnError()
    {
        await StartAsync(_mouse);
        await PaintMouseAsync(200, 0, 0);

        lock (_mouse.Errors) _mouse.Errors.Enqueue(new COMException("taken"));
        await PaintMouseAsync(0, 200, 0);
        Assert.Equal(1, _mouse.Opens);
        Assert.Equal(DeviceConnectionState.Connected, Devices[0].ConnectionState);
    }

    [Fact]
    public async Task FrameThatFails_IsSentAgain()
    {
        await StartAsync(_mouse);
        await PaintMouseAsync(200, 0, 0);

        lock (_mouse.Errors) _mouse.Errors.Enqueue(new InvalidOperationException("busy"));
        await PaintMouseAsync(0, 200, 0);
    }

    [Fact]
    public async Task TurnedOffInMappings_GoesDarkUntilItIsTurnedOn()
    {
        await StartAsync(_mouse);
        await PaintMouseAsync(200, 0, 0);
        var device = (DynamicLightingDevice)Devices[0];

        await TurnOffAsync(device);
        Paint(Rgb.Of(0, 200, 0));
        await Task.Delay(150, Cancel);
        Assert.True(_mouse.Shows(0, 0, 0));

        // The colours from before, which the lamps no longer show.
        Paint(Rgb.Of(200, 0, 0));
        await TurnOnAsync(device);
        await Wait.UntilAsync(() => _mouse.Shows(200, 0, 0));

        // The restore runs in the background, so a quick second click can overtake it.
        await device.RestoreAsync();
        Assert.True(_mouse.Shows(200, 0, 0));
    }

    [Fact]
    public async Task TurnedOffInMappings_IsLeftAloneFromTheStart()
    {
        TurnOffInMappings("HP Omen Mouse (Dynamic Lighting)");
        await StartAsync(_mouse);
        Assert.Equal("HP Omen Mouse (Dynamic Lighting)", Devices[0].DeviceInfo.DeviceName);
        Paint(Rgb.Of(200, 0, 0));
        await Task.Delay(150, Cancel);
        Assert.Equal(0, _mouse.Frames);
    }

    [Fact]
    public async Task ClosingWhileAnotherAppHasTheLights_LeavesThemAlone()
    {
        var provider = await StartAsync(_mouse);
        _mouse.IsEnabled = false;
        lock (_mouse.Errors) _mouse.Errors.Enqueue(new InvalidOperationException("not ours"));

        await provider.StopAsync(Cancel);

        Assert.Single(_mouse.Errors);
    }

    [Fact]
    public async Task Replugged_ComesBackPaintedUnderTheSameId()
    {
        await StartAsync(_mouse);
        await PaintMouseAsync(200, 0, 0);
        var id = Devices[0].Id;

        _windows.Unplug(_mouse);
        await Wait.UntilAsync(() => Devices.All(d => d.ConnectionState == DeviceConnectionState.Disconnected));
        var again = new FakeLamps("another port", "Omen Mouse", Hp, 4);
        _windows.Plug(again);

        await Wait.UntilAsync(() => Devices is [{ ConnectionState: DeviceConnectionState.Connected }]);
        Assert.Equal(id, Devices[0].Id);
        Paint(Rgb.Of(200, 0, 0));
        await Wait.UntilAsync(() => again.Shows(200, 0, 0));
    }

    // Darfon makes keyboards for Alienware and for others.
    [Theory]
    [InlineData(0x0D62, 0xCABC, true, "Alienware")]
    [InlineData(0x0D62, 0x1234, true, null)]
    [InlineData(0x0D62, 0xCABC, false, null)]
    [InlineData(Razer, 0x1234, true, "Razer")]
    [InlineData(Hp, 0x1234, true, null)]
    public void OnlyDevicesAVendorProviderDrives_AreLeftToIt(int vendor, int product, bool isOn, string? owner)
    {
        var settings = new SettingsModel
        {
            deviceAlienwareEnabled = isOn,
            deviceRazerEnabled = isOn,
            deviceAlienwareAdoptedDevices = [new() { VendorId = 0x0D62, ProductId = 0xCABC }],
        };

        Assert.Equal(owner, DynamicLightingVendorOverlap.TryGetOwner(vendor, product, settings));
    }

    // Two providers that write to one device make it flicker.
    [Fact]
    public async Task DeviceOfAnEnabledVendorProvider_IsLeftToItUntilItIsTurnedOff()
    {
        var keyboard = new FakeLamps("razer", "Huntsman", Razer, 2);
        _owned.Add(Razer);
        var provider = await StartAsync(keyboard, _mouse);
        Assert.Single(Devices);

        // What the app does when a vendor provider is turned on or off.
        provider.RequestRescan();
        await Task.Delay(150, Cancel);
        Assert.Equal(1, keyboard.Opens);

        _owned.Clear();
        provider.RequestRescan();
        await Wait.UntilAsync(() => Devices.Count == 2);

        _owned.Add(Razer);
        provider.RequestRescan();
        await Wait.UntilAsync(() => Devices.Count(d => d.ConnectionState == DeviceConnectionState.Connected) == 1);
    }

    [Fact]
    public async Task DeviceWithoutLamps_IsOpenedOnce()
    {
        var empty = new FakeLamps("empty", "Receiver", Hp, 0);
        var provider = await StartAsync(empty, _mouse);

        provider.RequestRescan();
        await Task.Delay(150, Cancel);

        Assert.Single(Devices);
        Assert.Equal(1, empty.Opens);
    }

    [Fact]
    public async Task DeviceThatWindowsDoesNotOpen_IsTriedAgain()
    {
        _windows.IsRefusing = true;
        await StartAsync(_mouse);
        Assert.Empty(Devices);

        _windows.IsRefusing = false;
        await Wait.UntilAsync(() => Devices.Count == 1);
    }
}
