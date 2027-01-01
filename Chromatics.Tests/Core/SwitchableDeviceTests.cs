using System.Reflection;
using System.Runtime.CompilerServices;
using Chromatics.Core;
using Chromatics.Core.Providers;
using Chromatics.Extensions.RGB.NET.Devices;
using Chromatics.Layers;
using RGB.NET.Core;
using DeviceHelper = Chromatics.Helpers.DeviceHelper;

namespace Chromatics.Tests.Core;

[Collection("MappingLayers")]
public class SwitchableDeviceTests
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static readonly Type[] _ourDevices = typeof(ISwitchableDevice).Assembly.GetTypes()
        .Where(t => !t.IsAbstract && t.IsAssignableTo(typeof(IRGBDevice)))
        .ToArray();

    public static TheoryData<string> OurDevices() => [.. _ourDevices.Select(t => t.Name)];

    [Fact]
    public void EveryDeviceOfOurs_CanBeSwitched()
    {
        Assert.Equal(9, _ourDevices.Length);
        Assert.All(_ourDevices, t => Assert.True(t.IsAssignableTo(typeof(ISwitchableDevice)), t.Name));
    }

    // Built without their constructors, because those need hardware.
    [Theory]
    [MemberData(nameof(OurDevices))]
    public void Resume_OpensTheQueueThatPauseClosed(string name)
    {
        var type = _ourDevices.Single(t => t.Name == name);
        var device = (ISwitchableDevice)RuntimeHelpers.GetUninitializedObject(type);
        var queueField = type.GetField("_updateQueue", Hidden)!;
        var queue = RuntimeHelpers.GetUninitializedObject(queueField.FieldType);
        queueField.SetValue(device, queue);
        var guard = queueField.FieldType.GetField("_lock", Hidden);
        guard?.SetValue(queue, Activator.CreateInstance(guard.FieldType));
        var closed = queueField.FieldType.GetField("_perDeviceDisable", Hidden)!;

        device.Pause();
        Assert.True((bool)closed.GetValue(queue)!);

        device.Resume();
        Assert.False((bool)closed.GetValue(queue)!);
    }

    [Fact]
    public async Task TurningADeviceOffAndOn_CallsEachStepInOrder()
    {
        var device = new SwitchedDevice("Switched Board");
        var entry = new FakeEntry(new FakeProvider("Switched Board") { Device = device }).Entry;
        await DeviceProviders.Load(entry);
        try
        {
            Assert.Empty(device.Steps);

            RGBController.RemoveDevice(device);
            await device.Reached("restore");
            Assert.Equal(["pause", "restore"], device.Steps);

            RGBController.AddDevice(device);
            await device.Reached("wake");
            Assert.Equal(["pause", "restore", "resume", "flush", "wake"], device.Steps);
        }
        finally
        {
            await DeviceProviders.Unload(entry);
        }
    }

    [Fact]
    public async Task ADeviceThatStartsTurnedOff_IsPausedUntilItIsTurnedOn()
    {
        var device = new SwitchedDevice("Sleeping Board");
        var id = DeviceHelper.GenerateDeviceGuid(DeviceHelper.IdentityName(device.DeviceInfo));
        var entry = new FakeEntry(new FakeProvider("Sleeping Board") { Device = device }).Entry;
        MappingLayers.SetDeviceDisabled(id, true);
        try
        {
            await DeviceProviders.Load(entry);
            Assert.Equal(["pause"], device.Steps.Where(s => s != "flush"));

            RGBController.AddDevice(device);
            await device.Reached("wake");
            Assert.Equal(["pause", "resume", "flush", "wake"], device.Steps);
        }
        finally
        {
            await DeviceProviders.Unload(entry);
            MappingLayers.SetDeviceDisabled(id, false);
        }
    }

    private sealed class SwitchedDevice(string name) : FakeDevice(name), ISwitchableDevice
    {
        private readonly List<string> _steps = [];

        public string[] Steps { get { lock (_steps) return [.. _steps]; } }

        public void Pause() => Add("pause");
        public void Resume() => Add("resume");
        public Task RestoreAsync() { Add("restore"); return Task.CompletedTask; }
        public Task WakeAsync() { Add("wake"); return Task.CompletedTask; }

        public override void Update(bool flushLeds = false)
        {
            if (flushLeds) Add("flush");
        }

        public async Task Reached(string step)
        {
            for (int i = 0; i < 500 && !Steps.Contains(step); i++) await Task.Delay(10);
            Assert.Contains(step, Steps);
        }

        private void Add(string step) { lock (_steps) _steps.Add(step); }
    }
}
