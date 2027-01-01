using Chromatics.Helpers.SavedDevices;
using RGB.NET.Core;

namespace Chromatics.Tests.Helpers.SavedDevices;

public class OldLightsTests
{
    private static FoundDevice Device(string provider, RGBDeviceType type) => new(provider, "key", type, "M", "X", "M X");

    [Fact]
    public void PlayStationLightsMoveToTheControllerIds()
    {
        var map = OldLights.Map(Device("PlayStation", RGBDeviceType.GameController), [LedId.GameController1, LedId.GameController2]);

        Assert.Equal([(LedId.Custom1, LedId.GameController1), (LedId.Custom2, LedId.GameController2)], map.Select(pair => (pair.Key, pair.Value)));
    }

    [Fact]
    public void AsusCasesMoveToTheChassisIds()
    {
        var chassis2 = (LedId)0x00F00002;

        var map = OldLights.Map(Device("Asus", OldNames.Chassis), [chassis2]);

        Assert.Equal(chassis2, map[LedId.Unknown2]);
    }

    // 3.2 had no name for F13 or the volume keys and numbered them, so the
    // keys after them had higher numbers.
    [Fact]
    public void OpenRgbKeysAfterANewlyNamedKeyShift()
    {
        var f13 = (LedId)86;

        var map = OldLights.Map(Device("OpenRGB", RGBDeviceType.Keyboard),
            [LedId.Keyboard_Escape, LedId.Keyboard_Custom1, f13, LedId.Keyboard_A, LedId.Keyboard_Custom2, LedId.Keyboard_MediaVolumeUp, LedId.Logo]);

        Assert.Equal(new Dictionary<LedId, LedId>
        {
            [LedId.Keyboard_Custom2] = f13,
            [LedId.Keyboard_Custom3] = LedId.Keyboard_Custom2,
            [LedId.Keyboard_Custom4] = LedId.Keyboard_MediaVolumeUp
        }, map);
    }

    [Fact]
    public void OpenRgbControllersMoveAndMiceStay()
    {
        Assert.Equal(LedId.GameController1, OldLights.Map(Device("OpenRGB", RGBDeviceType.GameController), [LedId.GameController1])[LedId.Custom1]);
        Assert.Empty(OldLights.Map(Device("OpenRGB", RGBDeviceType.Mouse), [LedId.Mouse1, LedId.Mouse2]));
    }

    [Fact]
    public void NanoleafPanelsKeepTheirPlaceOnTheWall()
    {
        // Panel 7 is off the wall, and panel 1 was added later.
        var device = Device("Nanoleaf", OldNames.Art) with { SavedPanels = [5, 7, 3], Panels = [1, 3, 5] };

        var map = OldLights.Map(device, [LedId.Custom1, LedId.Custom2, LedId.Custom3]);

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
        Assert.Empty(OldLights.Map(Device(provider, RGBDeviceType.Keyboard), [LedId.Keyboard_A, LedId.Keyboard_Custom1]));
}
