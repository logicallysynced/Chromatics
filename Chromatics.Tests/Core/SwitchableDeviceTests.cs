using Chromatics.Core;
using Chromatics.Core.Providers;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Devices;
using Chromatics.Layers;
using RGB.NET.Core;
using DeviceHelper = Chromatics.Helpers.DeviceHelper;

namespace Chromatics.Tests.Core;

[Collection("MappingLayers")]
public class SwitchableDeviceTests
{
    [Fact]
    public void EveryDeviceOfOurs_CanBeSwitched()
    {
        var ours = typeof(ISwitchableDevice).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && t.IsAssignableTo(typeof(IRGBDevice)))
            .ToArray();

        Assert.Equal(9, ours.Length);
        Assert.All(ours, t => Assert.True(t.IsAssignableTo(typeof(IOwnDevice)), t.Name));
    }

    [Fact]
    public async Task TurningADeviceOffAndOn_RestoresItAndThenPaintsItInFull()
    {
        var provider = new FakeProvider("Switched Board");
        var entry = new FakeEntry(provider).Entry;
        await DeviceProviders.Load(entry);
        var device = Assert.Single(provider.Open);
        var layer = Paint(device);
        try
        {
            await Wait.UntilAsync(() => !device.Hardware.Frames.IsEmpty);
            Assert.Empty(provider.Steps);

            RGBController.RemoveDevice(device);
            await Wait.UntilAsync(() => !provider.Steps.IsEmpty);
            Assert.Equal(["restore Switched Board paused"], provider.Steps);
            Assert.DoesNotContain(device, RGBController.GetLiveSurfaces().Devices);
            device.Hardware.Frames.Clear();

            RGBController.AddDevice(device);
            await Wait.UntilAsync(() => provider.Steps.Count == 2 && !device.Hardware.Frames.IsEmpty);
            Assert.Equal("wake Switched Board", provider.Steps.Last());
            // The colours did not change meanwhile, but the light shows something else by now.
            Assert.Equal([200, 200], device.Hardware.Frames.First());
        }
        finally
        {
            layer.Detach();
            await DeviceProviders.Unload(entry);
        }
    }

    [Fact]
    public async Task ADeviceThatStartsTurnedOff_IsPausedUntilItIsTurnedOn()
    {
        var provider = new FakeProvider("Sleeping Board");
        var entry = new FakeEntry(provider).Entry;
        var id = DeviceHelper.GenerateDeviceGuid("Sleeping Board");
        MappingLayers.SetDeviceDisabled(id, true);
        try
        {
            await DeviceProviders.Load(entry);
            var device = Assert.Single(provider.Open);
            Assert.True(device.IsPaused);
            Assert.False(RGBController.GetActiveDevices()[device]);
            Assert.DoesNotContain(device, RGBController.GetLiveSurfaces().Devices);
            Assert.Empty(provider.Steps);

            RGBController.AddDevice(device);
            await Wait.UntilAsync(() => !provider.Steps.IsEmpty);
            Assert.Equal(["wake Sleeping Board"], provider.Steps);
            Assert.True(RGBController.GetActiveDevices()[device]);
            Assert.False(MappingLayers.IsDeviceDisabled(id));
        }
        finally
        {
            await DeviceProviders.Unload(entry);
            MappingLayers.SetDeviceDisabled(id, false);
        }
    }

    // The provider pauses by name. The app numbers devices that share one.
    [Theory]
    [InlineData("Twin", false, true)]
    [InlineData("Twin1", true, false)]
    public async Task TurningOffOneOfTwoEqualDevices_LeavesTheOtherOn(string turnedOff, bool firstIsOn, bool secondIsOn)
    {
        var provider = new FakeProvider();
        provider.Plug("Twin", "port 1");
        provider.Plug("Twin", "port 2");
        var entry = new FakeEntry(provider).Entry;
        var id = DeviceHelper.GenerateDeviceGuid(turnedOff);
        MappingLayers.SetDeviceDisabled(id, true);
        try
        {
            await DeviceProviders.Load(entry);
            await Wait.UntilAsync(() => provider.Open.Count() == 2);

            var on = RGBController.GetLiveSurfaces().Devices;
            Assert.Equal([firstIsOn, secondIsOn], provider.Open.Select(d => !d.IsPaused));
            Assert.Equal([firstIsOn, secondIsOn], provider.Open.Select(d => on.Contains(d)));
        }
        finally
        {
            await DeviceProviders.Unload(entry);
            MappingLayers.SetDeviceDisabled(id, false);
        }
    }

    private static EffectLedGroup Paint(IRGBDevice device)
    {
        var group = new EffectLedGroup(RGBController.GetLiveSurfaces(), device.Leds)
        {
            Brush = new SolidColorBrush(Color.FromRgb(200, 0, 0)),
        };
        RGBController.GetLiveSurfaces().Update();
        return group;
    }
}
