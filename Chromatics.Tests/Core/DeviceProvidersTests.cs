using System.Reflection;
using Chromatics.Core;
using Chromatics.Core.Providers;
using Chromatics.Models;
using RGB.NET.Core;

namespace Chromatics.Tests.Core;

[Collection("MappingLayers")]
public class DeviceProvidersTests
{
    private static readonly PropertyInfo[] _enabledSettings = typeof(SettingsModel).GetProperties()
        .Where(p => p.PropertyType == typeof(bool) && p.Name.StartsWith("device") && p.Name.EndsWith("Enabled"))
        .ToArray();

    [Fact]
    public void EveryProviderSetting_BelongsToExactlyOneEntry()
    {
        Assert.Equal(20, _enabledSettings.Length);
        Assert.Equal(_enabledSettings.Length, DeviceProviders.All.Count);
        Assert.Equal(DeviceProviders.All.Count, DeviceProviders.All.Select(e => e.Name).Distinct().Count());

        var owned = new List<string>();
        foreach (var entry in DeviceProviders.All)
        {
            var settings = AllOff();
            entry.SetEnabled(settings, true);
            owned.Add(Assert.Single(_enabledSettings, p => (bool)p.GetValue(settings)!).Name);
            Assert.True(entry.IsEnabled(settings));
            Assert.Equal([entry], DeviceProviders.All.Where(e => e.IsEnabled(settings)));

            entry.SetEnabled(settings, false);
            Assert.False(entry.IsEnabled(settings));
        }
        Assert.Equal(_enabledSettings.Select(p => p.Name).Order(), owned.Order());
    }

    [Fact]
    public void Entries_NameTheSettingTheyOwn()
    {
        foreach (var entry in DeviceProviders.All)
        {
            var settings = AllOff();
            entry.SetEnabled(settings, true);
            var setting = _enabledSettings.Single(p => (bool)p.GetValue(settings)!).Name;
            Assert.StartsWith("device" + entry.Name.Replace(" ", ""), setting, StringComparison.OrdinalIgnoreCase);
        }
    }

    // App Control can block these libraries. A field that names one of their
    // types would take Settings and the first-run wizard down with it.
    [Theory]
    [InlineData(typeof(DeviceProviders))]
    [InlineData(typeof(DeviceProviderEntry))]
    [InlineData(typeof(ProviderLoad))]
    public void Registry_HoldsNoVendorTypes(Type type)
    {
        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotEmpty(fields);
        Assert.All(fields, field => Assert.DoesNotContain("RGB.NET", field.FieldType.ToString()));
    }

    [Fact]
    public void LightsThatArePutBack_CloseTogether() =>
        Assert.Equal(["Hue", "LIFX", "Nanoleaf"], DeviceProviders.All.Where(e => e.RestoresLights).Select(e => e.Name));

    [Fact]
    public void Load_RegistersTheDevicesOnce_AndUnloadReleasesThem()
    {
        var provider = new FakeProvider("Registry Board");
        var entry = Entry(provider);

        var load = DeviceProviders.Load(entry);
        Assert.Equal(new ProviderLoad(ProviderLoadState.Loaded, 1), load);
        DeviceProviders.Load(entry);
        Assert.Equal(1, provider.Starts);
        Assert.Contains(RGBController.GetLiveDevices().Values, d => d.DeviceInfo.DeviceName == "Registry Board");

        Assert.True(DeviceProviders.Unload(entry).IsCompleted);
        Assert.Equal(1, provider.Disposals);
        Assert.DoesNotContain(RGBController.GetLiveDevices().Values, d => d.DeviceInfo.DeviceName == "Registry Board");
        Assert.DoesNotContain(provider, RGBController.GetDeviceProviders());

        DeviceProviders.Unload(entry);
        Assert.Equal(1, provider.Disposals);
    }

    [Fact]
    public void Load_ReportsAProviderThatFailsToStart()
    {
        var entry = Entry(new FakeProvider("Broken Board") { StartError = new InvalidOperationException("no service") });

        var load = DeviceProviders.Load(entry);

        Assert.Equal(ProviderLoadState.Failed, load.State);
        Assert.Contains("no service", load.Error.Message);
        Assert.Equal(0, load.Devices);
        DeviceProviders.Unload(entry);
    }

    [Fact]
    public void Unload_ReleasesAProviderThatNeverRegistered()
    {
        var device = new FakeDevice("Shared Board");
        var first = Entry(new FakeProvider("Shared Board") { Device = device });
        var provider = new FakeProvider("Shared Board") { Device = device };
        var second = Entry(provider);
        DeviceProviders.Load(first);

        Assert.Equal(ProviderLoadState.Failed, DeviceProviders.Load(second).State);
        Assert.DoesNotContain(provider, RGBController.GetDeviceProviders());

        DeviceProviders.Unload(second);
        Assert.Equal(1, provider.Disposals);
        DeviceProviders.Unload(first);
    }

    // With no lights adopted, LIFX loads without touching the network.
    [Fact]
    public void RestoresLights_KnowsTheLoadedProvider()
    {
        Assert.Empty(AppSettings.GetSettings().deviceLifxAdoptedDevices);
        DeviceProviders.Load(DeviceProviders.Lifx);
        var provider = Chromatics.Extensions.RGB.NET.Devices.LIFX.LifxRGBDeviceProvider.Instance;

        Assert.True(DeviceProviders.RestoresLights(provider));
        Assert.False(DeviceProviders.RestoresLights(new object()));

        DeviceProviders.Unload(DeviceProviders.Lifx);
        Assert.False(DeviceProviders.RestoresLights(provider));
    }

    [Fact]
    public void Load_ReportsAProblemTheProviderKeptToItself()
    {
        var hidden = new IOException("refused");
        var entry = Entry(new FakeProvider("Quiet Board"), findProblem: () => hidden);

        Assert.Equal(new ProviderLoad(ProviderLoadState.Failed, 1, hidden), DeviceProviders.Load(entry));
        DeviceProviders.Unload(entry);
    }

    [Fact]
    public void Load_SurvivesABlockedLibrary()
    {
        var entry = Entry(() => throw new FileLoadException("blocked"));

        Assert.Equal(ProviderLoadState.Blocked, DeviceProviders.Load(entry).State);
        Assert.True(DeviceProviders.Unload(entry).IsCompleted);
    }

    [Fact]
    public void Load_SkipsAProviderThatIsNotSetUp()
    {
        var hinted = false;
        var entry = Entry(() => null, afterLoad: () => hinted = true);

        Assert.Equal(ProviderLoadState.NotSetUp, DeviceProviders.Load(entry).State);
        Assert.False(hinted);
    }

    [Fact]
    public void AfterLoad_RunsOnceTheDevicesAreKnown()
    {
        var provider = new FakeProvider("Hinted Board");
        var seen = -1;
        var entry = Entry(() => provider, afterLoad: () => seen = provider.Devices.Count);

        DeviceProviders.Load(entry);

        Assert.Equal(1, seen);
        DeviceProviders.Unload(entry);
    }

    [Fact]
    public async Task TurningOffWhileConnecting_WaitsForTheLoadAndThenReleasesIt()
    {
        using var connected = new ManualResetEventSlim();
        var provider = new FakeProvider("Slow Bulb") { WaitFor = connected };
        var entry = Entry(provider);

        var loading = DeviceProviders.LoadInBackground(entry);
        var unloading = DeviceProviders.Unload(entry);
        Assert.False(unloading.IsCompleted);
        Assert.Equal(0, provider.Disposals);

        connected.Set();
        await loading.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await unloading.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(1, provider.Starts);
        Assert.Equal(1, provider.Disposals);
        Assert.DoesNotContain(provider, RGBController.GetDeviceProviders());
    }

    [Theory]
    [InlineData("Failed to initialize Logitech-SDK.", true)]
    [InlineData("failed to INITIALIZE logitech-sdk", true)]
    [InlineData("Something else", false)]
    public void IsGHubMissing_MatchesTheSdkMessage(string message, bool expected) =>
        Assert.Equal(expected, DeviceProviders.IsGHubMissing(new Exception(message)));

    [Fact]
    public void IsGHubMissing_AcceptsNoError() => Assert.False(DeviceProviders.IsGHubMissing(null));

    private static SettingsModel AllOff()
    {
        var settings = new SettingsModel();
        foreach (var property in _enabledSettings) property.SetValue(settings, false);
        return settings;
    }

    private static DeviceProviderEntry Entry(FakeProvider provider, Func<Exception>? findProblem = null) =>
        Entry(() => provider, findProblem);

    private static DeviceProviderEntry Entry(Func<object?> prepare, Func<Exception>? findProblem = null, Action? afterLoad = null) => new()
    {
        Name = "Fake",
        IsEnabled = _ => true,
        SetEnabled = (_, _) => { },
        Prepare = _ => prepare()!,
        FindProblem = findProblem,
        AfterLoad = afterLoad,
    };

    private sealed class FakeProvider(string deviceName) : AbstractRGBDeviceProvider
    {
        public Exception? StartError { get; init; }
        public ManualResetEventSlim? WaitFor { get; init; }
        public IRGBDevice? Device { get; init; }
        public int Starts { get; private set; }
        public int Disposals { get; private set; }

        protected override void InitializeSDK()
        {
            Starts++;
            WaitFor?.Wait(TimeSpan.FromSeconds(10));
            if (StartError != null) throw StartError;
        }

        protected override IEnumerable<IRGBDevice> LoadDevices() => [Device ?? new FakeDevice(deviceName)];

        protected override void Dispose(bool disposing)
        {
            if (disposing) Disposals++;
            base.Dispose(disposing);
        }
    }

    private sealed class FakeDevice : AbstractRGBDevice<FakeDeviceInfo>
    {
        public FakeDevice(string name) : base(new FakeDeviceInfo(name), new NullQueue()) =>
            AddLed(LedId.Custom1, new Point(0, 0), new Size(10));
    }

    private sealed class FakeDeviceInfo(string name) : IRGBDeviceInfo
    {
        public RGBDeviceType DeviceType => RGBDeviceType.LedMatrix;
        public string DeviceName => name;
        public string Manufacturer => "Test";
        public string Model => name;
        public object? LayoutMetadata { get; set; }
    }

    private sealed class NullQueue : IUpdateQueue
    {
        public bool RequiresFlush => false;
        public int ActiveReferenceCount => 0;
        public void AddReferencingObject(object obj) { }
        public void RemoveReferencingObject(object obj) { }
        public void SetData(ReadOnlySpan<(object, Color)> dataSet) { }
        public void Reset() { }
        public void Dispose() { }
    }
}
