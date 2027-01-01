using Chromatics.Enums;
using Chromatics.Helpers;
using Chromatics.Helpers.SavedDevices;
using Chromatics.Layers;
using Newtonsoft.Json.Linq;
using RGB.NET.Core;

namespace Chromatics.Tests.Helpers.SavedDevices;

[Collection("MappingLayers")]
public class SavedFilesTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("chromatics-test").FullName;
    private readonly Guid _device = Guid.NewGuid();
    private readonly int _layer;

    public SavedFilesTests()
    {
        FileOperationsHelper.SetConfigDirectoryOverride(_folder);
        MappingLayers.ReplaceConvertedDevices([]);
        _layer = MappingLayers.AddLayer(0, LayerType.DynamicLayer, _device, RGBDeviceType.LedMatrix, 0, 1, true,
            new Dictionary<int, LedId> { [0] = LedId.Custom1, [1] = LedId.Custom2, [2] = LedId.Custom9 }, false, LayerModes.None);
        MappingLayers.SetDeviceKeyPosition(_device, LedId.Custom1, 1, 1);
        MappingLayers.SetDeviceKeyPosition(_device, LedId.Custom2, 2, 2);
    }

    public void Dispose()
    {
        MappingLayers.RemoveLayer(_layer);
        MappingLayers.ClearDeviceLayoutOverrides(_device);
        MappingLayers.ReplaceConvertedDevices([]);
        FileOperationsHelper.SetConfigDirectoryOverride(null);
        Directory.Delete(_folder, true);
    }

    private static readonly Dictionary<LedId, LedId> _swap = new() { [LedId.Custom1] = LedId.Custom2, [LedId.Custom2] = LedId.Custom1 };

    private JObject SavedLayers() => JObject.Parse(File.ReadAllText(Path.Combine(_folder, "layers.chromatics4")));

    [Fact]
    public void ConvertingMovesLightsPositionsAndTypeOnlyOnce()
    {
        Assert.True(MappingLayers.ConvertDevice(_device, OldNames.Art, _swap));
        Assert.False(MappingLayers.ConvertDevice(_device, OldNames.Art, _swap));

        var layer = MappingLayers.GetLayer(_layer);
        Assert.Equal([LedId.Custom2, LedId.Custom1, LedId.Custom9], layer.deviceLeds.OrderBy(led => led.Key).Select(led => led.Value));
        Assert.Equal(OldNames.Art, layer.deviceType);
        Assert.Equal(1, MappingLayers.GetDeviceLayoutOverrides(_device)[LedId.Custom2].X);
        Assert.Equal(2, MappingLayers.GetDeviceLayoutOverrides(_device)[LedId.Custom1].X);
    }

    [Fact]
    public void AReloadRemembersTheConversion()
    {
        MappingLayers.ConvertDevice(_device, OldNames.Art, _swap);
        MappingLayers.SaveMappings();
        MappingLayers.ReplaceConvertedDevices([]);

        Assert.True(MappingLayers.LoadMappings());

        Assert.False(MappingLayers.ConvertDevice(_device, OldNames.Art, _swap));
        Assert.Equal(LedId.Custom2, MappingLayers.GetLayer(_layer).deviceLeds[0]);
        Assert.Equal(9, (int)SavedLayers()["schemaVersion"]!);
    }

    [Fact]
    public void UntilADeviceIsConvertedTheFileStaysVersion8()
    {
        MappingLayers.SaveMappings();

        Assert.Equal(8, (int)SavedLayers()["schemaVersion"]!);
        Assert.Null(SavedLayers()["convertedDevices"]);
    }

    [Fact]
    public void DeviceRecordsSurviveAReloadAndADamagedFile()
    {
        var records = new DeviceRecords { asked = true, devices = [new DeviceRecord { hardwareId = "Razer:Mouse|Naga", guid = _device, name = "Razer Naga" }] };
        FileOperationsHelper.SaveDeviceRecords(records);

        var loaded = FileOperationsHelper.LoadDeviceRecords();
        Assert.True(loaded.asked);
        Assert.Equal(("Razer:Mouse|Naga", _device), (loaded.devices.Single().hardwareId, loaded.devices.Single().guid));

        File.WriteAllText(Path.Combine(_folder, "devices.chromatics4"), "{ broken");
        Assert.Empty(FileOperationsHelper.LoadDeviceRecords().devices);
    }

    [Fact]
    public void SupportZipsLoseHardwareIds()
    {
        FileOperationsHelper.SaveDeviceRecords(new DeviceRecords { devices = [new DeviceRecord { hardwareId = "Corsair:serial:12345", name = "K70" }] });
        var text = File.ReadAllText(Path.Combine(_folder, "devices.chromatics4"));

        var redacted = new LogRedactor([], "").Redact(text);

        Assert.DoesNotContain("12345", redacted);
        Assert.Contains("K70", redacted);
    }

    [Fact]
    public void TheBackupHoldsEverySavedFile()
    {
        string[] names = ["layers.chromatics4", "palette.chromatics4", "settings.chromatics4"];
        foreach (var name in names) File.WriteAllText(Path.Combine(_folder, name), name);

        var backup = FileOperationsHelper.BackUpUserFiles();

        Assert.Equal(names, Directory.GetFiles(backup).Select(Path.GetFileName).Order());
        Assert.All(names, name => Assert.Equal(name, File.ReadAllText(Path.Combine(backup, name))));
    }

    [Fact]
    public void SavedDevicesAreListedWithTheirLayersAndNames()
    {
        var names = new Dictionary<Guid, LoggedDevice> { [_device] = new("Wall", "Nanoleaf", "LedMatrix") };

        var saved = DeviceMatcher.SavedIn([MappingLayers.GetLayer(_layer)], names);

        Assert.Equal(new SavedDevice(_device, "LedMatrix", 1, "Wall", "Nanoleaf"), Assert.Single(saved));
    }
}
