using Chromatics.Core;
using Chromatics.Core.Providers;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.ColorCorrections;
using Chromatics.Layers;
using Chromatics.Models;
using Chromatics.Tests.Effects;
using RGB.NET.Core;
using RGB.NET.Devices.Debug;
using DeviceHelper = Chromatics.Helpers.DeviceHelper;

namespace Chromatics.Tests.Core;

// Layers are saved under a hash of the device name. A device that gets another
// one after a replug loses everything the user set up for it.
[Collection("MappingLayers")]
public class DeviceIdentityTests : IAsyncLifetime
{
    private readonly FakeProvider _provider = new() { IdIsPort = true };
    private readonly DeviceProviderEntry _entry;

    // Ids are remembered for as long as the app runs, so every test has ports of its own.
    private readonly string _ports = Guid.NewGuid().ToString("N");

    public DeviceIdentityTests() => _entry = new FakeEntry(_provider).Entry;

    public async ValueTask InitializeAsync() => await DeviceProviders.Load(_entry);

    public async ValueTask DisposeAsync()
    {
        await DeviceProviders.Unload(_entry);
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
    public async Task MovingToAnotherPort_KeepsTheId()
    {
        await PlugAsync("Pad", "a");
        await UnplugAsync("a");
        await PlugAsync("Pad", "b");

        Assert.Equal(Id("Pad"), LiveId("b"));
    }

    [Fact]
    public async Task ADeviceWhosePlaceWasTaken_GetsTheNextNumber()
    {
        await PlugAsync("Pad", "a");
        await UnplugAsync("a");
        await PlugAsync("Pad", "b");
        await PlugAsync("Pad", "a");

        Assert.Equal([Id("Pad1"), Id("Pad")], [LiveId("a"), LiveId("b")]);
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

    // RGB.NET brings back the same object for most vendors, still set up for the
    // id it had before. Two providers can report devices of the same name.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReturningAfterATwinTookItsPlace_GoesByTheNewId(bool newIdIsOff)
    {
        var vendor = Vendor("x");
        var otherVendor = Vendor("y");
        var entry = new FakeEntry(() => vendor).Entry;
        var otherEntry = new FakeEntry(() => otherVendor).Entry;
        var board = TestBoard.OneKey();
        var first = vendor.SimulateArrive(board, "a");
        await DeviceProviders.Load(entry);
        await Wait.UntilAsync(() => RGBController.GetActiveDevices().Keys.Any(d => d.Id == first));
        var device = RGBController.GetActiveDevices().Keys.Single(d => d.Id == first);
        var name = DeviceHelper.IdentityName(device.DeviceInfo);
        var layer = MappingLayers.AddLayer(1, LayerType.BaseLayer, Id(name + "1"), RGBDeviceType.Keyboard, 0, 1, true, [], false, LayerModes.None);
        try
        {
            Assert.Equal(Id(name), RGBController.GetDeviceGuid(device));
            MappingLayers.SetDeviceBrightness(Id(name), 40);
            MappingLayers.SetDeviceBrightness(Id(name + "1"), 70);
            MappingLayers.SetDeviceDisabled(Id(name + "1"), newIdIsOff);
            MappingLayers.GetLayer(layer).requestUpdate = false;

            vendor.SimulateDepart(first);
            await Wait.UntilAsync(() => device.ConnectionState == DeviceConnectionState.Disconnected);
            var twin = otherVendor.SimulateArrive(board, "a");
            await DeviceProviders.Load(otherEntry);
            await Wait.UntilAsync(() => RGBController.GetActiveDevices().Keys.Any(d => d.Id == twin));
            vendor.SimulateArrive(board, "a");
            await Wait.UntilAsync(() => RGBController.GetDeviceGuid(device) == Id(name + "1")
                && RGBController.GetActiveDevices()[device] == !newIdIsOff
                && MappingLayers.GetLayer(layer).requestUpdate == !newIdIsOff);

            Assert.Equal([100, 70], device.ColorCorrections.Cast<BrightnessCorrection>().Select(c => c.BrightnessPercent));
            Assert.Equal(!newIdIsOff, RGBController.GetLiveSurfaces().Devices.Contains(device));
        }
        finally
        {
            MappingLayers.RemoveLayer(layer);
            MappingLayers.SetDeviceBrightness(Id(name), 100);
            MappingLayers.SetDeviceBrightness(Id(name + "1"), 100);
            MappingLayers.SetDeviceDisabled(Id(name + "1"), false);
            await DeviceProviders.Unload(entry);
            await DeviceProviders.Unload(otherEntry);
        }

        DebugDeviceProvider Vendor(string name) => new(new DebugDeviceProviderOptions
        {
            Name = _ports + name,
            Watch = { Debounce = TimeSpan.FromMilliseconds(10) },
        });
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

    private static Guid Id(string name) => DeviceHelper.GenerateDeviceGuid(name);

    private IRGBDevice? Device(string port) => RGBController.GetLiveDevices().Values
        .SingleOrDefault(d => d is FakeDevice fake && fake.DevicePath == _ports + port && d.ConnectionState == DeviceConnectionState.Connected);

    private Guid LiveId(string port) => RGBController.GetDeviceGuid(Device(port));

    private async Task PlugAsync(string name, string port)
    {
        _provider.Plug(name, _ports + port);
        await Wait.UntilAsync(() => Device(port) is { } device && RGBController.GetActiveDevices().ContainsKey(device));
    }

    private async Task UnplugAsync(string port)
    {
        _provider.Unplug(_ports + port);
        await Wait.UntilAsync(() => Device(port) == null);
    }
}
