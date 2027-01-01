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
