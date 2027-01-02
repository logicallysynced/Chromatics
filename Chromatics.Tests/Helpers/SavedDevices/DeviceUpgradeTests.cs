using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Helpers;
using Chromatics.Helpers.SavedDevices;
using Chromatics.Layers;
using RGB.NET.Core;
using System.Collections.Concurrent;

namespace Chromatics.Tests.Helpers.SavedDevices;

/// <summary>Whole launches, from the files 4.4 left to the files 4.0 writes.</summary>
[Collection("MappingLayers")]
public class DeviceUpgradeTests : IDisposable
{
    private const LedId F13 = (LedId)86;

    private readonly TestConfigFolder _config = new();
    private string _folder => _config.Path;

    private static readonly FoundDevice _keyboard =
        new("OpenRGB", "location:1", RGBDeviceType.Keyboard, "Maker", "Board", "Maker Board");
    private static readonly LedId[] _keys = [LedId.Keyboard_Custom1, F13, LedId.Keyboard_Custom2];

    public DeviceUpgradeTests()
    {
        Forget();
    }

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
        MappingLayers.ReplacePanelOrders(null);
        MappingLayers.ClearRegisteredChanges();
    }

    private static Guid N(string name) => Chromatics.Helpers.DeviceHelper.GenerateDeviceGuid(name);

    private static int AddLayer(Guid device, RGBDeviceType type, params LedId[] lights) =>
        MappingLayers.AddLayer(0, LayerType.DynamicLayer, device, type, 0, 1, true,
            lights.Select((light, i) => (light, i)).ToDictionary(pair => pair.i, pair => pair.light), false, LayerModes.None);

    private static IEnumerable<LedId> Lights(Guid device) =>
        MappingLayers.GetLayers().Values.Single(layer => layer.deviceGuid == device).deviceLeds.OrderBy(led => led.Key).Select(led => led.Value);

    private static DeviceUpgrade Launch()
    {
        MappingLayers.SaveMappings();
        Forget();
        Assert.True(MappingLayers.LoadMappings());
        return new DeviceUpgrade([]);
    }

    private string[] Backups() => Directory.GetDirectories(_folder, "backup_*");

    // RGB.NET sorts Nanoleaf panels, ours are in the order they were added.
    [Fact]
    public void OurOwnDevices_KeepTheirLightsAndCanStillBeConvertedLater()
    {
        AddLayer(N("Wall"), RGBDeviceType.LedMatrix, LedId.Custom1, LedId.Custom2);
        var wall = new FoundDevice("Nanoleaf", "serial:1", RGBDeviceType.LedMatrix, "Nanoleaf", "Shapes", "Wall") { IsOurs = true };

        Assert.Equal(N("Wall"), Launch().Add(wall, [LedId.Custom1, LedId.Custom2, LedId.Custom3]));

        Assert.Equal([LedId.Custom1, LedId.Custom2], Lights(N("Wall")));
        Assert.Empty(Backups());

        var bulb = new FoundDevice("LIFX", "1", RGBDeviceType.LedController, "LIFX", "Bulb", "Bulb") { IsOurs = true };
        Launch().Add(bulb, [LedId.Custom1]);
        Assert.False(MappingLayers.IsConverted(N("Wall")) || MappingLayers.IsConverted(N("Bulb")));
    }

    private static readonly FoundDevice _alienware =
        new("Alienware", "1", RGBDeviceType.Keyboard, "Alienware", "Keys", "Keys") { IsOurs = true, EarlierLights = [LedId.Keyboard_A, LedId.Keyboard_B, LedId.Keyboard_PrintScreen] };
    private static readonly LedId[] _alienwareKeys = [LedId.Keyboard_Function, LedId.Keyboard_A, LedId.Keyboard_B];

    // Its new keys would stay dark, and the Mappings tab does not show all of them.
    [Fact]
    public void ALayerOfAWholeKeyboardGetsItsNewKeysOnce()
    {
        AddLayer(N("Keys"), RGBDeviceType.Keyboard, LedId.Keyboard_PrintScreen, LedId.Keyboard_B, LedId.Keyboard_A);

        Launch().Add(_alienware, _alienwareKeys);

        Assert.Equal([LedId.Keyboard_B, LedId.Keyboard_A, LedId.Keyboard_Function], Lights(N("Keys")));
        Assert.Single(Backups());

        // The user takes one out again.
        MappingLayers.GetLayers().Values.Single().deviceLeds = new() { [0] = LedId.Keyboard_A, [1] = LedId.Keyboard_B };
        Launch().Add(_alienware, _alienwareKeys);
        Assert.Equal([LedId.Keyboard_A, LedId.Keyboard_B], Lights(N("Keys")));
        Assert.Single(Backups());
    }

    [Fact]
    public void ALayerOfSomeKeysKeepsThem()
    {
        AddLayer(N("Keys"), RGBDeviceType.Keyboard, LedId.Keyboard_PrintScreen, LedId.Keyboard_A);

        Launch().Add(_alienware, _alienwareKeys);

        Assert.Equal([LedId.Keyboard_PrintScreen, LedId.Keyboard_A], Lights(N("Keys")));
        Assert.Empty(Backups());
    }

    [Fact]
    public void AnImportedLayerOfAWholeKeyboardGetsItsNewKeysToo()
    {
        AddLayer(N("Keys"), RGBDeviceType.Keyboard, LedId.Keyboard_PrintScreen, LedId.Keyboard_A, LedId.Keyboard_B);
        MappingLayers.SaveMappings();
        var file = Path.Combine(_folder, "old.chromatics4");
        Assert.True(MappingLayers.ExportMappingsToPath(file));
        Launch().Add(_alienware, _alienwareKeys);

        MappingLayers.LiveDeviceTypes = () => new Dictionary<Guid, RGBDeviceType> { [N("Keys")] = RGBDeviceType.Keyboard };
        Assert.True(MappingLayers.ImportMappingsFromPath(file));

        Assert.Equal([LedId.Keyboard_A, LedId.Keyboard_B, LedId.Keyboard_Function], Lights(N("Keys")));
    }

    private static readonly FoundDevice _lighting =
        new("DynamicLighting", "1", RGBDeviceType.Keyboard, "Maker", "Lighting", "Lighting") { IsOurs = true };
    private static readonly Dictionary<LedId, LedId> _azerty = new()
    {
        [LedId.Keyboard_A] = LedId.Keyboard_Q, [LedId.Keyboard_Q] = LedId.Keyboard_A,
        [LedId.Keyboard_Z] = LedId.Keyboard_W, [LedId.Keyboard_W] = LedId.Keyboard_Z,
    };

    // 4.4 named the keys of a Dynamic Lighting keyboard by their letter.
    [Fact]
    public void LayersOfADynamicLightingKeyboardFollowTheirKeysOnce()
    {
        AddLayer(N("Lighting"), RGBDeviceType.Keyboard, LedId.Keyboard_A, LedId.Keyboard_Z, LedId.Keyboard_E);

        for (var launch = 0; launch < 3; launch++)
        {
            Launch().Add(_lighting with { MovedKeys = _azerty }, [LedId.Keyboard_Q]);
            Assert.Equal([LedId.Keyboard_Q, LedId.Keyboard_W, LedId.Keyboard_E], Lights(N("Lighting")));
        }
        Assert.Single(Backups());
    }

    [Fact]
    public void AnotherWindowsLayoutLaterDoesNotMoveLayers()
    {
        AddLayer(N("Lighting"), RGBDeviceType.Keyboard, LedId.Keyboard_A, LedId.Keyboard_Z);

        Launch().Add(_lighting, [LedId.Keyboard_A]);
        Launch().Add(_lighting with { MovedKeys = _azerty }, [LedId.Keyboard_A]);

        Assert.Equal([LedId.Keyboard_A, LedId.Keyboard_Z], Lights(N("Lighting")));
    }

    // Loading already turned the old default into the movement keys.
    [Fact]
    public void TheMovementKeysOfADynamicLightingKeyboardAreNotMovedTwice()
    {
        MappingLayers.AddLayer(0, LayerType.DynamicLayer, N("Lighting"), RGBDeviceType.Keyboard, (int)DynamicLayerType.ReactiveWeatherHighlight, 1, true,
            new(LedKeyHelper.DefaultKeys_ReactiveWeather), false, LayerModes.None);

        Launch().Add(_lighting with { MovedKeys = _azerty }, [LedId.Keyboard_Q]);

        Assert.Equal(LedKeyHelper.DefaultKeys_ReactiveWeather.OrderBy(k => k.Key).Select(k => k.Value), Lights(N("Lighting")));
    }

    [Fact]
    public void LayersAreConvertedOnceAndBackedUpFirst()
    {
        AddLayer(N("Maker Board"), RGBDeviceType.Keyboard, LedId.Keyboard_Custom1, LedId.Keyboard_Custom2, LedId.Keyboard_Custom3);
        var before = File.Exists(Path.Combine(_folder, "layers.chromatics4"));
        Assert.False(before);

        for (var launch = 0; launch < 3; launch++)
        {
            var upgrade = Launch();
            Assert.Equal(N("Maker Board"), upgrade.Add(_keyboard, _keys));
            Assert.Equal(_keys, Lights(N("Maker Board")));
            upgrade.Add(_keyboard, _keys);
            Assert.Equal(_keys, Lights(N("Maker Board")));
        }

        var backup = File.ReadAllText(Path.Combine(Assert.Single(Backups()), "layers.chromatics4"));
        Assert.DoesNotContain("convertedDevices", backup);
    }

    // The app can close at any moment after this.
    [Fact]
    public void AConversionIsOnDiskBeforeAddReturns()
    {
        AddLayer(N("Maker Board"), RGBDeviceType.Keyboard, LedId.Keyboard_Custom2);

        Launch().Add(_keyboard, _keys);

        Assert.Contains("convertedDevices", File.ReadAllText(Path.Combine(_folder, "layers.chromatics4")));
        Assert.Equal(N("Maker Board"), Assert.Single(FileOperationsHelper.LoadDeviceRecords().devices).guid);
    }

    // Its layers were made with 4.0 ids, so a later launch must not convert them.
    [Fact]
    public void ADeviceFirstSeenOn40IsNeverConverted()
    {
        var guid = Launch().Add(_keyboard, _keys);
        AddLayer(guid, RGBDeviceType.Keyboard, _keys);

        Assert.Equal(guid, Launch().Add(_keyboard, _keys));

        Assert.Equal(_keys, Lights(guid));
        Assert.Empty(Backups());
    }

    [Fact]
    public void DeviceWithoutLayers_IsNamedOnlyUntilItHasSome()
    {
        var hints = new ConcurrentQueue<string>();
        OnConsoleLoggedEventHandler listen = (_, e) => { if (e.Message.Contains("has no saved layers of its own")) hints.Enqueue(e.Message); };
        Logger.OnConsoleLogged += listen;
        try
        {
            AddLayer(N("Old Board"), RGBDeviceType.Keyboard, LedId.Keyboard_Custom1);
            Launch().AskLater();
            var guid = Launch().Add(_keyboard, _keys);
            Assert.Single(hints);

            AddLayer(guid, RGBDeviceType.Keyboard, _keys);
            for (var launch = 0; launch < 2; launch++) Assert.Equal(guid, Launch().Add(_keyboard, _keys));

            Assert.Single(hints);
        }
        finally { Logger.OnConsoleLogged -= listen; }
    }

    [Fact]
    public void WithoutABackupNothingIsConverted()
    {
        AddLayer(N("Maker Board"), RGBDeviceType.Keyboard, LedId.Keyboard_Custom2);
        var upgrade = Launch();
        using (new FileStream(Path.Combine(_folder, "settings.chromatics4"), FileMode.Create, FileAccess.Write, FileShare.None))
            upgrade.Add(_keyboard, _keys);

        Assert.Equal([LedId.Keyboard_Custom2], Lights(N("Maker Board")));
        Assert.False(MappingLayers.IsConverted(N("Maker Board")));

        Launch().Add(_keyboard, _keys);
        Assert.Equal([F13], Lights(N("Maker Board")));
    }

    [Fact]
    public void AnsweringReplacesTheNewDevicesOwnLayers()
    {
        AddLayer(N("Old board"), RGBDeviceType.Keyboard, LedId.Keyboard_Custom2);
        var upgrade = Launch();
        var own = upgrade.Add(_keyboard, _keys);
        AddLayer(own, RGBDeviceType.Keyboard, LedId.Keyboard_A);
        Assert.True(upgrade.ShouldAsk);

        var move = Assert.Single(upgrade.Answer(new Dictionary<Guid, string> { [N("Old board")] = upgrade.Questions()[0].Options[0].Id }));

        Assert.Equal((own, N("Old board")), (move.From, move.To));
        Assert.Equal([F13], Lights(N("Old board")));
        Assert.DoesNotContain(MappingLayers.GetLayers().Values, layer => layer.deviceGuid == own);
        Assert.Single(Backups());

        var next = Launch();
        Assert.Equal(N("Old board"), next.Add(_keyboard, _keys));
        Assert.Equal([F13], Lights(N("Old board")));
        Assert.Empty(next.Questions());
    }

    // The window does not open again by itself, so the log says where to find it.
    [Fact]
    public void ANewDeviceAfterTheWindow_IsPointedOutOnce()
    {
        using var log = new ConsoleLog();
        AddLayer(N("Old board"), RGBDeviceType.Keyboard, LedId.Keyboard_Custom2);
        var upgrade = Launch();
        upgrade.Add(_keyboard, _keys);
        Assert.DoesNotContain(log.Lines, IsHint);

        upgrade.AskLater();
        var second = _keyboard with { HardwareKey = "location:2", Name = "Second Board", Model = "Second", Location = "2" };
        upgrade.Add(second, _keys);
        upgrade.Add(second, _keys);
        Assert.Single(log.Lines, IsHint);

        static bool IsHint(string line) => line.Contains("Match devices");
    }

    [Fact]
    public void AskMeLaterIsRememberedAndKeepsTheLayers()
    {
        AddLayer(N("Old board"), RGBDeviceType.Keyboard, LedId.Keyboard_Custom2);
        var upgrade = Launch();
        upgrade.Add(_keyboard, _keys);
        upgrade.AskLater();

        var next = Launch();
        next.Add(_keyboard, _keys);

        Assert.False(next.ShouldAsk);
        Assert.Single(next.Questions());
        Assert.Equal([LedId.Keyboard_Custom2], Lights(N("Old board")));
    }

    // Importing a file removes layers of devices that are not connected.
    [Fact]
    public void LayersThatAreGoneAreNotOffered()
    {
        var old = AddLayer(N("Old board"), RGBDeviceType.Keyboard, LedId.Keyboard_Custom2);
        var upgrade = Launch();
        upgrade.Add(_keyboard, _keys);

        MappingLayers.RemoveLayer(old);

        Assert.Empty(upgrade.Questions());
        Assert.False(upgrade.ShouldAsk);
    }

    [Fact]
    public void ABrightnessWithoutLayersStaysWithItsDevice()
    {
        MappingLayers.ReplaceDeviceBrightness(new Dictionary<Guid, int> { [N("Maker Board1")] = 40 });
        AddLayer(N("Maker Board"), RGBDeviceType.Keyboard, LedId.Keyboard_A);
        var upgrade = Launch();

        upgrade.Add(_keyboard, _keys);

        Assert.Equal(N("Maker Board1"), upgrade.Add(_keyboard with { HardwareKey = "location:2" }, _keys));
    }

    private static FoundDevice Wall(params int[] panels) =>
        new("Nanoleaf", "serial:1", OldNames.Art, "Nanoleaf", "Shapes", "Wall") { SavedName = "Wall", SavedPanels = [30, 10, 20], Panels = panels };

    private static LedId[] Panels(int count) => [.. Enumerable.Range(0, count).Select(i => LedId.Custom1 + i)];

    // The layer lights panels 30 and 20, whatever number 4.0 gives them.
    [Fact]
    public void NanoleafLayersFollowTheirPanelsAsTheWallChanges()
    {
        AddLayer(N("Wall"), RGBDeviceType.LedMatrix, LedId.Custom1, LedId.Custom3);

        Launch().Add(Wall(10, 20, 30), Panels(3));
        Assert.Equal([LedId.Custom3, LedId.Custom2], Lights(N("Wall")));

        Launch().Add(Wall(10, 30), Panels(2));
        Assert.Equal([LedId.Custom2, LedId.Custom3], Lights(N("Wall")));

        Launch().Add(Wall(5, 10, 20, 30), Panels(4));
        Assert.Equal([LedId.Custom4, LedId.Custom3], Lights(N("Wall")));
    }

    [Fact]
    public void ALostPanelOrderLeavesConvertedLayersAlone()
    {
        AddLayer(N("Wall"), RGBDeviceType.LedMatrix, LedId.Custom1, LedId.Custom3);
        Launch().Add(Wall(10, 20, 30), Panels(3));
        MappingLayers.ReplacePanelOrders(null);

        Launch().Add(Wall(10, 20, 30), Panels(3));

        Assert.Equal([LedId.Custom3, LedId.Custom2], Lights(N("Wall")));
        Assert.Equal([10, 20, 30], MappingLayers.GetPanelOrder(N("Wall")));
    }

    [Fact]
    public void AWallWhoseLightsDoNotFitIsTriedAgainNextTime()
    {
        AddLayer(N("Wall"), RGBDeviceType.LedMatrix, LedId.Custom1, LedId.Custom3);

        Launch().Add(Wall(10, 20, 30), Panels(4));
        Assert.Equal([LedId.Custom1, LedId.Custom3], Lights(N("Wall")));

        Launch().Add(Wall(10, 20, 30), Panels(3));
        Assert.Equal([LedId.Custom3, LedId.Custom2], Lights(N("Wall")));
    }

    // Each provider loads on a thread of its own, and the app saves while they do.
    [Fact]
    public void ManyDevicesAtOnceAllKeepTheirLayers()
    {
        for (var i = 0; i < 24; i++) AddLayer(N("Maker B" + i), RGBDeviceType.Keyboard, LedId.Keyboard_Custom2);
        var upgrade = Launch();

        Parallel.For(0, 24, i =>
        {
            upgrade.Add(_keyboard with { HardwareKey = "location:" + i, Model = "B" + i, Name = "Maker B" + i }, _keys);
            MappingLayers.SaveMappings();
        });

        Launch();
        Assert.All(Enumerable.Range(0, 24), i => Assert.Equal([F13], Lights(N("Maker B" + i))));
        Assert.Equal(24, FileOperationsHelper.LoadDeviceRecords().devices.Count);
        Assert.Single(Backups());
    }
}
