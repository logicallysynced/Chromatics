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
    private readonly TestConfigFolder _config = new();
    private string _folder => _config.Path;
    private readonly Guid _device = Guid.NewGuid();
    private readonly int _layer;

    public SavedFilesTests()
    {
        ForgetUpgrades();
        _layer = MappingLayers.AddLayer(0, LayerType.DynamicLayer, _device, RGBDeviceType.LedMatrix, 0, 1, true,
            new Dictionary<int, LedId> { [0] = LedId.Custom1, [1] = LedId.Custom2, [2] = LedId.Custom9 }, false, LayerModes.None);
        MappingLayers.SetDeviceKeyPosition(_device, LedId.Custom1, 1, 1);
        MappingLayers.SetDeviceKeyPosition(_device, LedId.Custom2, 2, 2);
    }

    public void Dispose()
    {
        MappingLayers.RemoveLayer(_layer);
        MappingLayers.ClearDeviceLayoutOverrides(_device);
        foreach (var layer in MappingLayers.GetLayers().Keys) MappingLayers.RemoveLayer(layer);
        MappingLayers.ReplaceDeviceLayouts(null);
        MappingLayers.ReplaceDisabledDevices(null);
        MappingLayers.LiveDeviceTypes = MappingLayers.GetLiveDeviceTypes;
        ForgetUpgrades();
        _config.Dispose();
    }

    private static void ForgetUpgrades()
    {
        MappingLayers.ReplaceConvertedDevices(null);
        MappingLayers.ReplacePanelOrders(null);
        MappingLayers.ClearRegisteredChanges();
    }

    private static readonly DeviceChange _swap = new(RGBDeviceType.LedMatrix, OldNames.Art,
        new Dictionary<LedId, LedId> { [LedId.Custom1] = LedId.Custom2, [LedId.Custom2] = LedId.Custom1 });

    private static IEnumerable<LedId> LightsOf(Layer layer) => layer.deviceLeds.OrderBy(led => led.Key).Select(led => led.Value);

    private JObject SavedLayers() => JObject.Parse(File.ReadAllText(Path.Combine(_folder, "layers.chromatics4")));

    [Fact]
    public void ConvertingMovesLightsPositionsAndTypeOnlyOnce()
    {
        Assert.True(MappingLayers.ConvertDevice(_device, _swap));
        Assert.False(MappingLayers.ConvertDevice(_device, _swap));

        var layer = MappingLayers.GetLayer(_layer);
        Assert.Equal([LedId.Custom2, LedId.Custom1, LedId.Custom9], layer.deviceLeds.OrderBy(led => led.Key).Select(led => led.Value));
        Assert.Equal(OldNames.Art, layer.deviceType);
        Assert.Equal(1, MappingLayers.GetDeviceLayoutOverrides(_device)[LedId.Custom2].X);
        Assert.Equal(2, MappingLayers.GetDeviceLayoutOverrides(_device)[LedId.Custom1].X);
    }

    [Fact]
    public void ConvertingRedrawsTheDeviceAndCopesWithALayerWithoutLights()
    {
        var empty = MappingLayers.AddLayer(1, LayerType.EffectLayer, _device, RGBDeviceType.LedMatrix, 0, 1, true, null, false, LayerModes.None);

        MappingLayers.ConvertDevice(_device, _swap);

        Assert.True(MappingLayers.GetLayer(_layer).requestUpdate);
        Assert.Null(MappingLayers.GetLayer(empty).deviceLeds);
        Assert.Equal(OldNames.Art, MappingLayers.GetLayer(empty).deviceType);
    }

    [Fact]
    public void AMovedKeyPositionWinsOverAStaleOne()
    {
        var oneWay = _swap with { Changed = new Dictionary<LedId, LedId> { [LedId.Custom1] = LedId.Custom2 } };

        MappingLayers.ConvertDevice(_device, oneWay);

        Assert.Equal((LedId.Custom2, 1), (MappingLayers.GetDeviceLayoutOverrides(_device).Single().Key, MappingLayers.GetDeviceLayoutOverrides(_device).Single().Value.X));
    }

    // 4.4 keeps disabledDevices, but drops every field it does not know.
    [Fact]
    public void GoingBackTo44AndForwardAgainDoesNotConvertTwice()
    {
        var disabled = Guid.NewGuid();
        MappingLayers.ReplaceDisabledDevices([disabled]);
        MappingLayers.ConvertDevice(_device, _swap);
        MappingLayers.SaveMappings();
        var file = SavedLayers();
        file["schemaVersion"] = 8;
        file.Remove("convertedDevices");
        file.Remove("panelOrders");
        File.WriteAllText(Path.Combine(_folder, "layers.chromatics4"), file.ToString());

        Assert.True(MappingLayers.LoadMappings());

        Assert.False(MappingLayers.ConvertDevice(_device, _swap));
        Assert.False(MappingLayers.IsDeviceDisabled(MappingFileV3.MarkerFor(_device)));
        Assert.True(MappingLayers.IsDeviceDisabled(disabled));
    }

    [Fact]
    public void ADeviceWithoutLayersGetsNoMarker()
    {
        var bare = Guid.NewGuid();
        MappingLayers.ConvertDevice(bare, _swap);
        MappingLayers.SaveMappings();

        Assert.DoesNotContain(MappingFileV3.MarkerFor(bare), SavedLayers()["disabledDevices"]!.Select(id => (Guid)id));
    }

    // 4.4 refuses the whole file over a light name it does not know, and then
    // replaces it with defaults. It does read numbers.
    [Fact]
    public void KeyPositionsAreSavedAsNumbers()
    {
        MappingLayers.SetDeviceKeyPosition(_device, (LedId)0x00F00001, 3, 3);
        MappingLayers.SaveMappings();
        MappingLayers.ExportMappingsToPath(Path.Combine(_folder, "export.chromatics4"));

        string[] expected = [.. new[] { (int)LedId.Custom1, (int)LedId.Custom2, 0x00F00001 }.Select(id => id.ToString()).Order()];
        var exported = JObject.Parse(File.ReadAllText(Path.Combine(_folder, "export.chromatics4")));
        foreach (var file in new[] { SavedLayers(), exported })
            Assert.Equal(expected, ((JObject)file["deviceLayouts"]![_device.ToString()]!).Properties().Select(key => key.Name).Order());

        Assert.True(MappingLayers.LoadMappings());
        Assert.Equal(3, MappingLayers.GetDeviceLayoutOverrides(_device)[(LedId)0x00F00001].X);
    }

    // Versions before 4.5.43 lit W, A, S and D on AZERTY instead of the movement keys.
    [Theory]
    [InlineData(false, 9)]
    [InlineData(true, 9)]
    [InlineData(false, 10)]
    [InlineData(true, 10)]
    public void OnlyTheUntouchedOldMovementKeysOfAzertyAreCorrected(bool imported, int schema)
    {
        var old = LedKeyHelper.OldDefaultKeys_ReactiveWeather_AZERTY;
        var changed = new Dictionary<int, LedId>(old) { [1] = LedId.Keyboard_P };
        Add(1, DynamicLayerType.ReactiveWeatherHighlight, old);
        Add(2, DynamicLayerType.ReactiveWeatherHighlight, changed);
        Add(3, DynamicLayerType.Highlight, old);
        var file = Path.Combine(_folder, "old.chromatics4");

        MappingLayers.RemoveLayer(_layer);
        if (imported)
        {
            MappingLayers.ExportMappingsToPath(file);
            SetSchema(file);
            Import("old.chromatics4", _device, RGBDeviceType.Keyboard);
        }
        else
        {
            MappingLayers.SaveMappings();
            SetSchema(Path.Combine(_folder, "layers.chromatics4"));
            Assert.True(MappingLayers.LoadMappings());
        }

        // In a newer file the same keys are the user's own choice.
        Assert.Equal(schema < 10 ? LedKeyHelper.DefaultKeys_ReactiveWeather : old, KeysOf(1));
        Assert.Equal(changed, KeysOf(2));
        Assert.Equal(old, KeysOf(3));

        void SetSchema(string path)
        {
            var json = JObject.Parse(File.ReadAllText(path));
            Assert.Equal(11, (int)json["schemaVersion"]!);
            json["schemaVersion"] = schema;
            File.WriteAllText(path, json.ToString());
        }
        void Add(int zindex, DynamicLayerType type, Dictionary<int, LedId> keys) =>
            MappingLayers.AddLayer(zindex, LayerType.DynamicLayer, _device, RGBDeviceType.Keyboard, (int)type, zindex, true, new(keys), false, LayerModes.None);
        Dictionary<int, LedId> KeysOf(int zindex) =>
            MappingLayers.GetLayers().Values.Single(l => l.deviceType == RGBDeviceType.Keyboard && l.zindex == zindex).deviceLeds;
    }

    // Export, change the setup, import.
    private void Import(string name, Guid deviceId, RGBDeviceType type)
    {
        MappingLayers.RemoveLayer(_layer);
        MappingLayers.LiveDeviceTypes = () => new Dictionary<Guid, RGBDeviceType> { [deviceId] = type };
        Assert.True(MappingLayers.ImportMappingsFromPath(Path.Combine(_folder, name)));
    }

    [Fact]
    public void AnExportFrom44IsConvertedWhenImported()
    {
        MappingLayers.ExportMappingsToPath(Path.Combine(_folder, "old.chromatics4"));
        MappingLayers.RegisterChange(_device, _swap);
        MappingLayers.ConvertDevice(_device, _swap);

        Import("old.chromatics4", _device, OldNames.Art);

        var layer = Assert.Single(MappingLayers.GetLayers().Values);
        Assert.Equal([LedId.Custom2, LedId.Custom1, LedId.Custom9], LightsOf(layer));
        Assert.Equal((_device, OldNames.Art), (layer.deviceGuid, layer.deviceType));
        Assert.Equal(1, MappingLayers.GetDeviceLayoutOverrides(_device)[LedId.Custom2].X);
        Assert.Contains(_device.ToString(), SavedLayers()["convertedDevices"]!.Select(id => (string)id!));
    }

    [Fact]
    public void AnExportWith40LightsIsImportedAsItIs()
    {
        MappingLayers.RegisterChange(_device, _swap);
        MappingLayers.ConvertDevice(_device, _swap);
        MappingLayers.ExportMappingsToPath(Path.Combine(_folder, "new.chromatics4"));

        Import("new.chromatics4", _device, OldNames.Art);

        var layer = Assert.Single(MappingLayers.GetLayers().Values);
        Assert.Equal([LedId.Custom2, LedId.Custom1, LedId.Custom9], LightsOf(layer));
        Assert.Null(layer.lightIds);
        Assert.Equal(1, MappingLayers.GetDeviceLayoutOverrides(_device)[LedId.Custom2].X);
    }

    // A backup still says which device each layer belongs to.
    [Fact]
    public void ABackupFrom44IsConvertedWhenImported()
    {
        MappingLayers.SaveMappings();
        File.Copy(Path.Combine(_folder, "layers.chromatics4"), Path.Combine(_folder, "backup.chromatics4"));
        MappingLayers.RegisterChange(_device, _swap);
        MappingLayers.ConvertDevice(_device, _swap);

        Import("backup.chromatics4", _device, OldNames.Art);

        Assert.Equal([LedId.Custom2, LedId.Custom1, LedId.Custom9], LightsOf(Assert.Single(MappingLayers.GetLayers().Values)));
        Assert.Equal(1, MappingLayers.GetDeviceLayoutOverrides(_device)[LedId.Custom2].X);
    }

    [Fact]
    public void WithoutTheUpgradeImportsWorkAsBefore()
    {
        MappingLayers.ExportMappingsToPath(Path.Combine(_folder, "old.chromatics4"));

        Import("old.chromatics4", _device, RGBDeviceType.LedMatrix);

        Assert.Equal([LedId.Custom1, LedId.Custom2, LedId.Custom9], LightsOf(Assert.Single(MappingLayers.GetLayers().Values)));
    }

    [Fact]
    public void AReloadRemembersTheConversion()
    {
        MappingLayers.ConvertDevice(_device, _swap);
        MappingLayers.SaveMappings();
        ForgetUpgrades();

        Assert.True(MappingLayers.LoadMappings());

        Assert.False(MappingLayers.ConvertDevice(_device, _swap));
        Assert.Equal(LedId.Custom2, MappingLayers.GetLayer(_layer).deviceLeds[0]);
    }

    [Fact]
    public void WithoutAConvertedDeviceTheFileListsNone()
    {
        MappingLayers.SaveMappings();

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
        string[] names = ["devices.chromatics4", "effects.chromatics4", "layers.chromatics4", "palette.chromatics4", "settings.chromatics4"];
        foreach (var name in names) File.WriteAllText(Path.Combine(_folder, name), name);

        var backup = FileOperationsHelper.BackUpUserFiles();

        Assert.Equal(names, Directory.GetFiles(backup).Select(Path.GetFileName).Order());
        Assert.All(names, name => Assert.Equal(name, File.ReadAllText(Path.Combine(backup, name))));
    }

    [Fact]
    public void TwoBackupsInTheSameSecondBothWork()
    {
        File.WriteAllText(Path.Combine(_folder, "layers.chromatics4"), "x");

        var folders = Enumerable.Range(0, 3).Select(_ => FileOperationsHelper.BackUpUserFiles()).ToList();

        Assert.Equal(3, folders.Distinct().Count());
        Assert.All(folders, folder => Assert.True(File.Exists(Path.Combine(folder, "layers.chromatics4"))));
    }

    [Fact]
    public void AFailedBackupLeavesNothingBehind()
    {
        File.WriteAllText(Path.Combine(_folder, "layers.chromatics4"), "x");
        using var held = new FileStream(Path.Combine(_folder, "settings.chromatics4"), FileMode.Create, FileAccess.Write, FileShare.None);

        Assert.Null(FileOperationsHelper.BackUpUserFiles());
        Assert.Empty(Directory.GetDirectories(_folder));
    }

    [Fact]
    public void SavedDevicesAreListedWithTheirLayersAndNames()
    {
        var names = new Dictionary<Guid, LoggedDevice> { [_device] = new("Wall", "Nanoleaf", "LedMatrix") };

        var dimmed = Guid.NewGuid();

        var saved = DeviceMatcher.SavedIn([MappingLayers.GetLayer(_layer)], [_device, dimmed], names);

        Assert.Equal([new SavedDevice(_device, "LedMatrix", 1, "Wall", "Nanoleaf"), new SavedDevice(dimmed, "", 0)], saved);
    }
}
