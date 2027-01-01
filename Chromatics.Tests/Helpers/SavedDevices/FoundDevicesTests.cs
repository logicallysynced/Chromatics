using System.Reflection;
using System.Runtime.CompilerServices;
using Chromatics.Helpers.SavedDevices;
using Chromatics.Tests.Core;
using RGB.NET.Core;
using RGB.NET.Devices.Novation;
using RGB.NET.Devices.OpenRGB;
using RGB.NET.Devices.PlayStation;
using RGB.NET.Devices.Wooting;

namespace Chromatics.Tests.Helpers.SavedDevices;

public class FoundDevicesTests
{
    [Fact]
    public void Basics_ComeFromEveryDevice()
    {
        var found = Describe("Razer", new FakeDeviceInfo("Board"));
        Assert.Equal(new FoundDevice("Razer", "key", RGBDeviceType.LedMatrix, "Test", "Board", "Board"), found);
    }

    [Theory]
    [InlineData("Zone", null, "Zone")]
    [InlineData("Zone", "Segment", "Segment")]
    [InlineData(null, null, null)]
    public void OpenRgb_HasItsSerialPlaceAndPart(string? zone, string? segment, string? part)
    {
        var info = Info<OpenRGBDeviceInfo>(("Serial", "S1"), ("Location", "HID: 1"), ("Zone", zone), ("Segment", segment));
        var found = Describe("OpenRGB", info);
        Assert.Equal(("S1", "HID: 1", part), (found.Serial, found.Location, found.Part));
    }

    [Theory]
    [InlineData(PlayStationTransport.Usb, false)]
    [InlineData(PlayStationTransport.Bluetooth, true)]
    public void PlayStation_KnowsItsConnection(PlayStationTransport transport, bool bluetooth) =>
        Assert.Equal(bluetooth, Describe("PlayStation", Info<PlayStationRGBDeviceInfo>(("Transport", transport))).Bluetooth);

    [Theory]
    [InlineData("Wooting")]
    [InlineData("WootingGrpc")]
    public void Wooting_HasItsSerial(string provider) =>
        Assert.Equal("A1", Describe(provider, Info<WootingKeyboardRGBDeviceInfo>(("SerialNumber", "A1"))).Serial);

    [Fact]
    public void Novation_HasItsPort() =>
        Assert.Equal("LPX MIDI", Describe("Novation", Info<NovationLaunchpadRGBDeviceInfo>(("PortName", "LPX MIDI"))).Port);

    // A mismatch here would rename lights of a provider that never renamed any.
    [Fact]
    public void OurProviders_KeepTheirTypeAndLights()
    {
        var found = Describe("Nanoleaf", new FakeDeviceInfo("Wall"), isOurs: true);
        Assert.Equal(RGBDeviceType.LedMatrix, OldNames.OldType(found));
        Assert.Equal(["Wall"], OldNames.Describe(found).OldNames);
    }

    private static FoundDevice Describe(string provider, IRGBDeviceInfo info, bool isOurs = false) =>
        FoundDevices.Describe(new DeviceId(provider, "key"), info, isOurs);

    // RGB.NET only creates these itself, from hardware.
    private static T Info<T>(params (string Property, object? Value)[] values) where T : IRGBDeviceInfo
    {
        var info = (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
        foreach (var (property, value) in values.Append(("DeviceName", "Name")))
        {
            FieldInfo? field = null;
            for (var type = typeof(T); type != null && field == null; type = type.BaseType)
                field = type.GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            field!.SetValue(info, value);
        }
        return info;
    }
}
