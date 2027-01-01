using System.Reflection;
using Chromatics.Core;
using Chromatics.Core.Providers;
using Chromatics.Models;
using RGB.NET.Core;

namespace Chromatics.Tests.Core;

[Collection("MappingLayers")]
public class DeviceProvidersTests
{
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);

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
    public async Task LightsThatArePutBack_CloseTogether() =>
        Assert.Equal(["Hue", "LIFX", "Nanoleaf"], DeviceProviders.All.Where(e => e.RestoresLights).Select(e => e.Name));

    [Fact]
    public async Task Load_RegistersTheDevicesOnce_AndUnloadReleasesThem()
    {
        var provider = new FakeProvider("Registry Board");
        var entry = new FakeEntry(provider).Entry;

        var load = await DeviceProviders.Load(entry);
        Assert.Equal(new ProviderLoad(ProviderLoadState.Loaded, 1), load);
        await DeviceProviders.Load(entry);
        Assert.Equal(1, provider.Starts);
        Assert.Contains(RGBController.GetLiveDevices().Values, d => d.DeviceInfo.DeviceName == "Registry Board");

        Assert.True(DeviceProviders.Unload(entry).IsCompleted);
        Assert.Equal(1, provider.Disposals);
        Assert.DoesNotContain(RGBController.GetLiveDevices().Values, d => d.DeviceInfo.DeviceName == "Registry Board");
        Assert.DoesNotContain(provider, RGBController.GetDeviceProviders());

        await DeviceProviders.Unload(entry);
        Assert.Equal(1, provider.Disposals);
    }

    [Fact]
    public async Task Load_ReportsAProviderThatFailsToStart()
    {
        var entry = new FakeEntry(new FakeProvider("Broken Board") { StartError = new InvalidOperationException("no service") }).Entry;

        var load = await DeviceProviders.Load(entry);

        Assert.Equal(ProviderLoadState.Failed, load.State);
        Assert.Contains("no service", load.Error.Message);
        Assert.Equal(0, load.Devices);
        await DeviceProviders.Unload(entry);
    }

    [Fact]
    public async Task Unload_ReleasesAProviderThatNeverRegistered()
    {
        var device = new FakeDevice("Shared Board");
        var first = new FakeEntry(new FakeProvider("Shared Board") { Device = device }).Entry;
        var provider = new FakeProvider("Shared Board") { Device = device };
        var second = new FakeEntry(provider).Entry;
        await DeviceProviders.Load(first);

        Assert.Equal(ProviderLoadState.Failed, (await DeviceProviders.Load(second)).State);
        Assert.DoesNotContain(provider, RGBController.GetDeviceProviders());

        await DeviceProviders.Unload(second);
        Assert.Equal(1, provider.Disposals);
        await DeviceProviders.Unload(first);
    }

    // With no lights adopted, LIFX loads without touching the network.
    [Fact]
    public async Task RestoresLights_KnowsTheLoadedProvider()
    {
        Assert.Empty(AppSettings.GetSettings().deviceLifxAdoptedDevices);
        await DeviceProviders.Load(DeviceProviders.Lifx);
        var provider = Chromatics.Extensions.RGB.NET.Devices.LIFX.LifxRGBDeviceProvider.Instance;

        Assert.True(DeviceProviders.RestoresLights(provider));
        Assert.False(DeviceProviders.RestoresLights(new object()));

        await DeviceProviders.Unload(DeviceProviders.Lifx);
        Assert.False(DeviceProviders.RestoresLights(provider));
    }

    [Fact]
    public async Task Load_ReportsAProblemTheProviderKeptToItself()
    {
        var hidden = new IOException("refused");
        var entry = new FakeEntry(new FakeProvider("Quiet Board"), findProblem: () => hidden).Entry;

        Assert.Equal(new ProviderLoad(ProviderLoadState.Failed, 1, hidden), await DeviceProviders.Load(entry));
        await DeviceProviders.Unload(entry);
    }

    [Fact]
    public async Task Load_SurvivesABlockedLibrary()
    {
        var entry = new FakeEntry(() => throw new FileLoadException("blocked")).Entry;

        Assert.Equal(ProviderLoadState.Blocked, (await DeviceProviders.Load(entry)).State);
        Assert.True(DeviceProviders.Unload(entry).IsCompleted);
    }

    [Fact]
    public async Task Load_SkipsAProviderThatIsNotSetUp()
    {
        var hinted = false;
        var entry = new FakeEntry(() => null, afterLoad: () => hinted = true).Entry;

        Assert.Equal(ProviderLoadState.NotSetUp, (await DeviceProviders.Load(entry)).State);
        Assert.False(hinted);
    }

    [Fact]
    public async Task AfterLoad_RunsOnceTheDevicesAreKnown()
    {
        var provider = new FakeProvider("Hinted Board");
        var seen = -1;
        var entry = new FakeEntry(() => provider, afterLoad: () => seen = provider.Devices.Count).Entry;

        await DeviceProviders.Load(entry);

        Assert.Equal(1, seen);
        await DeviceProviders.Unload(entry);
    }

    [Fact]
    public async Task TurningOffWhileConnecting_WaitsForTheLoadAndThenReleasesIt()
    {
        using var connected = new ManualResetEventSlim();
        var provider = new FakeProvider("Slow Bulb") { WaitFor = connected };
        var entry = new FakeEntry(provider).Entry;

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

    // Launch loads on its own thread, so a tile can be clicked meanwhile.
    [Fact]
    public async Task TurningOffDuringALaunchLoad_LeavesNothingBehind()
    {
        using var ready = new ManualResetEventSlim();
        var provider = new FakeProvider("Launch Board") { WaitFor = ready };
        var entry = new FakeEntry(provider).Entry;

        var launching = Task.Run(() => DeviceProviders.Load(entry).Wait(_patience), TestContext.Current.CancellationToken);
        Assert.True(provider.Started.Wait(_patience, TestContext.Current.CancellationToken));
        var unloading = DeviceProviders.Unload(entry);
        Assert.False(unloading.IsCompleted);
        Assert.Equal(0, provider.Disposals);

        ready.Set();
        await unloading.WaitAsync(_patience, TestContext.Current.CancellationToken);
        Assert.True(await launching);

        Assert.Equal(1, provider.Disposals);
        Assert.DoesNotContain(provider, RGBController.GetDeviceProviders());
    }

    [Fact]
    public async Task LoadIfEnabled_ReadsTheSettingWhenItsTurnComes()
    {
        using var ready = new ManualResetEventSlim();
        var provider = new FakeProvider("Turned Off Board") { WaitFor = ready };
        var fake = new FakeEntry(provider);

        _ = DeviceProviders.LoadInBackground(fake.Entry);
        _ = DeviceProviders.Unload(fake.Entry);
        var launch = DeviceProviders.LoadIfEnabled(fake.Entry);
        fake.IsOn = false;
        ready.Set();

        Assert.Equal(ProviderLoadState.NotSetUp, (await launch.WaitAsync(_patience, TestContext.Current.CancellationToken)).State);
        Assert.Equal(1, provider.Starts);

        var on = new FakeEntry(new FakeProvider("Turned On Board")).Entry;
        Assert.Equal(ProviderLoadState.Loaded, (await DeviceProviders.LoadIfEnabled(on)).State);
        await DeviceProviders.Unload(on);
    }

    // Some vendor libraries expect to stay on the thread that started them.
    [Fact]
    public void Load_StaysOnTheCallersThread_WhenNothingIsRunning()
    {
        var thread = 0;
        var entry = new FakeEntry(() => { thread = Environment.CurrentManagedThreadId; return null; }).Entry;

        Assert.True(DeviceProviders.Load(entry).IsCompleted);

        Assert.Equal(Environment.CurrentManagedThreadId, thread);
    }

    [Fact]
    public async Task LoadingAgain_KeepsTheRunningSetupAndItsError()
    {
        var setups = 0;
        var provider = new FakeProvider("Running Board");
        var hidden = new IOException("refused");
        var entry = new FakeEntry(() => { setups++; return provider; }, () => hidden).Entry;

        await DeviceProviders.Load(entry);
        var again = await DeviceProviders.Load(entry);

        Assert.Equal(1, setups);
        Assert.Equal(new ProviderLoad(ProviderLoadState.Failed, 1, hidden), again);
        await DeviceProviders.Unload(entry);
    }

    [Fact]
    public async Task Exit_WaitsForALightThatIsStillConnecting()
    {
        using var ready = new ManualResetEventSlim();
        var provider = new FakeProvider("Late Bulb") { WaitFor = ready };
        var entry = new FakeEntry(provider).Entry;
        var idle = new FakeEntry(() => null).Entry;
        var loading = DeviceProviders.LoadInBackground(entry);

        Assert.False(DeviceProviders.FinishPending([idle, entry], TimeSpan.FromMilliseconds(50)));
        var exiting = Task.Run(() => DeviceProviders.FinishPending([idle, entry], _patience), TestContext.Current.CancellationToken);
        ready.Set();

        Assert.True(await exiting);
        Assert.True(loading.IsCompleted);
        Assert.Contains(provider, RGBController.GetDeviceProviders());
        await DeviceProviders.Unload(entry);
    }

    [Fact]
    public void HiddenChecks_BelongToTheProvidersThatNeedThem()
    {
        Assert.Equal(ProviderSetup.FindOpenRgbProblem, DeviceProviders.OpenRgb.FindProblem);
        Assert.Equal(["PlayStation"], DeviceProviders.All.Where(e => e.AfterLoad != null).Select(e => e.Name));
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
}
