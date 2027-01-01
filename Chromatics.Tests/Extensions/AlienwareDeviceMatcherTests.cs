using Chromatics.Extensions.RGB.NET.Devices.Alienware;
using Chromatics.Extensions.RGB.NET.Devices.Alienware.Protocol;
using Chromatics.Helpers;
using HidInterface = Chromatics.Extensions.RGB.NET.Devices.Alienware.AlienwareDeviceMatcher.HidInterface;

namespace Chromatics.Tests.Extensions;

public class AlienwareDeviceMatcherTests
{
    private const int Vid = 0x04F2;
    private const int Pid = 0x1968;

    private static AlienwareClientDefinition Saved(string path) =>
        new(Vid, Pid, "Alienware", "AW510K", AlienwareApiVersion.PerKeyV8, 105, 65, path);

    private static AlienwareAdoptedDevice Adopted(string path) => new() { DevicePath = path };

    // Up to 4.5.1 each interface of the keyboard was saved as a device.
    [Fact]
    public void OneKeyboardSavedThreeTimes_IsOpenedOnceByTheEntryThatOwnsIt()
    {
        var match = AlienwareDeviceMatcher.Match(
            [Saved("keys"), Saved("LIGHTS"), Saved("media")],
            [new(Vid, Pid, "keys", false), new(Vid, Pid, "lights", true), new(Vid, Pid, "media", false)]);

        Assert.Equal([-1, 1, -1], match);
    }

    [Fact]
    public void KeyboardMovedToAnotherPort_IsStillFoundOnce()
    {
        var match = AlienwareDeviceMatcher.Match([Saved("old-1"), Saved("old-2")], [new(Vid, Pid, "new", true)]);

        Assert.Equal([0, -1], match);
    }

    [Fact]
    public void TwoKeyboardsOfTheSameModel_KeepTheirOwnInterfaces()
    {
        HidInterface[] present = [new(Vid, Pid, "b", true), new(Vid, Pid, "a", true)];

        Assert.Equal([1, 0], AlienwareDeviceMatcher.Match([Saved("a"), Saved("b")], present));
    }

    [Fact]
    public void Merge_KeepsTheSavedOrderAndDropsUnpluggedDevices()
    {
        var merged = AlienwareDeviceMatcher.Merge(
            [Adopted("keys"), Adopted("unplugged"), Adopted("lights")],
            [Adopted("lights"), Adopted("new")],
            ["keys", "lights", "new"]);

        Assert.Equal(["keys", "lights", "new"], merged.Select(d => d.DevicePath));
    }

    [Fact]
    public void RepeatedName_IsNumberedForTheIdButNotForTheUser()
    {
        var first = new AlienwareDeviceInfo(Saved("a"));
        var third = new AlienwareDeviceInfo(Saved("a"), 2);

        Assert.Equal(("AW510K", "AW510K"), (first.DeviceName, DeviceHelper.IdentityName(first)));
        Assert.Equal(("AW510K", "AW510K2"), (third.DeviceName, DeviceHelper.IdentityName(third)));
    }
}
