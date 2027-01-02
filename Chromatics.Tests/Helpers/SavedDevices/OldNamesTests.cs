using Chromatics.Helpers.SavedDevices;
using RGB.NET.Core;

namespace Chromatics.Tests.Helpers.SavedDevices;

public class OldNamesTests
{
    private static FoundDevice Device(string provider, string manufacturer, string model, RGBDeviceType type = RGBDeviceType.Keyboard) =>
        new(provider, "key", type, manufacturer, model, $"{manufacturer} {model}");

    // The right-hand names come from reading the 3.2 providers.
    public static TheoryData<FoundDevice, string> Devices => new()
    {
        { Device("Razer", "Razer", "Naga V2 Pro"), "Razer Naga V2 Pro" },
        { Device("Corsair", "Corsair", "QL Fan") with { Name = "Corsair QL Fan (3)" }, "Corsair QL Fan (3)" },
        { Device("Asus", "Asus", "Motherboard"), "Asus Asus Motherboard" },
        { Device("Asus", "Asus", "Keyboard"), "Asus Asus Keyboard" },
        { Device("Asus", "Asus", "ROG Strix"), "Asus ROG Strix" },
        { Device("CoolerMaster", "Cooler Master", "MasterKeys Pro S"), "Cooler Master MasterKeys ProS" },
        { Device("Novation", "Novation", "Launchpad Mini MK3") with { Port = "MIDIOUT2 (LPMiniMK3 MIDI)" }, "Novation MIDIOUT2 (LPMiniMK3 MIDI)" },
        { Device("Nanoleaf", "Nanoleaf", "Shapes 1234") with { SavedName = "Wall" }, "Wall" },
        { Device("OpenRGB", "ASUS", "Board Aura 1") with { Serial = "abc", Location = "elsewhere", Part = "Aura 1" }, "ASUS Board #BA7816BF Aura 1" },
        { Device("OpenRGB", "ASUS", "Board") with { Location = "abc" }, "ASUS Board #BA7816BF" },
        { Device("OpenRGB", "ASUS", "Board  ") with { Location = "abc", Part = " " }, "ASUS Board   #BA7816BF  " },
        { Device("OpenRGB", "ASUS", "Board Aura") with { Location = "abc", Part = "Aura " }, "ASUS Board #BA7816BF Aura " },
        { Device("OpenRGB", "ASUS", "ASUS") with { Location = "abc" }, "ASUS  #BA7816BF" },
        { Device("Alienware", "Alienware", "AW510K") with { SavedName = "Alienware AW510K 1" }, "Alienware AW510K 1" },
        { Device("OpenRGB", "ASUS", "Board Aura 1") with { Part = "Aura 1" }, "ASUS Board" },
        { new("PlayStation", "path:abc", RGBDeviceType.GameController, "Sony", "DualSense", "Sony DualSense"), "DualSense (USB) [A9993E364706]" },
        { new("PlayStation", "path:abc", RGBDeviceType.GameController, "Sony", "DualSense", "Sony DualSense") { Bluetooth = true }, "DualSense (BT) [A9993E364706]" },
    };

    [Theory]
    [MemberData(nameof(Devices))]
    public void TheFirstNameIsTheOne32Used(FoundDevice device, string expected) =>
        Assert.Equal(expected, OldNames.Describe(device).OldNames[0]);

    [Theory]
    [InlineData("WootingGrpc", "Wooting 60HE", "Wooting 60HE (A1)")]
    [InlineData("WootingGrpc", "Wooting 60HE (2)", "Wooting 60HE (A1)")]
    [InlineData("Wooting", "Wooting 60HE", "Wooting Wooting 60HE")]
    public void WootingMatchesWhicheverServiceTheUserHad(string provider, string name, string expected)
    {
        var device = Device(provider, "Wooting", "Wooting 60HE") with { Name = name, Serial = "A1" };

        Assert.Contains(expected, OldNames.Describe(device).OldNames);
    }

    // OpenRGB allows a device to be named after its maker.
    [Fact]
    public void AnOpenRgbDeviceNamedAfterItsMakerIsTriedBothWays() =>
        Assert.Equal(["OpenRGB  #BA7816BF", "OpenRGB OpenRGB #BA7816BF"],
            OldNames.Describe(Device("OpenRGB", "OpenRGB", "OpenRGB") with { Serial = "abc" }).OldNames);

    [Theory]
    [InlineData("Razer")]
    [InlineData("Logitech")]
    [InlineData("SteelSeries")]
    [InlineData("Msi")]
    public void OnlySlotIdsCarryTheModel(string provider)
    {
        Assert.Equal($"{provider}:key|Naga", OldNames.Describe(Device(provider, "M", "Naga")).Id);
        Assert.Equal("Corsair:key", OldNames.Describe(Device("Corsair", "Corsair", "K70")).Id);
    }

    [Theory]
    [InlineData("OpenRGB", RGBDeviceType.GameController, 0, RGBDeviceType.Unknown)]
    [InlineData("OpenRGB", RGBDeviceType.Keypad, 0, RGBDeviceType.Unknown)]
    [InlineData("OpenRGB", RGBDeviceType.Monitor, 0, RGBDeviceType.Unknown)]
    [InlineData("OpenRGB", OldNames.Chassis, 0, RGBDeviceType.Unknown)]
    [InlineData("OpenRGB", RGBDeviceType.Mouse, 0, RGBDeviceType.Mouse)]
    [InlineData("PlayStation", RGBDeviceType.GameController, 0, RGBDeviceType.GameController)]
    [InlineData("Asus", OldNames.Chassis, 0, RGBDeviceType.Unknown)]
    [InlineData("Nanoleaf", OldNames.Art, 9, RGBDeviceType.LedMatrix)]
    [InlineData("Nanoleaf", OldNames.Art, 3, RGBDeviceType.LedMatrix)]
    [InlineData("Nanoleaf", OldNames.Art, 2, RGBDeviceType.LedStripe)]
    [InlineData("Nanoleaf", OldNames.Art, 1, RGBDeviceType.LedController)]
    public void ChangedDeviceTypesAreUndone(string provider, RGBDeviceType type, int panels, RGBDeviceType expected)
    {
        var device = Device(provider, "M", "X", type) with { Panels = Enumerable.Range(0, panels).ToList() };

        Assert.Equal(expected.ToString(), OldNames.Describe(device).DeviceType);
        Assert.Equal(type.ToString(), OldNames.Describe(device).NewType);
    }

    [Fact]
    public void TheNanoleafControllerCountedAsAPanel()
    {
        var device = Device("Nanoleaf", "Nanoleaf", "Shapes", OldNames.Art) with { SavedPanels = [0, 100, 200], Panels = [100, 200] };

        Assert.Equal("LedMatrix", OldNames.Describe(device).DeviceType);
    }
}
