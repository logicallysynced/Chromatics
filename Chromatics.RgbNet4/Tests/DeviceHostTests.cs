using System.Collections.Concurrent;
using Chromatics.Core;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Tests.Effects;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using RGB.NET.Devices.Debug;

namespace Chromatics.Tests.Extensions;

// The console is shared, so these run one at a time.
[Collection("Console")]
public sealed class DeviceHostTests : IDisposable
{
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);

    private readonly ConcurrentQueue<string> _events = new();
    private readonly HashSet<string> _disabled = [];
    private readonly RGBSurface _surface = TestBoard.Surface();
    private readonly DeviceHost _host;
    private readonly DebugDeviceProvider _provider = Provider("Debug");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public DeviceHostTests()
    {
        Logger.Clear();
        _host = new DeviceHost(_surface, d => Record("prepared", d, d.Surface != null), d => _disabled.Contains(Key(d)));
        _host.Added += d => Record("added", d, d.Surface != null);
        _host.Lost += d => Record("lost", d, d.Surface != null);
        _host.Returned += d => Record("returned", d, d.Surface != null);
        _host.Removed += d => Record("removed", d, d.Surface != null);
    }

    public void Dispose()
    {
        _host.CloseAsync(_patience).Wait(_patience);
        _surface.Dispose();
    }

    [Fact]
    public async Task NewDevice_IsPreparedBeforeItIsDrawn()
    {
        await _host.AddAsync("Debug", () => _provider);
        _provider.SimulateArrive(TestBoard.OneKey(), "a");

        await ExpectEventsAsync("prepared a off", "added a on");
        Assert.Equal(["Found Test Keyboard: Test Board."], Logger.Console);
    }

    [Fact]
    public async Task Replugging_RepaintsWithoutRebuildingTheLayer()
    {
        var id = _provider.SimulateArrive(TestBoard.OneKey(), "a");
        await _host.AddAsync("Debug", () => _provider);
        await ExpectEventsAsync("prepared a off", "added a on");
        var device = Assert.Single(_surface.Devices);
        var group = Paint(device);
        await DrawAsync();

        _provider.SimulateDepart(id);
        await ExpectEventsAsync("prepared a off", "added a on", "lost a on");
        _provider.ClearWrites();
        await DrawAsync();
        Assert.Empty(_provider.GetWrites(id));

        _provider.SimulateArrive(TestBoard.OneKey(), "a");
        await ExpectEventsAsync("prepared a off", "added a on", "lost a on", "returned a on");
        await DrawAsync();

        Assert.Same(device, Assert.Single(_surface.Devices));
        Assert.Same(device, Assert.Single(group).Device);
        Assert.Equal(200, _provider.GetWrites(id)[^1].Color.R);
        Assert.Equal(["Found Test Keyboard: Test Board.", "Lost Test Keyboard: Test Board.", "Reconnected Test Keyboard: Test Board."], Logger.Console);
    }

    [Fact]
    public async Task DisabledDevice_IsAnnouncedButStaysOffThroughReplugging()
    {
        _disabled.Add("a");
        var id = _provider.SimulateArrive(TestBoard.OneKey(), "a");
        await _host.AddAsync("Debug", () => _provider);
        await ExpectEventsAsync("prepared a off", "added a off");

        _provider.SimulateDepart(id);
        _provider.SimulateArrive(TestBoard.OneKey(), "a");
        await WaitAsync(() => _provider.Devices[0].ConnectionState == DeviceConnectionState.Connected);
        await DrawAsync();

        Assert.Empty(_surface.Devices);
        Assert.Empty(_provider.GetWrites(id));
    }

    [Fact]
    public async Task DeviceDisabledInTheApp_StaysOffThroughReplugging()
    {
        var id = _provider.SimulateArrive(TestBoard.OneKey(), "a");
        await _host.AddAsync("Debug", () => _provider);
        await ExpectEventsAsync("prepared a off", "added a on");

        _host.SetDisabled(_surface.Devices[0], true);
        _provider.SimulateDepart(id);
        await ExpectEventsAsync("prepared a off", "added a on", "lost a off");
        _provider.SimulateArrive(TestBoard.OneKey(), "a");
        await ExpectEventsAsync("prepared a off", "added a on", "lost a off", "returned a off");

        Assert.Empty(_surface.Devices);
    }

    [Fact]
    public async Task EnablingAnUnpluggedDevice_LightsItOnceItIsBack()
    {
        _disabled.Add("a");
        var id = _provider.SimulateArrive(TestBoard.OneKey(), "a");
        await _host.AddAsync("Debug", () => _provider);
        await ExpectEventsAsync("prepared a off", "added a off");
        var device = _provider.Devices[0];
        Paint(device);

        _provider.SimulateDepart(id);
        await ExpectEventsAsync("prepared a off", "added a off", "lost a off");
        _host.SetDisabled(device, false);
        _host.SetDisabled(device, false);
        _provider.SimulateArrive(TestBoard.OneKey(), "a");
        await ExpectEventsAsync("prepared a off", "added a off", "lost a off", "returned a on");
        await DrawAsync();

        Assert.Equal(200, _provider.GetWrites(id)[^1].Color.R);
    }

    [Fact]
    public async Task EnablingARemovedDevice_DoesNothing()
    {
        _disabled.Add("a");
        _provider.SimulateArrive(TestBoard.OneKey(), "a");
        await _host.AddAsync("Debug", () => _provider);
        var device = _provider.Devices[0];
        await _host.RemoveAsync("Debug");

        _host.SetDisabled(device, false);

        Assert.Empty(_surface.Devices);
    }

    [Fact]
    public async Task VendorAppRestarting_IsOneLineEachWay()
    {
        var a = _provider.SimulateArrive(TestBoard.OneKey(), "a");
        var b = _provider.SimulateArrive(TestBoard.OneKey(), "b");
        await _host.AddAsync("Debug", () => _provider);
        await WaitAsync(() => _events.Count == 4);
        foreach (var device in _surface.Devices) Paint(device);
        await DrawAsync();
        _events.Clear();
        Logger.Clear();

        _provider.SimulateSessionLost();
        // Long enough for several failed retries, which must stay quiet.
        await WaitAsync(() => _provider.State == ProviderState.Unavailable);
        await Task.Delay(200, Cancel);
        Assert.Equal(["[Debug] stopped responding. Its devices come back when it does."], Logger.Console);
        Assert.Equal(["lost a on", "lost b on"], _events.Order());

        _provider.ClearWrites();
        _provider.SimulateSessionRestored();
        await WaitAsync(() => _events.Count == 4);
        await WaitAsync(() => Logger.Console.Count == 2);
        await DrawAsync();

        Assert.Equal("[Debug] is connected.", Logger.Console.Last());
        Assert.Equal(200, _provider.GetWrites(a)[^1].Color.R);
        Assert.Equal(200, _provider.GetWrites(b)[^1].Color.R);
    }

    [Fact]
    public async Task VendorAppStartedLater_BringsItsDevices()
    {
        _provider.SimulateArrive(TestBoard.OneKey(), "a");
        _provider.SimulateSessionLost();

        var result = await _host.AddAsync("Debug", () => _provider);
        Assert.Equal(ProviderState.Unavailable, result!.State);
        Assert.Empty(_surface.Devices);

        _provider.SimulateSessionRestored();
        await ExpectEventsAsync("prepared a off", "added a on");
        await WaitAsync(() => Logger.Console.Count == 3);

        Assert.StartsWith("[Debug] is not available yet: ", Logger.Console[0]);
        Assert.Contains("[Debug] is connected.", Logger.Console);
    }

    [Fact]
    public async Task DeviceArrivingDuringAnAnimation_JoinsIt()
    {
        await _host.AddAsync("Debug", () => _provider);
        _host.Added += device => Paint(device);
        using var updates = _surface.StartUpdating(100);

        var id = _provider.SimulateArrive(TestBoard.OneKey(), "a");

        await WaitAsync(() => _provider.GetWrites(id).Any(w => w.Color.R == 200));
    }

    // CHROMATICS-1Z: on 3.2 a device removed while a frame was drawn threw.
    [Fact]
    public async Task DevicesComingAndGoingWhileDrawing_NeverBreakAFrame()
    {
        var failures = new ConcurrentQueue<Exception>();
        _surface.RendererFailed += (_, e) => failures.Enqueue(e.Exception);
        _host.Added += device => Paint(device);
        await _host.AddAsync("Debug", () => _provider);
        using var updates = _surface.StartUpdating(500);

        for (int i = 0; i < 25; i++)
        {
            // Another device type makes it a new device rather than a replugged one.
            var id = _provider.SimulateArrive(i % 2 == 0 ? TestBoard.OneKey() : TestBoard.OneKey(RGBDeviceType.Keypad), "a");
            await WaitAsync(() => _provider.Devices.Any(d => d.ConnectionState == DeviceConnectionState.Connected));
            await Task.Delay(5, Cancel);
            _provider.SimulateDepart(id);
            await WaitAsync(() => _provider.Devices.All(d => d.ConnectionState != DeviceConnectionState.Connected));
        }

        Assert.Empty(failures);
        Assert.Equal(25, _events.Count(e => e.StartsWith("added")));
        Assert.Equal(24, _events.Count(e => e.StartsWith("removed")));
        Assert.DoesNotContain(Logger.Console, line => line.Contains("fail", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task TurningOffWhileStarting_CancelsTheStart()
    {
        var slow = new SlowProvider("Slow");
        var starting = _host.AddAsync("Slow", () => slow);
        await slow.Connecting.Task.WaitAsync(_patience, Cancel);

        await _host.RemoveAsync("Slow").WaitAsync(_patience, Cancel);

        Assert.Null(await starting);
        Assert.Empty(_surface.Providers);
        Assert.Empty(Logger.Console);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => slow.StartAsync(Cancel));
    }

    [Fact]
    public async Task TurningOff_WaitsForAStartItCannotCancel()
    {
        using var creating = new ManualResetEventSlim();
        using var created = new ManualResetEventSlim();
        var starting = _host.AddAsync("Debug", () => { creating.Set(); created.Wait(_patience); return _provider; });
        Assert.True(creating.Wait(_patience, Cancel));
        var stopping = _host.RemoveAsync("Debug");

        await Task.Delay(100, Cancel);
        Assert.False(stopping.IsCompleted);

        created.Set();
        await stopping.WaitAsync(_patience, Cancel);
        Assert.Null(await starting);
        Assert.Empty(_surface.Providers);
    }

    [Fact]
    public async Task TurningBackOn_ReportsAFailureAgain()
    {
        DebugDeviceProvider Unreachable() { var provider = Provider("Debug"); provider.SimulateSessionLost(); return provider; }

        await _host.AddAsync("Debug", Unreachable);
        await _host.RemoveAsync("Debug");
        await _host.AddAsync("Debug", Unreachable);

        Assert.Equal(2, Logger.Console.Count(line => line.StartsWith("[Debug] is not available yet: ")));
    }

    [Fact]
    public async Task QuickClicks_EndOnTheLastOne()
    {
        var created = 0;
        DebugDeviceProvider Create() { Interlocked.Increment(ref created); return Provider("Debug"); }

        _ = _host.AddAsync("Debug", Create);
        _ = _host.RemoveAsync("Debug");
        _ = _host.AddAsync("Debug", Create);
        _ = _host.RemoveAsync("Debug");
        var last = await _host.AddAsync("Debug", Create);
        var again = await _host.AddAsync("Debug", Create);

        Assert.Equal(ProviderState.Ready, last!.State);
        Assert.Equal(ProviderState.Ready, again!.State);
        Assert.Single(_surface.Providers);
        Assert.InRange(created, 1, 3);
    }

    [Fact]
    public async Task TurningOff_RemovesTheDevicesWithoutCallingThemLost()
    {
        _provider.SimulateArrive(TestBoard.OneKey(), "a");
        await _host.AddAsync("Debug", () => _provider);
        await ExpectEventsAsync("prepared a off", "added a on");

        await _host.RemoveAsync("Debug");
        await _host.RemoveAsync("never added");

        await ExpectEventsAsync("prepared a off", "added a on", "removed a off");
        Assert.Equal(["Found Test Keyboard: Test Board."], Logger.Console);
    }

    [Fact]
    public async Task BlockedLibrary_LeavesTheOthersWorking()
    {
        Assert.Null(await _host.AddAsync("Blocked", () => throw new FileLoadException("not allowed")));
        Assert.Contains("[Blocked] A library failed to load", Assert.Single(Logger.Console));

        _provider.SimulateArrive(TestBoard.OneKey(), "a");
        await _host.AddAsync("Debug", () => _provider);
        Assert.Single(_surface.Devices);
    }

    [Fact]
    public async Task SetupThatThrows_StillAddsTheDevice()
    {
        using var surface = TestBoard.Surface();
        var host = new DeviceHost(surface, _ => throw new InvalidOperationException("bad layout"), _ => false);
        _provider.SimulateArrive(TestBoard.OneKey(), "a");

        await host.AddAsync("Debug", () => _provider);

        Assert.Single(surface.Devices);
        Assert.Contains("Could not set up Test Board: bad layout", Logger.Console);
        await host.CloseAsync(_patience);
    }

    [Fact]
    public async Task Close_TurnsEverythingOffAndRefusesMore()
    {
        _provider.SimulateArrive(TestBoard.OneKey(), "a");
        await _host.AddAsync("Debug", () => _provider);

        Assert.True(await _host.CloseAsync(_patience));

        Assert.Empty(_surface.Providers);
        Assert.Empty(_surface.Devices);
        Assert.Null(await _host.AddAsync("Late", () => Provider("Late")));
        Assert.Empty(_surface.Providers);
    }

    [Fact]
    public async Task Close_GivesUpOnAProviderThatHangs()
    {
        var hanging = new SlowProvider("Hanging");
        hanging.Connected.SetResult();
        await _host.AddAsync("Hanging", () => hanging);
        await _host.AddAsync("Debug", () => _provider);

        Assert.False(await _host.CloseAsync(TimeSpan.FromMilliseconds(500)));

        Assert.Contains("Gave up waiting for Hanging to close", Logger.Console.Last());
        Assert.Equal(ProviderState.Stopped, _provider.State);
        hanging.Disconnected.SetResult();
    }

    private static DebugDeviceProvider Provider(string name) => new(new DebugDeviceProviderOptions
    {
        Name = name,
        RecordWrites = true,
        Watch = { Debounce = TimeSpan.FromMilliseconds(10) },
        SessionRetry = { InitialDelay = TimeSpan.FromMilliseconds(20), MaxDelay = TimeSpan.FromMilliseconds(20) },
    });

    private static string Key(IRGBDevice device) => device.Id.ToString().Split(':')[1];

    private void Record(string what, IRGBDevice device, bool onSurface) =>
        _events.Enqueue($"{what} {Key(device)} {(onSurface ? "on" : "off")}");

    private EffectLedGroup Paint(IRGBDevice device) =>
        new(_surface, device.Leds) { Brush = new SolidColorBrush(Rgb.Of(200, 0, 0)) };

    private async Task DrawAsync()
    {
        _surface.Update();
        await _provider.WaitForPendingWritesAsync(Cancel);
    }

    private async Task ExpectEventsAsync(params string[] expected)
    {
        await WaitAsync(() => _events.Count >= expected.Length, orFail: false);
        Assert.Equal(expected, _events);
    }

    private static async Task WaitAsync(Func<bool> condition, bool orFail = true)
    {
        var end = DateTime.UtcNow + _patience;
        while (!condition() && DateTime.UtcNow < end) await Task.Delay(5, Cancel);
        if (orFail) Assert.True(condition(), "Timed out waiting.");
    }

    // Connects and disconnects only when told to.
    private sealed class SlowProvider(string name)
        : RGBDeviceProvider<RGBDeviceProviderOptions, DeviceDescriptor>(name, new RGBDeviceProviderOptions(), null)
    {
        public TaskCompletionSource Connecting { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Connected { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Disconnected { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async ValueTask ConnectSessionAsync(CancellationToken cancellationToken)
        {
            Connecting.TrySetResult();
            await Connected.Task.WaitAsync(cancellationToken);
        }

        protected override async ValueTask DisconnectSessionAsync(CancellationToken cancellationToken) => await Disconnected.Task;

        protected override IDeviceWatcher<DeviceDescriptor> CreateWatcher() => new StaticWatcher<DeviceDescriptor>([]);

        protected override RGBDevice CreateDevice(DeviceDescriptor descriptor) => throw new NotSupportedException();
    }
}
