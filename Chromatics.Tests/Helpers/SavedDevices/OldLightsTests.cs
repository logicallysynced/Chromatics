using Chromatics.Helpers.SavedDevices;
using RGB.NET.Core;

namespace Chromatics.Tests.Helpers.SavedDevices;

public class OldLightsTests
{
    private static readonly LedId _f13 = (LedId)86;

    private static FoundDevice Device(string provider, RGBDeviceType type) => new(provider, "key", type, "M", "X", "M X");

    private static IReadOnlyDictionary<LedId, LedId> Map(FoundDevice device, params LedId[] lights) => OldLights.Describe(device, lights)!.Changed;

    private static FoundDevice Wall(int[] saved, int[] panels) => Device("Nanoleaf", OldNames.Art) with { SavedPanels = saved, Panels = panels };

    private static LedId[] Lights(int count) => [.. Enumerable.Range(0, count).Select(i => LedId.Custom1 + i)];

    [Fact]
    public void PlayStationLightsMoveToTheControllerIds()
    {
        var map = Map(Device("PlayStation", RGBDeviceType.GameController), LedId.GameController1, LedId.GameController2);

        Assert.Equal([(LedId.Custom1, LedId.GameController1), (LedId.Custom2, LedId.GameController2)], map.Select(pair => (pair.Key, pair.Value)));
    }

    [Fact]
    public void AsusCasesMoveToTheChassisIds()
    {
        var chassis2 = (LedId)0x00F00002;

        var map = Map(Device("Asus", OldNames.Chassis), chassis2);

        Assert.Equal(chassis2, map[LedId.Unknown2]);
    }

    // 3.2 had no name for F13 or the volume keys and numbered them, so the
    // keys after them had higher numbers.
    [Fact]
    public void OpenRgbKeysAfterANewlyNamedKeyShift()
    {
        var map = Map(Device("OpenRGB", RGBDeviceType.Keyboard),
            LedId.Keyboard_Escape, LedId.Keyboard_Custom1, _f13, LedId.Keyboard_A, LedId.Keyboard_Custom2, LedId.Keyboard_MediaVolumeUp, LedId.Logo);

        Assert.Equal(new Dictionary<LedId, LedId>
        {
            [LedId.Keyboard_Custom2] = _f13,
            [LedId.Keyboard_Custom3] = LedId.Keyboard_Custom2,
            [LedId.Keyboard_Custom4] = LedId.Keyboard_MediaVolumeUp
        }, map);
    }

    [Fact]
    public void OpenRgbControllersMoveAndMiceStay()
    {
        Assert.Equal(LedId.GameController1, Map(Device("OpenRGB", RGBDeviceType.GameController), LedId.GameController1)[LedId.Custom1]);
        Assert.Empty(Map(Device("OpenRGB", RGBDeviceType.Mouse), LedId.Mouse1, LedId.Mouse2));
    }

    [Fact]
    public void NanoleafPanelsKeepTheirPlaceOnTheWall()
    {
        // Panel 7 is off the wall, and panel 1 was added later.
        var map = Map(Wall([5, 7, 3], [1, 3, 5]), Lights(3));

        Assert.Equal(LedId.Custom3, map[LedId.Custom1]); // 5
        Assert.Equal(LedId.Custom4, map[LedId.Custom2]); // 7
        Assert.Equal(LedId.Custom2, map[LedId.Custom3]); // 3
        Assert.Equal(LedId.Custom1, map[LedId.Custom4]); // 1
    }

    [Theory]
    [InlineData("Razer")]
    [InlineData("Corsair")]
    [InlineData("LIFX")]
    public void OtherProvidersChangeNothing(string provider) =>
        Assert.Empty(Map(Device(provider, RGBDeviceType.Keyboard), LedId.Keyboard_A, LedId.Keyboard_Custom1));

    [Fact]
    public void AddedNanoleafPanelsFollowInNumberOrder()
    {
        var change = OldLights.Describe(Wall([5], [9, 1, 8, 5]), Lights(4))!;

        Assert.Equal([1, 5, 8, 9], change.PanelOrder);
        Assert.Equal(new Dictionary<LedId, LedId> { [LedId.Custom1] = LedId.Custom2, [LedId.Custom2] = LedId.Custom1 }, change.Changed);
    }

    // The controller has no light, but 4.4 gave it a place in the list.
    [Fact]
    public void TheNanoleafControllerMovesToTheEnd()
    {
        var change = OldLights.Describe(Wall([0, 100, 200], [100, 200]), Lights(2))!;

        Assert.Equal([100, 200, 0], change.PanelOrder);
        Assert.Equal(LedId.Custom1, change.Changed[LedId.Custom2]);
        Assert.Equal(LedId.Custom2, change.Changed[LedId.Custom3]);
    }

    [Fact]
    public void AnotherWallTakesTheLightsInOrder()
    {
        var change = OldLights.Describe(Wall([5, 7, 3], [20, 10]), Lights(2))!;

        Assert.Empty(change.Changed);
        Assert.Equal([10, 20], change.PanelOrder);
    }

    [Fact]
    public void NanoleafLightsThatDoNotFitThePanelsAreLeftAlone() =>
        Assert.Null(OldLights.Describe(Wall([5, 7], [5, 7]), Lights(3)));

    [Fact]
    public void AsusKeyboardsNameTheKeysAfterF12()
    {
        var map = Map(Device("Asus", RGBDeviceType.Keyboard), LedId.Keyboard_A, _f13, _f13 + 1, _f13 + 2, LedId.Keyboard_Custom4);

        Assert.Equal(new Dictionary<LedId, LedId>
        {
            [LedId.Keyboard_Custom1] = _f13,
            [LedId.Keyboard_Custom2] = _f13 + 1,
            [LedId.Keyboard_Custom3] = _f13 + 2
        }, map);
    }

    // Laptop keyboards with four zones use the numbered ids in both versions.
    [Fact]
    public void OtherAsusDevicesKeepTheirIds()
    {
        Assert.Empty(Map(Device("Asus", RGBDeviceType.Keyboard), LedId.Keyboard_Custom1, LedId.Keyboard_Custom2));
        Assert.Empty(Map(Device("Asus", RGBDeviceType.Mainboard), LedId.Mainboard1));
    }

    [Theory]
    [InlineData(86)]
    [InlineData(97)]
    [InlineData((int)LedId.Keyboard_MediaVolumeUp)]
    [InlineData((int)LedId.Keyboard_MediaVolumeDown)]
    public void OpenRgbKeysThatHadNoName(int key) =>
        Assert.Equal((LedId)key, Map(Device("OpenRGB", RGBDeviceType.Keyboard), (LedId)key)[LedId.Keyboard_Custom1]);

    // If the first numbered id is right, nothing moves.
    [Theory]
    [InlineData(RGBDeviceType.Headset, LedId.Headset1)]
    [InlineData(RGBDeviceType.Mousepad, LedId.Mousepad1)]
    [InlineData(RGBDeviceType.LedStripe, LedId.LedStripe1)]
    [InlineData(RGBDeviceType.Mainboard, LedId.Mainboard1)]
    [InlineData(RGBDeviceType.GraphicsCard, LedId.GraphicsCard1)]
    [InlineData(RGBDeviceType.DRAM, LedId.DRAM1)]
    [InlineData(RGBDeviceType.HeadsetStand, LedId.HeadsetStand1)]
    [InlineData(RGBDeviceType.Speaker, LedId.Speaker1)]
    [InlineData(RGBDeviceType.Cooler, LedId.Cooler1)]
    public void OtherOpenRgbDevicesKeepTheirIds(RGBDeviceType type, LedId first) =>
        Assert.Empty(Map(Device("OpenRGB", type), first, first + 1));
}
