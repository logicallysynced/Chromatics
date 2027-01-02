using Chromatics.Helpers;
using Chromatics.Helpers.SavedDevices;

namespace Chromatics.Tests.Helpers.SavedDevices;

public class DeviceLogTests : IDisposable
{
    private readonly string _log = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".log");

    public void Dispose() => File.Delete(_log);

    [Fact]
    public void NamesSavedDevicesIncludingTheSecondOfAKind()
    {
        File.WriteAllLines(_log,
        [
            "[05-22 08:00:00] [Devices] Found Razer Mouse: Razer Naga.",
            "[05-22 08:00:00] [Devices] Found Cooler Master Fan: Cooler Master X: Pro (ID: 00000000-0000-0000-0000-000000000000).",
            "[05-22 08:00:00] [Devices] Lost Razer Mouse: Razer Gone.",
            "[05-22 08:00:00] [Error] Found Razer Mouse: Razer Fake."
        ]);
        HashSet<Guid> saved = [.. new[] { "Razer Naga", "Razer Naga1", "Cooler Master X: Pro", "Razer Gone", "Razer Fake" }.Select(DeviceHelper.GenerateDeviceGuid)];

        var found = DeviceLog.Read(["missing.log", _log], saved);

        Assert.Equal(3, found.Count);
        Assert.Equal("Razer Naga", found[DeviceHelper.GenerateDeviceGuid("Razer Naga1")].Name);
        Assert.Equal("Cooler Master", found[DeviceHelper.GenerateDeviceGuid("Cooler Master X: Pro")].Manufacturer);
    }

    [Fact]
    public void TheNewestEntryWins()
    {
        File.WriteAllLines(_log,
        [
            "[05-22 08:00:00] [Devices] Found Old Unknown: Pad.",
            "[05-23 08:00:00] [Devices] Found New Mouse: Pad."
        ]);

        var guid = DeviceHelper.GenerateDeviceGuid("Pad");
        Assert.Equal(new LoggedDevice("Pad", "New", "Mouse"), DeviceLog.Read([_log], new HashSet<Guid> { guid })[guid]);
    }
}
