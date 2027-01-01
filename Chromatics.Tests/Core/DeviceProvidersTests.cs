using System.Reflection;
using Chromatics.Core;
using Chromatics.Core.Providers;
using Chromatics.Models;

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
    public async Task Load_RegistersTheDevicesOnce_AndUnloadReleasesThem()
    {
        var setups = 0;
        var provider = new FakeProvider("Registry Board");
        var entry = new FakeEntry(() => { setups++; return provider; }).Entry;

        Assert.Equal(new ProviderLoad(ProviderLoadState.Loaded, 1), await DeviceProviders.Load(entry));
        Assert.Equal(new ProviderLoad(ProviderLoadState.Loaded, 1), await DeviceProviders.Load(entry));
        Assert.Equal(1, setups);
        Assert.True(IsLive("Registry Board"));

        await DeviceProviders.Unload(entry);
        await DeviceProviders.Unload(entry);
        Assert.False(IsLive("Registry Board"));
        Assert.Equal(["silence Registry Board", "restore Registry Board", "close Registry Board"], provider.Steps);
    }

    // It takes over devices from vendor providers, and no Windows event says when it may.
    [Fact]
    public async Task ChangingAVendorProvider_LetsDynamicLightingSearchAgain()
    {
        var lamps = new FakeProvider("Lamps", TimeSpan.Zero, ["Lamps"]);
        var dynamicLighting = new DeviceProviderEntry
        {
            Name = DeviceProviders.DynamicLighting.Name,
            IsEnabled = _ => true,
            SetEnabled = (_, _) => { },
            Prepare = _ => lamps,
        };
        var vendorProvider = new FakeProvider("Vendor Board");
        var vendor = new FakeEntry(vendorProvider).Entry;
        await DeviceProviders.Load(dynamicLighting);
        Assert.Equal(new ProviderLoad(ProviderLoadState.Loaded, 1), await DeviceProviders.Load(vendor));
        try
        {
            Assert.Equal(1, lamps.Searches);

            DeviceProviders.SaveEnabled(vendor, true);
            await Wait.UntilAsync(() => lamps.Searches == 2);

            // Until it is unloaded it still has the devices.
            DeviceProviders.SaveEnabled(vendor, false);
            await Task.Delay(100, TestContext.Current.CancellationToken);
            Assert.Equal(2, lamps.Searches);

            await DeviceProviders.Unload(vendor);
            Assert.Contains("close Vendor Board", vendorProvider.Steps);
            await Wait.UntilAsync(() => lamps.Searches == 3);

            DeviceProviders.ShareDevicesAgain();
            await Wait.UntilAsync(() => lamps.Searches == 4);
        }
        finally { await DeviceProviders.Unload(dynamicLighting); }
    }

    // For example G HUB, started after Chromatics.
    [Fact]
    public async Task AProviderThatCannotConnect_StaysAndKeepsTrying()
    {
        var provider = new FakeProvider("Late Board") { StartError = new InvalidOperationException("no service") };
        var entry = new FakeEntry(provider).Entry;

        Assert.Equal(new ProviderLoad(ProviderLoadState.Waiting), await DeviceProviders.Load(entry));
        Assert.Equal(new ProviderLoad(ProviderLoadState.Waiting), await DeviceProviders.Load(entry));

        provider.StartError = null;
        await Wait.UntilAsync(() => IsLive("Late Board"));
        await DeviceProviders.Unload(entry);
    }

    [Fact]
    public async Task Load_SurvivesABlockedLibrary()
    {
        var entry = new FakeEntry(() => throw new FileLoadException("blocked")).Entry;

        Assert.Equal(ProviderLoadState.Blocked, (await DeviceProviders.Load(entry)).State);
        await DeviceProviders.Unload(entry);
    }

    [Fact]
    public async Task Load_SkipsAProviderThatIsNotSetUp() =>
        Assert.Equal(ProviderLoadState.NotSetUp, (await DeviceProviders.Load(new FakeEntry(() => null).Entry)).State);

    [Fact]
    public async Task TurningOffWhileConnecting_PutsBackWhatWasAlreadyOpen()
    {
        var provider = new FakeProvider("Slow Bulb") { HoldSearch = new TaskCompletionSource().Task };
        var entry = new FakeEntry(provider).Entry;
        var loading = DeviceProviders.Load(entry);
        await Wait.UntilAsync(() => provider.Open.Any());

        await Wait.For(DeviceProviders.Unload(entry));

        Assert.Equal(ProviderLoadState.Blocked, (await Wait.For(loading)).State);
        Assert.False(IsLive("Slow Bulb"));
        Assert.Equal(["silence Slow Bulb", "restore Slow Bulb", "close Slow Bulb"], provider.Steps);
    }

    [Fact]
    public async Task LoadIfEnabled_ReadsTheSettingWhenItsTurnComes()
    {
        using var ready = new ManualResetEventSlim();
        var setups = 0;
        var fake = new FakeEntry(() => { setups++; ready.Wait(Wait.Patience); return null; });

        var first = Task.Run(() => DeviceProviders.Load(fake.Entry), TestContext.Current.CancellationToken);
        await Wait.UntilAsync(() => setups == 1);
        var launch = DeviceProviders.LoadIfEnabled(fake.Entry);
        fake.IsOn = false;
        ready.Set();

        await Wait.For(first);
        Assert.Equal(ProviderLoadState.NotSetUp, (await Wait.For(launch)).State);
        Assert.Equal(1, setups);

        var on = new FakeEntry(new FakeProvider("Turned On Board")).Entry;
        Assert.Equal(ProviderLoadState.Loaded, (await DeviceProviders.LoadIfEnabled(on)).State);
        await DeviceProviders.Unload(on);
    }

    [Theory]
    [InlineData("Check the cable.", "Check the cable.")]
    [InlineData(null, "loaded but reported no devices.")]
    public async Task AProviderThatFindsNothing_SaysWhatToCheck(string? hint, string expected)
    {
        var entry = new FakeEntry(() => new FakeProvider(), hint).Entry;
        var lines = new System.Collections.Concurrent.ConcurrentQueue<string>();
        void Listen(object _, OnConsoleLoggedEventArgs e) => lines.Enqueue(e.Message);
        Logger.OnConsoleLogged += Listen;
        try
        {
            Assert.Equal(new ProviderLoad(ProviderLoadState.Loaded), await DeviceProviders.Load(entry));
        }
        finally
        {
            Logger.OnConsoleLogged -= Listen;
            await DeviceProviders.Unload(entry);
        }

        Assert.EndsWith($"[{entry.Name}] {expected}", Assert.Single(lines, l => l.Contains(entry.Name)));
    }

    private static bool IsLive(string name) => RGBController.GetLiveDevices().Values.Any(d => d.DeviceInfo.DeviceName == name);

    private static SettingsModel AllOff()
    {
        var settings = new SettingsModel();
        foreach (var property in _enabledSettings) property.SetValue(settings, false);
        return settings;
    }
}
