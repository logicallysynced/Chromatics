using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Chromatics.Core;
using Chromatics.Models;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Tests.Core;
using Chromatics.Tests.Effects;
using RGB.NET.Core;

namespace Chromatics.Tests.Extensions;

/// <summary>What all nine of our own providers share, tried without their hardware.</summary>
[Collection("MappingLayers")]
public sealed class OwnDeviceProviderTests : IDisposable
{
    private readonly RGBSurface _surface = TestBoard.Surface();
    private EffectLedGroup? _group;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => _surface.Dispose();

    [Fact]
    public async Task Stopping_SilencesEveryLightBeforeItPutsThemBackOneByOne()
    {
        var provider = await StartAsync(new FakeProvider("a", "b"));

        await provider.StopAsync(Cancel);

        Assert.Equal(["silence a", "silence b", "restore a", "restore b", "close a", "close b"], provider.Steps);
    }

    [Fact]
    public async Task ALightThatCannotBePutBack_DoesNotStopTheOthers()
    {
        var provider = await StartAsync(new FakeProvider("a", "b", "c")
        {
            Limit = TimeSpan.FromMilliseconds(100),
            OnOpened = device =>
            {
                if (device.DevicePath == "a") device.Restore = () => Task.Delay(Timeout.Infinite, Cancel);
                if (device.DevicePath == "b") device.Restore = () => throw new IOException("no answer");
            },
        });

        await Wait.For(provider.StopAsync(Cancel));

        Assert.Equal(["restore a", "restore b", "restore c", "close a", "close b", "close c"], provider.Steps.Skip(3));
    }

    [Fact]
    public async Task EqualKeys_AreNumberedAndEmptyOnesGetAName()
    {
        var provider = new FakeProvider();
        provider.Plug("Twin", "1");
        provider.Plug("Twin", "2");
        provider.Plug(" ", "3");
        await StartAsync(provider);

        Assert.Equal(["Fake:Twin", "Fake:Twin #2", "Fake:unknown"], provider.Open.Select(d => d.Id.ToString()));
        Assert.Equal("Fake:Twin #3", provider.IdFor("Tw\nin").ToString());
    }

    [Fact]
    public async Task APulledCable_LeavesTheDeviceUntilItComesBackAsAnother()
    {
        var provider = await StartAsync(new FakeProvider("a", "b"));
        var old = provider.Open.First();

        provider.Unplug("a");
        await Wait.UntilAsync(() => old.ConnectionState == DeviceConnectionState.Disconnected);
        Assert.Equal(["close a"], provider.Steps);
        Assert.Contains(old, provider.Devices);

        provider.Plug("a");
        await Wait.UntilAsync(() => provider.Devices.Any(d => d.Id == old.Id && d != old));
        Assert.DoesNotContain(old, provider.Devices);
        Assert.Equal(2, provider.Devices.Length);
    }

    [Fact]
    public async Task MovingToAnotherPort_KeepsTheId()
    {
        var provider = await StartAsync(new FakeProvider("a"));
        var id = provider.Open.Single().Id;

        provider.Unplug("a");
        provider.Plug("a", "another port");
        await Wait.UntilAsync(() => provider.Devices.Any(d => d is FakeDevice { DevicePath: "another port" }));

        Assert.Equal(id, Assert.Single(provider.Devices).Id);
    }

    // A replug faster than the search looks as if nothing happened, but the old handle is dead.
    [Fact]
    public async Task ABrokenConnection_IsOpenedAgainOnTheNextSearch()
    {
        var provider = await StartAsync(new FakeProvider("a"));
        var old = provider.Open.Single();
        old.Hardware.Break();
        Paint(200);
        await Wait.UntilAsync(() => old.HasFailed);

        provider.SearchAgain();

        await Wait.UntilAsync(() => provider.Devices is [FakeDevice device] && device != old);
        Assert.Contains("close a", provider.Steps);
    }

    [Fact]
    public async Task AWorkingDevice_StaysOpenWhenOthersComeAndGo()
    {
        var provider = await StartAsync(new FakeProvider("a"));
        var device = provider.Open.Single();

        provider.Plug("b");
        await Wait.UntilAsync(() => provider.Devices.Length == 2);

        Assert.Contains(device, provider.Devices);
        Assert.Empty(provider.Steps);
    }

    [Fact]
    public async Task SmartLights_AreSearchedOnce()
    {
        var provider = await StartAsync(new FakeProvider("a") { FollowsPlugs = false });
        var device = provider.Open.Single();

        provider.Unplug("a");
        await Task.Delay(200, Cancel);

        Assert.Equal(1, provider.Searches);
        Assert.Equal(DeviceConnectionState.Connected, device.ConnectionState);
    }

    [Fact]
    public async Task ALightThatIsMissing_IsLookedForUntilItIsFound()
    {
        var provider = await StartAsync(new FakeProvider { FollowsPlugs = false, IsIncomplete = true, Interval = TimeSpan.FromMilliseconds(50) });
        await Wait.UntilAsync(() => provider.Searches >= 4);

        provider.IsIncomplete = false;
        await Task.Delay(150, Cancel);
        var searches = provider.Searches;
        await Task.Delay(300, Cancel);
        Assert.Equal(searches, provider.Searches);
    }

    [Fact]
    public async Task StoppingTheProvider_EndsTheSearches()
    {
        var provider = await StartAsync(new FakeProvider { FollowsPlugs = false, IsIncomplete = true, Interval = TimeSpan.FromMilliseconds(50) });
        await Wait.UntilAsync(() => provider.Searches >= 2);

        await provider.StopAsync(Cancel);
        var searches = provider.Searches;
        await Task.Delay(300, Cancel);
        Assert.Equal(searches, provider.Searches);
    }

    // Windows reports one plug several times, and a device opened too early fails its first write.
    [Fact]
    public async Task ABurstOfChanges_IsOneSearchOnceTheDevicesHaveSettled()
    {
        var settle = TimeSpan.FromMilliseconds(400);
        var provider = await StartAsync(new FakeProvider(settle));
        for (var i = 0; i < 4; i++)
        {
            provider.Plug($"board {i}");
            await Task.Delay(50, Cancel);
        }
        var sinceLast = Stopwatch.StartNew();
        provider.SearchAgain();

        await Wait.UntilAsync(() => provider.Searches == 2);
        Assert.InRange(sinceLast.ElapsedMilliseconds, settle.TotalMilliseconds - 50, 5000);
        await Wait.UntilAsync(() => provider.Devices.Length == 4);
        await Task.Delay(600, Cancel);
        Assert.Equal(2, provider.Searches);
    }

    // RGB.NET searches by itself after failed frames.
    [Fact]
    public async Task ASearchRightAfterAPlug_WaitsForTheDeviceToo()
    {
        var provider = await StartAsync(new FakeProvider(TimeSpan.FromMilliseconds(400)));
        var sincePlug = Stopwatch.StartNew();
        provider.Plug("a");
        provider.RequestRescan();

        await Wait.UntilAsync(() => provider.Searches >= 2);
        Assert.InRange(sincePlug.ElapsedMilliseconds, 350, 5000);
    }

    [Fact]
    public async Task AMessage_IsSaidAgainOnlyAfterTheTroubleWasGone()
    {
        var trouble = $"Lamp {Guid.NewGuid()} is away.";
        var lines = new ConcurrentQueue<string>();
        void Listen(object? _, OnConsoleLoggedEventArgs e) { if (e.Message.Contains(trouble)) lines.Enqueue(e.Message); }
        Logger.OnConsoleLogged += Listen;
        try
        {
            var provider = await StartAsync(new FakeProvider { Trouble = trouble });

            // Another device that arrives does not end this one's trouble.
            provider.Plug("a");
            await Wait.UntilAsync(() => provider.Devices.Length == 1);
            await SearchAsync(provider);
            Assert.Single(lines);

            provider.Trouble = null;
            await SearchAsync(provider);
            provider.Trouble = trouble;
            await SearchAsync(provider);
            await Wait.UntilAsync(() => lines.Count == 2);
        }
        finally { Logger.OnConsoleLogged -= Listen; }
    }

    private static async Task SearchAsync(FakeProvider provider)
    {
        var before = provider.Searches;
        provider.SearchAgain();
        await Wait.UntilAsync(() => provider.Searches > before);
        await Task.Delay(50, Cancel);
    }

    // The app shows its crash dialog for an error in a task that no code looks at.
    [Fact]
    public async Task ALightThatFailsAfterTheLimit_DoesNotCrashTheApp()
    {
        const string error = "The lamp answered too late.";
        var isUnobserved = false;
        void Listen(object? _, UnobservedTaskExceptionEventArgs e) => isUnobserved |= e.Exception.ToString().Contains(error);
        TaskScheduler.UnobservedTaskException += Listen;
        try
        {
            await StopWithLateFailureAsync(error);
            for (var i = 0; i < 5; i++)
            {
                await Task.Delay(50, Cancel);
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            Assert.False(isUnobserved);
        }
        finally { TaskScheduler.UnobservedTaskException -= Listen; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private async Task StopWithLateFailureAsync(string error)
    {
        var provider = await StartAsync(new FakeProvider("a")
        {
            Limit = TimeSpan.FromMilliseconds(50),
            OnOpened = device => device.Restore = async () =>
            {
                await Task.Delay(200, CancellationToken.None);
                throw new IOException(error);
            },
        });
        await provider.StopAsync(Cancel);
        await Task.Delay(300, Cancel);
    }

    [Fact]
    public async Task AFailedFrame_IsSentAgain()
    {
        var device = (await StartAsync(new FakeProvider("a"))).Open.Single();
        device.Hardware.Failures = 2;

        Paint(200);

        await Wait.UntilAsync(() => !device.Hardware.Frames.IsEmpty);
        Assert.Equal([200, 200], Assert.Single(device.Hardware.Frames));
        Assert.False(device.HasFailed);
    }

    [Fact]
    public async Task APausedDevice_IsSilentAndThenGetsTheWholeFrame()
    {
        var device = (await StartAsync(new FakeProvider("a"))).Open.Single();
        Paint(100);
        await Wait.UntilAsync(() => device.Hardware.Frames.Count == 1);

        device.Pause();
        Paint(150);
        await Task.Delay(100, Cancel);
        Assert.Single(device.Hardware.Frames);

        device.Resume();
        _surface.Update();
        await Wait.UntilAsync(() => device.Hardware.Frames.Count == 2);
        Assert.Equal([150, 150], device.Hardware.Frames.Last());
    }

    [Fact]
    public async Task ADeviceThatIsClosing_IsNotPaintedAnymore()
    {
        var device = (await StartAsync(new FakeProvider("a"))).Open.Single();

        device.BeginShutdown();
        Paint(100);
        await Task.Delay(100, Cancel);

        Assert.Empty(device.Hardware.Frames);
    }

    private async Task<FakeProvider> StartAsync(FakeProvider provider)
    {
        await _surface.AddProviderAsync(provider, cancellationToken: Cancel);
        return provider;
    }

    private void Paint(int red)
    {
        _group ??= new EffectLedGroup(_surface, _surface.Devices.SelectMany(d => d.Leds));
        _group.Brush = new SolidColorBrush(Rgb.Of(red, 0, 0));
        _surface.Update();
    }
}
