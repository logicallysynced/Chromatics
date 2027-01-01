using Chromatics.Core.Providers;
using RGB.NET.Core;

namespace Chromatics.Tests.Core;

/// <summary>A registry entry around a provider that needs no hardware.</summary>
internal sealed class FakeEntry(Func<object?> prepare, Func<Exception>? findProblem = null, Action? afterLoad = null)
{
    public FakeEntry(FakeProvider provider, Func<Exception>? findProblem = null) : this(() => provider, findProblem) { }

    /// <summary>The setting, as the app last saved it.</summary>
    public volatile bool IsOn = true;

    public DeviceProviderEntry Entry => _entry ??= new()
    {
        Name = "Fake",
        IsEnabled = _ => IsOn,
        SetEnabled = (_, on) => IsOn = on,
        Prepare = _ => prepare()!,
        FindProblem = findProblem,
        AfterLoad = afterLoad,
    };

    private DeviceProviderEntry? _entry;
}

internal sealed class FakeProvider(string deviceName) : AbstractRGBDeviceProvider
{
    public Exception? StartError { get; init; }
    public ManualResetEventSlim? WaitFor { get; init; }
    public IRGBDevice? Device { get; init; }
    public bool IsEmpty { get; init; }
    /// <summary>Set once the load has begun.</summary>
    public ManualResetEventSlim Started { get; } = new();
    public int Starts { get; private set; }
    public int Disposals { get; private set; }

    protected override void InitializeSDK()
    {
        Starts++;
        Started.Set();
        WaitFor?.Wait(TimeSpan.FromSeconds(10));
        if (StartError != null) throw StartError;
    }

    protected override IEnumerable<IRGBDevice> LoadDevices() => IsEmpty ? [] : [Device ?? new FakeDevice(deviceName)];

    protected override void Dispose(bool disposing)
    {
        if (disposing) Disposals++;
        base.Dispose(disposing);
    }
}

internal sealed class FakeDevice : AbstractRGBDevice<FakeDeviceInfo>
{
    public FakeDevice(string name) : base(new FakeDeviceInfo(name), new NullQueue()) =>
        AddLed(LedId.Custom1, new Point(0, 0), new Size(10));
}

internal sealed class FakeDeviceInfo(string name) : IRGBDeviceInfo
{
    public RGBDeviceType DeviceType => RGBDeviceType.LedMatrix;
    public string DeviceName => name;
    public string Manufacturer => "Test";
    public string Model => name;
    public object? LayoutMetadata { get; set; }
}

internal sealed class NullQueue : IUpdateQueue
{
    public bool RequiresFlush => false;
    public int ActiveReferenceCount => 0;
    public void AddReferencingObject(object obj) { }
    public void RemoveReferencingObject(object obj) { }
    public void SetData(ReadOnlySpan<(object, Color)> dataSet) { }
    public void Reset() { }
    public void Dispose() { }
}
