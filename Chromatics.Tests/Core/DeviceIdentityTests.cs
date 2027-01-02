using Chromatics.Core;
using Chromatics.Core.Providers;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.ColorCorrections;
using Chromatics.Extensions.RGB.NET.Decorators;
using Chromatics.Layers;
using Chromatics.Models;
using Chromatics.ViewModels.Mapping;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System.Reflection;
using DeviceHelper = Chromatics.Helpers.DeviceHelper;

namespace Chromatics.Tests.Core;

// Layers are saved under a hash of the device name. A device that gets another
// one after a replug loses everything the user set up for it.
[Collection("MappingLayers")]
public class DeviceIdentityTests : IAsyncLifetime
{
    private readonly FakeProvider _provider = new() { IdIsPort = true };
    private readonly DeviceProviderEntry _entry;

    private readonly TestConfigFolder _config = new();

    public DeviceIdentityTests()
    {
        foreach (var name in new[] { "Pad", "Pad1", "Pad2", "Old Pad" }) MappingLayers.RemoveDevice(Id(name));
        RGBController.ForgetSavedDevices();
        _entry = new FakeEntry(_provider).Entry;
    }

    public async ValueTask InitializeAsync() => await DeviceProviders.Load(_entry);

    public async ValueTask DisposeAsync()
    {
        await DeviceProviders.Unload(_entry);
        RGBController.ForgetSavedDevices();
        _config.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task DevicesOfOneName_AreNumbered()
    {
        await PlugAsync("Pad", "a");
        await PlugAsync("Pad", "b");
        await PlugAsync("Pad", "c");

        Assert.Equal([Id("Pad"), Id("Pad1"), Id("Pad2")], [LiveId("a"), LiveId("b"), LiveId("c")]);
    }

    [Fact]
    public async Task ReplugInTheSamePort_KeepsTheIdNextToATwin()
    {
        await PlugAsync("Pad", "a");
        await PlugAsync("Pad", "b");

        await UnplugAsync("b");
        await PlugAsync("Pad", "b");
        await UnplugAsync("a");
        await PlugAsync("Pad", "a");

        Assert.Equal([Id("Pad"), Id("Pad1")], [LiveId("a"), LiveId("b")]);
    }

    [Fact]
    public async Task TwinsThatComeBackInAnotherOrder_KeepTheirIds()
    {
        await PlugAsync("Pad", "a");
        await PlugAsync("Pad", "b");
        await UnplugAsync("a");
        await UnplugAsync("b");

        await PlugAsync("Pad", "b");
        await PlugAsync("Pad", "a");

        Assert.Equal([Id("Pad"), Id("Pad1")], [LiveId("a"), LiveId("b")]);
    }

    [Fact]
    public async Task AfterARestart_TwinsKeepTheirIdsInAnyOrder()
    {
        await PlugAsync("Pad", "a");
        await PlugAsync("Pad", "b");
        await UnplugAsync("a");
        await UnplugAsync("b");
        RGBController.ForgetSavedDevices();

        await PlugAsync("Pad", "b");
        await PlugAsync("Pad", "a");

        Assert.Equal([Id("Pad"), Id("Pad1")], [LiveId("a"), LiveId("b")]);
    }

    // The same settings as the device the layers came from: brightness and whether it is on.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MatchingADevice_GivesItEverythingSavedForTheOldOne(bool oldOneWasOff)
    {
        var old = Id("Old Pad");
        var fresh = Id("Pad");
        var oldLayer = AddLayer(old);
        try
        {
            MappingLayers.SetDeviceBrightness(old, 70);
            MappingLayers.SetDeviceDisabled(old, oldOneWasOff);
            await PlugAsync("Pad", "a");
            var freshLayer = AddLayer(fresh);
            var device = Device("a")!;
            var group = new EffectLedGroup(RGBController.GetLiveSurfaces(), device.Leds);
            RGBController.GetLiveLayerGroups()[freshLayer] = [group];
            RGBController.RegisterTaggedEffect("title", fresh, new EffectLedGroup(RGBController.GetLiveSurfaces(), device.Leds));
            MappingLayers.GetLayer(oldLayer).requestUpdate = false;

            var question = Assert.Single(RGBController.GetDeviceQuestions());
            Assert.Equal(old, question.Saved.Guid);
            RGBController.MatchDevices(new Dictionary<Guid, string> { [old] = Assert.Single(question.Options).Id });

            Assert.Equal(old, RGBController.GetDeviceGuid(device));
            Assert.DoesNotContain(fresh, RGBController.GetLiveDevices().Keys);
            Assert.Equal([100, 70], device.ColorCorrections.Cast<BrightnessCorrection>().Select(c => c.BrightnessPercent));
            Assert.Equal(!oldOneWasOff, RGBController.GetActiveDevices()[device]);
            Assert.Equal(!oldOneWasOff, RGBController.GetLiveSurfaces().Devices.Contains(device));
            Assert.Equal(oldOneWasOff, ((FakeDevice)device).IsPaused);
            Assert.Equal(!oldOneWasOff, MappingLayers.GetLayer(oldLayer).requestUpdate);
            Assert.DoesNotContain(freshLayer, MappingLayers.GetLayers().Keys);
            Assert.DoesNotContain(freshLayer, RGBController.GetLiveLayerGroups().Keys);
            Assert.False(RGBController.HasActiveTaggedEffect("title"));
            Assert.Empty(RGBController.GetDeviceQuestions());
        }
        finally
        {
            RGBController.StopTaggedEffects("title");
            MappingLayers.RemoveDevice(old);
            MappingLayers.RemoveDevice(fresh);
        }
    }

    [Fact]
    public async Task Flashing_LeavesNothingBehind()
    {
        AddLayer(Id("Old Pad"));
        await PlugAsync("Pad", "a");
        var surface = RGBController.GetLiveSurfaces();
        var device = (FakeDevice)Device("a")!;
        var layer = new EffectLedGroup(surface, device.Leds) { Brush = new SolidColorBrush(Rgb.Of(40, 0, 0)) };

        var flash = RGBController.FlashAsync(RGBController.GetDeviceQuestions()[0].Options[0].Id);
        await Wait.UntilAsync(() => LastRed() == 255);
        await Wait.UntilAsync(() => LastRed() == 0);
        await Wait.For(flash);
        await Wait.UntilAsync(() => LastRed() == 40);
        layer.Detach();

        await Wait.For(RGBController.FlashAsync("not here"));
        MappingLayers.RemoveDevice(Id("Old Pad"));

        int LastRed()
        {
            surface.Update();
            return device.Hardware.Frames.LastOrDefault()?[0] ?? -1;
        }
    }

    // A light keeps its last colour until something paints it, so a stopped animation looked frozen.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StoppingAnEffect_ClearsItsLightsAndKeepsTheLayers(bool fromEffectsTab)
    {
        await PlugAsync("Pad", "a");
        await PlugAsync("Pad", "b");
        var surface = RGBController.GetLiveSurfaces();
        var effects = MappingLayers.AddLayer(1, LayerType.EffectLayer, Id("Pad"), RGBDeviceType.LedMatrix, 0, 1, true, [], false, LayerModes.None);
        var leds = Device("a")!.Leds.ToList();
        var layer = new EffectLedGroup(surface, [leds[0]]) { ZIndex = 1, Brush = new SolidColorBrush(Rgb.Of(40, 0, 0)) };
        try
        {
            Start("a");
            Start("b");
            surface.Update();
            Assert.Equal((200, 200, 200), (Red("a", 0), Red("a", 1), Red("b", 1)));

            if (fromEffectsTab) RGBController.StopTaggedEffects("title");
            else
            {
                MappingLayers.GetLayer(effects).Enabled = false;
                RGBController.SyncTaggedEffectsForDevice(Id("Pad"));
            }

            Assert.Equal((40, 0, fromEffectsTab ? 0 : 200), (Red("a", 0), Red("a", 1), Red("b", 1)));
            surface.Update();
            Assert.Equal((40, 0, fromEffectsTab ? 0 : 200), (Red("a", 0), Red("a", 1), Red("b", 1)));
        }
        finally
        {
            layer.Detach();
            RGBController.StopTaggedEffects("title");
            MappingLayers.RemoveLayer(effects);
        }

        void Start(string port) => RGBController.RegisterTaggedEffect("title", LiveId(port),
            new EffectLedGroup(surface, Device(port)!.Leds) { ZIndex = 1000, Brush = new SolidColorBrush(Rgb.Of(200, 0, 0)) });
        int Red(string port, int led) => (int)Math.Round(Device(port)!.Leds.ElementAt(led).Color.R * 255);
    }

    // Devices of providers that closed their connection come back as new objects.
    [Fact]
    public async Task TakingDevicesBack_RestartsTheStartupAnimation()
    {
        await PlugAsync("Pad", "a");
        await PlugAsync("Pad", "b");
        var before = Device("a");
        var host = (DeviceHost)typeof(RGBController).GetProperty("Devices", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        var loaded = typeof(RGBController).GetField("_loaded", BindingFlags.Static | BindingFlags.NonPublic)!;
        loaded.SetValue(null, true);
        try
        {
            RGBController.RunStartupEffects();
            await Wait.For(host.SetReleasedAsync(true));
            Assert.False(RGBController.HasActiveTaggedEffect("startup"));

            await Wait.For(host.SetReleasedAsync(false));
            await Wait.UntilAsync(() => Device("a") != null && Device("b") != null);
            Assert.NotSame(before, Device("a"));

            await Wait.UntilAsync(() =>
            {
                RGBController.GetLiveSurfaces().Update();
                return IsLit("a") && IsLit("b");
            });
        }
        finally
        {
            loaded.SetValue(null, false);
            await host.SetReleasedAsync(false);
            RGBController.StopTaggedEffects("startup");
        }

        bool IsLit(string port) => Device(port)!.Leds.Any(led => led.Color.R + led.Color.G + led.Color.B > 0);
    }

    [Fact]
    public async Task TurningEffectsBackOn_RestartsTheStartupAnimation()
    {
        await PlugAsync("Pad", "a");
        var effects = MappingLayers.AddLayer(1, LayerType.EffectLayer, Id("Pad"), RGBDeviceType.LedMatrix, 0, 1, true, [], false, LayerModes.None);
        var loaded = typeof(RGBController).GetField("_loaded", BindingFlags.Static | BindingFlags.NonPublic)!;
        loaded.SetValue(null, true);
        try
        {
            Set(true);
            Assert.True(RGBController.HasActiveTaggedEffect("startup"));
            Set(false);
            Assert.False(RGBController.HasActiveTaggedEffect("startup"));
            Set(true);
            Assert.True(RGBController.HasActiveTaggedEffect("startup"));
        }
        finally
        {
            loaded.SetValue(null, false);
            RGBController.StopTaggedEffects("startup");
            MappingLayers.RemoveLayer(effects);
        }

        void Set(bool on)
        {
            MappingLayers.GetLayer(effects).Enabled = on;
            RGBController.SyncTaggedEffectsForDevice(Id("Pad"));
        }
    }

    [Fact]
    public async Task Mappings_MarkUnpluggedDevicesAndFollowReplacedOnes()
    {
        await PlugAsync("Pad", "a");
        using var mappings = new MappingViewModel();
        Refresh();
        var item = mappings.Devices.Single(d => d.DeviceId == Id("Pad"));
        var drawn = Drawn();
        Assert.Equal("Pad", item.Label);

        await UnplugAsync("a");
        await Wait.UntilAsync(() => RGBController.GetLiveDevices().TryGetValue(Id("Pad"), out var d) && d.ConnectionState == DeviceConnectionState.Disconnected);
        Refresh();
        Assert.Equal("Pad (not connected)", item.Label);
        Assert.Same(drawn, Drawn());

        await PlugAsync("Pad", "a");
        Refresh();
        Assert.Equal("Pad", item.Label);
        Assert.Same(item, mappings.Devices.Single(d => d.DeviceId == Id("Pad")));
        Assert.NotSame(drawn, Drawn());
        mappings.SelectedDevice = item;
        Assert.Same(Drawn(), mappings.SelectedVirtualDevice);

        void Refresh() => mappings.RefreshDevices(RGBController.GetLiveDevices());
        VirtualDeviceViewModel Drawn() => mappings.VirtualDevices.Single(d => d.DeviceId == Id("Pad"));
    }

    [Fact]
    public async Task Identify_BlinksTheClickedLightOverEverythingUntilItIsOff()
    {
        await PlugAsync("Pad", "a");
        var surface = RGBController.GetLiveSurfaces();
        var leds = Device("a")!.Leds.ToList();
        using var mappings = new MappingViewModel();
        mappings.RefreshDevices(RGBController.GetLiveDevices());
        mappings.SelectedDevice = mappings.Devices.Single(d => d.DeviceId == Id("Pad"));
        var drawn = mappings.SelectedVirtualDevice!;
        var raid = new EffectLedGroup(surface, leds) { ZIndex = 700, Brush = new SolidColorBrush(Rgb.Of(40, 0, 0)) };
        try
        {
            Assert.True(drawn.CanIdentify);
            drawn.IsIdentifying = true;
            Assert.Equal((40, 40), Shown());

            drawn.InvokePickKey(leds[0].Id);
            Assert.Equal((255, 40), Shown());
            await Wait.UntilAsync(() => Shown() == (0, 40));
            await Wait.UntilAsync(() => Shown() == (255, 40));
            Assert.Equal(leds[0].Id, Assert.Single(drawn.Keycaps, k => k.IsBlinking).LedType);

            drawn.InvokePickKey(leds[1].Id);
            Assert.Equal((40, 255), Shown());
            Assert.Equal(leds[1].Id, Assert.Single(drawn.Keycaps, k => k.IsBlinking).LedType);
            Assert.DoesNotContain(drawn.Keycaps, k => k.IsEditing);

            drawn.InvokePickKey(leds[1].Id);
            Assert.True(drawn.IsIdentifying);
            Assert.Equal((40, 40), Shown());
            Assert.DoesNotContain(drawn.Keycaps, k => k.IsBlinking);

            var flash = RGBController.GetActivePalette().IdentifyFlash;
            var before = flash.Color;
            try
            {
                flash.Color = System.Drawing.Color.FromArgb(90, 0, 200);
                drawn.InvokePickKey(leds[1].Id);
                Assert.Equal((40, 90), Shown());
            }
            finally
            {
                flash.Color = before;
            }
            drawn.IsIdentifying = false;
            Assert.Equal((40, 40), Shown());
        }
        finally
        {
            raid.Detach();
        }

        (int, int) Shown()
        {
            surface.Update();
            return (Red(0), Red(1));
        }
        int Red(int led) => (int)Math.Round(leds[led].Color.R * 255);
    }

    [Theory]
    [InlineData("another device")]
    [InlineData("leaving the tab")]
    [InlineData("turned off")]
    [InlineData("unplugged")]
    [InlineData("closed")]
    public async Task Identify_StopsByItself(string reason)
    {
        await PlugAsync("Pad", "a");
        await PlugAsync("Pad", "b");
        var surface = RGBController.GetLiveSurfaces();
        var led = Device("a")!.Leds.First();
        var mappings = new MappingViewModel();
        mappings.RefreshDevices(RGBController.GetLiveDevices());
        mappings.SelectedDevice = mappings.Devices.Single(d => d.DeviceId == Id("Pad"));
        var drawn = mappings.SelectedVirtualDevice!;
        var below = new EffectLedGroup(surface, [led]) { Brush = new SolidColorBrush(Rgb.Of(40, 0, 0)) };
        try
        {
            drawn.IsIdentifying = true;
            drawn.InvokePickKey(led.Id);
            surface.Update();
            Assert.NotEqual(40, Red());

            switch (reason)
            {
                case "another device": mappings.SelectedDevice = mappings.Devices.Single(d => d.DeviceId == Id("Pad1")); break;
                case "leaving the tab": mappings.StopIdentifying(); break;
                case "turned off": mappings.IsSelectedDeviceEnabled = false; break;
                case "closed": mappings.Dispose(); break;
                case "unplugged":
                    await UnplugAsync("a");
                    await Wait.UntilAsync(() => RGBController.GetLiveDevices().TryGetValue(Id("Pad"), out var d) && d.ConnectionState == DeviceConnectionState.Disconnected);
                    mappings.RefreshDevices(RGBController.GetLiveDevices());
                    break;
            }

            Assert.False(drawn.IsIdentifying);
            Assert.Equal(reason is not ("turned off" or "unplugged"), drawn.CanIdentify);
            Assert.DoesNotContain(drawn.Keycaps, k => k.IsBlinking);
            if (reason is "unplugged" or "turned off") return;
            surface.Update();
            Assert.Equal(40, Red());
        }
        finally
        {
            below.Detach();
            mappings.Dispose();
            MappingLayers.SetDeviceDisabled(Id("Pad"), false);
        }

        int Red() => (int)Math.Round(led.Color.R * 255);
    }

    // Effects follow the positions the user dragged the keys to in the Mappings tab.
    [Fact]
    public async Task ASecondTwin_UsesItsOwnKeyPositions()
    {
        await PlugAsync("Pad", "a");
        await PlugAsync("Pad", "b");
        MappingLayers.SetDeviceKeyPosition(Id("Pad1"), LedId.Custom1, 0, 0);
        MappingLayers.SetDeviceKeyPosition(Id("Pad1"), LedId.Custom2, 0, 500);

        Assert.Equal(0, Rows("a"));
        Assert.True(Rows("b") > 0);

        int Rows(string port)
        {
            var group = new EffectLedGroup(RGBController.GetLiveSurfaces(), Device(port)!.Leds);
            try { return DeviceGridHelper.GetGrid(group).maxRow; }
            finally { group.Detach(); }
        }
    }

    // Only the keys the user moved are saved.
    [Fact]
    public async Task MovingOneKey_LeavesTheOthersInTheEffect()
    {
        await PlugAsync("Pad", "a");
        var leds = Device("a")!.Leds.ToList();
        MappingLayers.SetDeviceKeyPosition(Id("Pad"), leds[0].Id, 0, 300);

        var group = new EffectLedGroup(RGBController.GetLiveSurfaces(), leds);
        try
        {
            var (grid, maxRow, maxCol) = DeviceGridHelper.GetGrid(group);
            Assert.All(leds, l => Assert.True(grid.ContainsKey(l.Id), $"{l.Id} has no place"));
            Assert.Equal(maxRow, grid[leds[0].Id][0]);
            Assert.InRange(Math.Max(maxRow, maxCol), 1, leds.Count - 1);
        }
        finally { group.Detach(); }
    }

    [Fact]
    public async Task Brightness_IsThereOnceBeforeAndAfterAReplug()
    {
        MappingLayers.SetDeviceBrightness(Id("Pad"), 40);
        try
        {
            await PlugAsync("Pad", "a");
            AssertBrightness(40);

            await UnplugAsync("a");
            MappingLayers.SetDeviceBrightness(Id("Pad"), 70);
            await PlugAsync("Pad", "a");
            AssertBrightness(70);
        }
        finally
        {
            MappingLayers.SetDeviceBrightness(Id("Pad"), 100);
        }

        void AssertBrightness(int expected)
        {
            var corrections = Device("a")!.ColorCorrections.Cast<BrightnessCorrection>().ToList();
            Assert.Equal(2, corrections.Count);
            Assert.Same(BrightnessCorrection.Global, corrections[0]);
            Assert.Equal(expected, corrections[1].BrightnessPercent);
        }
    }

    // Layers collect their LEDs once, so they have to start over for a new device object.
    [Fact]
    public async Task LayersOfANewDevice_StartOver()
    {
        var mine = MappingLayers.AddLayer(1, LayerType.BaseLayer, Id("Pad"), RGBDeviceType.GameController, 0, 1, true, [], false, LayerModes.None);
        var other = MappingLayers.AddLayer(2, LayerType.BaseLayer, Id("Board"), RGBDeviceType.GameController, 0, 1, true, [], false, LayerModes.None);
        try
        {
            foreach (var layer in new[] { mine, other }) MappingLayers.GetLayer(layer).requestUpdate = false;

            await PlugAsync("Pad", "a");

            await Wait.UntilAsync(() => MappingLayers.GetLayer(mine).requestUpdate);
            Assert.False(MappingLayers.GetLayer(other).requestUpdate);
        }
        finally
        {
            MappingLayers.RemoveLayer(mine);
            MappingLayers.RemoveLayer(other);
        }
    }

    [Fact]
    public async Task TurningTheProviderOff_ForgetsItsDevices()
    {
        await PlugAsync("Pad", "a");
        var device = Device("a")!;

        await DeviceProviders.Unload(_entry);

        Assert.DoesNotContain(device, RGBController.GetLiveDevices().Values);
        Assert.DoesNotContain(device, RGBController.GetActiveDevices().Keys);
    }

    // Some decorators run with the surface, so they need more than their lights taken away.
    [Fact]
    public async Task RemovedDevice_StopsItsAnimation()
    {
        await PlugAsync("Pad", "a");
        var surface = RGBController.GetLiveSurfaces();
        var guid = LiveId("a");
        var running = Running();
        var group = new EffectLedGroup(surface, Device("a")!.Leds) { Brush = new SolidColorBrush(Rgb.Of(0, 0, 10)) };
        try
        {
            group.AddDecorator(new StarfieldDecorator(group, 1, 10, 500, [Rgb.Of(255, 0, 0)], surface, false, Rgb.Of(0, 0, 10)));
            RGBController.RegisterTaggedEffect("title", guid, group);
            Assert.Equal(running + 1, Running());

            await DeviceProviders.Unload(_entry);
            await Wait.UntilAsync(() => !RGBController.HasActiveTaggedEffect("title") && Running() == running);
        }
        finally
        {
            group.RemoveAllDecorators();
        }

        int Running() => ((Delegate?)typeof(RGBSurface).GetField("Updating", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(surface))?.GetInvocationList().Length ?? 0;
    }

    // Releasing the devices empties the list, and they come back in any order.
    [Theory]
    [InlineData("a")]
    [InlineData("b")]
    public async Task DevicesThatComeBack_KeepTheListAndTheSelection(string selected)
    {
        await PlugAsync("Pad", "a");
        await PlugAsync("Pad", "b");
        var all = RGBController.GetLiveDevices().Where(d => d.Value is FakeDevice).ToDictionary(d => d.Key, d => d.Value);
        var (first, second) = (LiveId("a"), LiveId("b"));
        var wanted = LiveId(selected);
        using var mappings = new MappingViewModel();
        mappings.RefreshDevices(all);
        var order = mappings.Devices.Select(d => d.DeviceId).ToList();
        Assert.Equal([first, second], order);
        mappings.SelectedDevice = mappings.Devices.Single(d => d.DeviceId == wanted);

        mappings.RefreshDevices(new Dictionary<Guid, IRGBDevice>());
        // What the list box does when its selected entry leaves.
        mappings.SelectedDevice = null!;
        mappings.RefreshDevices(new Dictionary<Guid, IRGBDevice> { [second] = all[second] });
        Assert.Equal(second, mappings.SelectedDevice!.DeviceId);
        mappings.RefreshDevices(all);

        Assert.Equal(wanted, mappings.SelectedDevice!.DeviceId);
        Assert.Equal(wanted, mappings.SelectedVirtualDevice!.DeviceId);
        Assert.Equal(order, mappings.Devices.Select(d => d.DeviceId));
    }

    [Fact]
    public async Task CopyingLayers_LightsWithoutAMatchCanBePicked()
    {
        await PlugAsync("Pad", "a");
        int id = MappingLayers.AddLayer(1, LayerType.DynamicLayer, Id("Old Pad"), RGBDeviceType.LedMatrix, 1, 1, true,
            new() { [1] = LedId.Custom1, [2] = LedId.Custom2 }, false, LayerModes.None);
        try
        {
            var window = new Chromatics.ViewModels.CopyLayersDialogViewModel(new Dictionary<Guid, IRGBDevice> { [Id("Pad")] = Device("a")! }, Id("Old Pad"));
            var row = Assert.Single(window.LayerRows);
            Assert.Equal("Highlight", row.DisplayName);
            Assert.Equal([LedId.Custom1, LedId.Custom2], window.AvailableDestLedIds);

            row.KeyMappings[0].DestinationLedId = null;
            Assert.DoesNotContain(LedId.Custom1, Assert.Single(window.BuildPlans()).Mapping);

            row.KeyMappings[0].DestinationLedId = LedId.Custom2;
            Assert.Equal(LedId.Custom2, Assert.Single(window.BuildPlans()).Mapping[LedId.Custom1]);
        }
        finally { MappingLayers.RemoveLayer(id); }
    }

    private static int AddLayer(Guid device) =>
        MappingLayers.AddLayer(1, LayerType.BaseLayer, device, RGBDeviceType.LedMatrix, 0, 1, true, [], false, LayerModes.None);

    private static Guid Id(string name) => DeviceHelper.GenerateDeviceGuid(name);

    private IRGBDevice? Device(string port) => RGBController.GetLiveDevices().Values
        .SingleOrDefault(d => d is FakeDevice fake && fake.DevicePath == port && d.ConnectionState == DeviceConnectionState.Connected);

    private Guid LiveId(string port) => RGBController.GetDeviceGuid(Device(port));

    private async Task PlugAsync(string name, string port)
    {
        _provider.Plug(name, port);
        await Wait.UntilAsync(() => Device(port) is { } device && RGBController.GetActiveDevices().ContainsKey(device));
    }

    private async Task UnplugAsync(string port)
    {
        _provider.Unplug(port);
        await Wait.UntilAsync(() => Device(port) == null);
    }
}
