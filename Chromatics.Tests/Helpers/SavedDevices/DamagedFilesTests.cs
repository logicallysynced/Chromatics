using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Helpers;
using Chromatics.Helpers.SavedDevices;
using Chromatics.Layers;
using Chromatics.Models;
using Newtonsoft.Json.Linq;
using RGB.NET.Core;

namespace Chromatics.Tests.Helpers.SavedDevices;

/// <summary>A file that cannot be read, or an import that cannot be used, must not cost the user anything.</summary>
[Collection("MappingLayers")]
public class DamagedFilesTests : IDisposable
{
    private readonly TestConfigFolder _config = new();
    private readonly Guid _left = Guid.NewGuid(), _right = Guid.NewGuid();

    public DamagedFilesTests() => Forget();

    public void Dispose()
    {
        Forget();
        MappingLayers.LiveDeviceTypes = MappingLayers.GetLiveDeviceTypes;
        _config.Dispose();
    }

    private static void Forget()
    {
        foreach (var layer in MappingLayers.GetLayers().Keys) MappingLayers.RemoveLayer(layer);
        MappingLayers.ReplaceDeviceLayouts(null);
        MappingLayers.ReplaceDeviceBrightness(null);
        MappingLayers.ReplaceDisabledDevices(null);
        MappingLayers.ReplaceConvertedDevices(null);
        MappingLayers.ClearRegisteredChanges();
    }

    private string PathOf(string name) => Path.Combine(_config.Path, name);
    private string[] SetAside(string name) => Directory.GetFiles(_config.Path, $"{name}_unreadable_*.chromatics4");

    private static int Add(Guid device, LayerType type, int zindex, params LedId[] leds) =>
        MappingLayers.AddLayer(zindex, type, device, RGBDeviceType.Keyboard, 0, zindex, true,
            leds.Select((led, i) => (led, i)).ToDictionary(x => x.i + 1, x => x.led), false, LayerModes.None);

    private static LedId KeyOf(Guid device, LayerType type) =>
        MappingLayers.GetLayers().Values.Single(l => l.deviceGuid == device && l.rootLayerType == type).deviceLeds[1];

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{ \"globalbrightness\": 4")]
    public void UnreadableSettingsAreKeptAndReplacedWithDefaults(string content)
    {
        File.WriteAllText(PathOf("settings.chromatics4"), content);

        Assert.Null(FileOperationsHelper.LoadSettings());

        Assert.Equal(content, File.ReadAllText(Assert.Single(SetAside("settings"))));
        Assert.False(File.Exists(PathOf("settings.chromatics4")));
    }

    [Fact]
    public void AnUnreadableLayerFileIsKept()
    {
        File.WriteAllText(PathOf("layers.chromatics4"), "{ broken");

        Assert.False(MappingLayers.LoadMappings());

        Assert.Equal("{ broken", File.ReadAllText(Assert.Single(SetAside("layers"))));
    }

    [Fact]
    public void AnUnreadablePaletteIsKept()
    {
        File.WriteAllText(PathOf("palette.chromatics4"), "");

        Assert.Null(FileOperationsHelper.LoadColorMappings());
        Assert.Single(SetAside("palette"));
    }

    [Fact]
    public void TwoDamagedFilesInTheSameSecondAreBothKept()
    {
        for (var i = 0; i < 2; i++)
        {
            File.WriteAllText(PathOf("settings.chromatics4"), "broken " + i);
            FileOperationsHelper.LoadSettings();
        }

        Assert.Equal(2, SetAside("settings").Length);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{ \"schemaVersion\": 10, \"layers\": {} }")]
    [InlineData("[]")]
    [InlineData("")]
    public void AFileWithoutLayersIsNotImported(string content)
    {
        var layer = Add(_left, LayerType.BaseLayer, 1, LedId.Keyboard_A);
        File.WriteAllText(PathOf("import.chromatics4"), content);

        Assert.False(FileOperationsHelper.ValidateLayerFile(PathOf("import.chromatics4")).valid);
        Assert.False(MappingLayers.ImportMappingsFromPath(PathOf("import.chromatics4")));
        Assert.NotNull(MappingLayers.GetLayer(layer));
    }

    [Fact]
    public void AnImportKeepsTheLayersOfDevicesThatAreNotInTheFile()
    {
        Add(_left, LayerType.BaseLayer, 1, LedId.Keyboard_A);
        MappingLayers.SaveMappings();
        File.Copy(PathOf("layers.chromatics4"), PathOf("import.chromatics4"));
        Forget();
        Add(_left, LayerType.BaseLayer, 1, LedId.Keyboard_B);
        Add(_right, LayerType.BaseLayer, 1, LedId.Keyboard_C);
        MappingLayers.LiveDeviceTypes = () => new Dictionary<Guid, RGBDeviceType> { [_left] = RGBDeviceType.Keyboard, [_right] = RGBDeviceType.Keyboard };

        Assert.True(MappingLayers.ImportMappingsFromPath(PathOf("import.chromatics4")));

        Assert.Equal(LedId.Keyboard_A, KeyOf(_left, LayerType.BaseLayer));
        Assert.Equal(LedId.Keyboard_C, KeyOf(_right, LayerType.BaseLayer));
    }

    [Fact]
    public void AnImportSavesABackupFirstAndRedrawsTheDevice()
    {
        var before = Add(_left, LayerType.BaseLayer, 1, LedId.Keyboard_A);
        MappingLayers.SaveMappings();
        File.Copy(PathOf("layers.chromatics4"), PathOf("import.chromatics4"));
        MappingLayers.LiveDeviceTypes = () => new Dictionary<Guid, RGBDeviceType> { [_left] = RGBDeviceType.Keyboard };

        Assert.True(MappingLayers.ImportMappingsFromPath(PathOf("import.chromatics4")));

        Assert.Single(Directory.GetFiles(_config.Path, "backup_layers_*.chromatics4"));
        var layer = Assert.Single(MappingLayers.GetLayers().Values);
        Assert.True(layer.requestUpdate);
        // The game loop only clears what the old layer painted when its id is gone.
        Assert.NotEqual(before, layer.layerID);
    }

    // Exported layers have no device, so both keyboards used to get all of them.
    [Fact]
    public void AnExportOfTwoKeyboardsGivesEachItsOwnLayers()
    {
        foreach (var (device, key) in new[] { (_left, LedId.Keyboard_L), (_right, LedId.Keyboard_R) })
        {
            Add(device, LayerType.BaseLayer, 1, key);
            Add(device, LayerType.EffectLayer, 2, key);
        }
        MappingLayers.ExportMappingsToPath(PathOf("export.chromatics4"));
        MappingLayers.LiveDeviceTypes = () => new Dictionary<Guid, RGBDeviceType> { [_right] = RGBDeviceType.Keyboard, [_left] = RGBDeviceType.Keyboard };

        Assert.True(MappingLayers.ImportMappingsFromPath(PathOf("export.chromatics4")));

        Assert.Equal(4, MappingLayers.CountLayers());
        Assert.Equal(LedId.Keyboard_L, KeyOf(_left, LayerType.BaseLayer));
        Assert.Equal(LedId.Keyboard_R, KeyOf(_right, LayerType.EffectLayer));
    }

    [Fact]
    public void OnAnotherPcEachKeyboardGetsOneSet()
    {
        foreach (var device in new[] { _left, _right }) Add(device, LayerType.BaseLayer, 1, LedId.Keyboard_A);
        MappingLayers.ExportMappingsToPath(PathOf("export.chromatics4"));
        Forget();
        Guid one = Guid.NewGuid(), two = Guid.NewGuid(), three = Guid.NewGuid();
        MappingLayers.LiveDeviceTypes = () => new[] { one, two, three }.ToDictionary(id => id, _ => RGBDeviceType.Keyboard);

        Assert.True(MappingLayers.ImportMappingsFromPath(PathOf("export.chromatics4")));

        foreach (var device in new[] { one, two, three }) Assert.Equal(LedId.Keyboard_A, KeyOf(device, LayerType.BaseLayer));
    }

    [Fact]
    public void AnOlderExportNeverGivesADeviceTwoBaseLayers()
    {
        foreach (var device in new[] { _left, _right }) Add(device, LayerType.BaseLayer, 1, LedId.Keyboard_A);
        MappingLayers.ExportMappingsToPath(PathOf("export.chromatics4"));
        var json = JObject.Parse(File.ReadAllText(PathOf("export.chromatics4")));
        foreach (var source in json.Descendants().OfType<JProperty>().Where(p => p.Name == "sourceDevice").ToList()) source.Remove();
        File.WriteAllText(PathOf("export.chromatics4"), json.ToString());
        Forget();
        MappingLayers.LiveDeviceTypes = () => new Dictionary<Guid, RGBDeviceType> { [_left] = RGBDeviceType.Keyboard };

        Assert.True(MappingLayers.ImportMappingsFromPath(PathOf("export.chromatics4")));

        Assert.Single(MappingLayers.GetLayers());
    }

    [Fact]
    public void TheSavedFileDoesNotNameTheSourceDevice()
    {
        Add(_left, LayerType.BaseLayer, 1, LedId.Keyboard_A);
        MappingLayers.ExportMappingsToPath(PathOf("export.chromatics4"));
        MappingLayers.SaveMappings();

        Assert.Contains("sourceDevice", File.ReadAllText(PathOf("export.chromatics4")));
        Assert.DoesNotContain("sourceDevice", File.ReadAllText(PathOf("layers.chromatics4")));
    }

    // An empty list would replace a good one, and the devices would lose their layers.
    [Fact]
    public void ADeviceListThatAnotherAppHasOpen_IsNotReadAsEmpty()
    {
        FileOperationsHelper.SaveDeviceRecords(new DeviceRecords { asked = true });
        using (File.Open(PathOf("devices.chromatics4"), FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Throws<IOException>(FileOperationsHelper.LoadDeviceRecords);

        Assert.True(FileOperationsHelper.LoadDeviceRecords().asked);
    }

    [Fact]
    public void ADamagedDeviceListIsKept()
    {
        File.WriteAllText(PathOf("devices.chromatics4"), "{ broken");

        Assert.Empty(FileOperationsHelper.LoadDeviceRecords().devices);
        Assert.Single(SetAside("devices"));
    }

    // From a newer version.
    [Fact]
    public void AnUnknownKindOfLayerBecomesAnEmptyDynamicLayer()
    {
        var id = Add(_left, LayerType.EffectLayer, 1, LedId.Keyboard_A);
        MappingLayers.SaveMappings();
        var file = JObject.Parse(File.ReadAllText(PathOf("layers.chromatics4")));
        foreach (var type in file.Descendants().OfType<JProperty>().Where(p => p.Name == "rootLayerType")) type.Value = 9;
        File.WriteAllText(PathOf("layers.chromatics4"), file.ToString());

        Assert.True(MappingLayers.LoadMappings());

        var layer = MappingLayers.GetLayer(id);
        Assert.Equal((LayerType.DynamicLayer, 0), (layer.rootLayerType, layer.layerTypeindex));
    }

    [Fact]
    public void APaletteThatCannotBeSaved_IsMigratedAgainNextTime()
    {
        FileOperationsHelper.SaveColorMappings(new PaletteColorModel());
        var settings = new SettingsModel { ffxivExpansion = 6.0 };

        using (File.Open(PathOf("palette.chromatics4"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Program.RunExpansionMigrationIfNeeded(settings);
        Assert.Equal(6.0, settings.ffxivExpansion);

        Program.RunExpansionMigrationIfNeeded(settings);
        Assert.Equal(7.0, settings.ffxivExpansion);
    }

    [Fact]
    public void ThePaletteMigrationKeepsTheUsersColours()
    {
        var palette = new PaletteColorModel();
        palette.BaseColor.Color = System.Drawing.Color.FromArgb(1, 2, 3);
        palette.MenuBase.Color = System.Drawing.Color.FromArgb(4, 5, 6);
        FileOperationsHelper.SaveColorMappings(palette);
        var settings = new SettingsModel { ffxivExpansion = 6.0 };

        try
        {
            Program.RunExpansionMigrationIfNeeded(settings);

            var saved = FileOperationsHelper.LoadColorMappings();
            Assert.Equal(System.Drawing.Color.FromArgb(1, 2, 3).ToArgb(), saved.BaseColor.Color.ToArgb());
            Assert.Equal(new PaletteColorModel().MenuBase.Color.ToArgb(), saved.MenuBase.Color.ToArgb());
            Assert.Equal(7.0, settings.ffxivExpansion);
        }
        finally
        {
            FileOperationsHelper.SaveColorMappings(new PaletteColorModel());
            RGBController.LoadColorPalette();
        }
    }

    [Fact]
    public void WithoutAPaletteTheMigrationWritesNone()
    {
        Program.RunExpansionMigrationIfNeeded(new SettingsModel { ffxivExpansion = 6.0 });

        Assert.False(File.Exists(PathOf("palette.chromatics4")));
    }

    [Fact]
    public void ASettingFromANewerVersionFallsBackToItsDefault()
    {
        var json = JObject.FromObject(new SettingsModel());
        json["systemLanguage"] = 99;
        json["systemTheme"] = 99;
        json["globalbrightness"] = 42;
        File.WriteAllText(PathOf("settings.chromatics4"), json.ToString());
        var before = AppSettings.GetSettings();

        try
        {
            Assert.True(AppSettings.LoadSettings());

            var settings = AppSettings.GetSettings();
            Assert.Equal((new SettingsModel().systemLanguage, new SettingsModel().systemTheme, 42),
                         (settings.systemLanguage, settings.systemTheme, settings.globalbrightness));
        }
        finally { AppSettings.SaveSettings(before); }
    }
}
