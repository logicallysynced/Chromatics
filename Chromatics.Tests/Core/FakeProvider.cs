using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Chromatics.Core.Providers;
using Chromatics.Extensions.RGB.NET.Devices;
using RGB.NET.Core;
using RGB.NET.Core.Provider;

namespace Chromatics.Tests.Core;

/// <summary>A registry entry around a provider that needs no hardware.</summary>
internal sealed class FakeEntry(Func<object?> prepare, string? noDevicesHint = null)
{
    private static int _count;

    public FakeEntry(FakeProvider provider) : this(() => provider) { }

    /// <summary>The setting, as the app last saved it.</summary>
    public volatile bool IsOn = true;

    public DeviceProviderEntry Entry => _entry ??= new()
    {
        Name = $"Fake {Interlocked.Increment(ref _count)}",
        IsEnabled = _ => IsOn,
        SetEnabled = (_, on) => IsOn = on,
        Prepare = _ => prepare()!,
        NoDevicesHint = noDevicesHint,
    };

    private DeviceProviderEntry? _entry;
}

/// <summary>Runs on the base class of our own providers, with devices a test plugs in.</summary>
internal sealed class FakeProvider : OwnDeviceProvider<FakeDevice>
{
    private readonly ConcurrentDictionary<string, string> _plugged = new();

    /// <param name="boards">Each is plugged into a port with the same name as the board.</param>
    public FakeProvider(params string[] boards) : this(TimeSpan.FromMilliseconds(10), boards) { }

    public FakeProvider(TimeSpan settle, params string[] boards) : this("Fake", settle, boards) { }

    /// <param name="name">Two providers with one name cannot run together.</param>
    public FakeProvider(string name, TimeSpan settle, string[] boards) : base(name, new RGBDeviceProviderOptions
    {
        SessionRetry = { InitialDelay = TimeSpan.FromMilliseconds(20), MaxDelay = TimeSpan.FromMilliseconds(20) },
        Watch = { Debounce = settle },
    })
    {
        foreach (var board in boards) _plugged[board] = board;
    }

    public volatile Exception? StartError;

    /// <summary>Holds up the search after the first device.</summary>
    public Task HoldSearch { get; init; } = Task.CompletedTask;

    /// <summary>False for a provider like the smart lights, which search once.</summary>
    public bool FollowsPlugs { get; init; } = true;

    /// <summary>Makes the port part of the id, as RGB.NET does for game controllers.</summary>
    public bool IdIsPort { get; init; }

    /// <summary>Something the user picked is not there.</summary>
    public volatile bool IsIncomplete;

    /// <summary>Said in every search that runs into it.</summary>
    public volatile string? Trouble;

    public TimeSpan Interval { get; init; } = TimeSpan.FromSeconds(30);

    public Action<FakeDevice> OnOpened { get; init; } = _ => { };

    public TimeSpan Limit { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>What the devices were told, in order.</summary>
    public ConcurrentQueue<string> Steps { get; } = new();

    public int Searches;

    public IEnumerable<FakeDevice> Open => OpenDevices;

    public void Plug(string board, string? port = null)
    {
        _plugged[port ?? board] = board;
        DevicesMayHaveChanged();
    }

    public void Unplug(string port)
    {
        _plugged.TryRemove(port, out _);
        DevicesMayHaveChanged();
    }

    public void SearchAgain() => DevicesMayHaveChanged();

    public DeviceId IdFor(string key) => MakeId(key);

    protected override TimeSpan RestoreLimit => Limit;

    protected override bool IsAnyMissing => IsIncomplete;

    protected override TimeSpan SearchInterval => Interval;

    protected override void OnConnecting()
    {
        if (StartError is { } error) throw error;
    }

    protected override ValueTask<IReadOnlyCollection<string>?> ListPresentAsync(CancellationToken cancellationToken) =>
        new(FollowsPlugs ? _plugged.Keys.ToList() : null);

    protected override async IAsyncEnumerable<FakeDevice> OpenNewDevicesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref Searches);
        if (Trouble is { } trouble) ReportMissing(trouble);
        foreach (var (port, board) in _plugged.OrderBy(p => p.Key))
        {
            if (OpenDevices.Any(d => d.DevicePath == port)) continue;

            var loop = GetUpdateLoop();
            loop.RetryDelay = TimeSpan.FromMilliseconds(5);
            var device = new FakeDevice(MakeId(IdIsPort ? port : board), board, port, new FakeQueue(loop), Steps);
            PauseIfDisabled(device);
            OnOpened(device);
            yield return device;
            await HoldSearch.WaitAsync(cancellationToken);
        }
    }
}

internal sealed class FakeDevice(DeviceId id, string name, string port, FakeQueue queue, ConcurrentQueue<string> steps)
    : OwnDevice<FakeDeviceInfo>(id, new FakeDeviceInfo(name), queue)
{
    public FakeQueue Hardware => queue;
    public Func<Task> Restore { get; set; } = () => Task.CompletedTask;

    public override string DevicePath => port;

    public override void BeginShutdown()
    {
        base.BeginShutdown();
        steps.Enqueue($"silence {name}");
    }

    public override async Task RestoreAsync()
    {
        steps.Enqueue($"restore {name}{(IsPaused ? " paused" : "")}");
        await Restore();
    }

    public override Task WakeAsync()
    {
        steps.Enqueue($"wake {name}{(IsPaused ? " paused" : "")}");
        return Task.CompletedTask;
    }

    public override void Close()
    {
        base.Close();
        steps.Enqueue($"close {name}");
    }

    protected override void InitializeLeds(LedCollection.Builder leds)
    {
        leds.Add(LedId.Custom1, new Point(0, 0), new Size(10));
        leds.Add(LedId.Custom2, new Point(10, 0), new Size(10));
    }
}

internal sealed class FakeDeviceInfo(string name) : IRGBDeviceInfo
{
    public RGBDeviceType DeviceType => RGBDeviceType.LedMatrix;
    public string DeviceName => name;
    public string Manufacturer => "Test";
    public string Model => name;
}

internal sealed class FakeQueue(DeviceUpdateLoop loop) : OwnUpdateQueue(loop)
{
    /// <summary>How many of the next frames do not arrive.</summary>
    public int Failures;

    /// <summary>The red of each LED in every frame that arrived.</summary>
    public ConcurrentQueue<byte[]> Frames { get; } = new();

    public void Break() => LoseConnection();

    protected override bool Paint(ReadOnlySpan<LedUpdate<LedId>> changed)
    {
        if (Interlocked.Decrement(ref Failures) >= 0) return false;

        var frame = new byte[changed.Length];
        for (var i = 0; i < frame.Length; i++) ToRgb255(changed[i].Color, out frame[i], out _, out _);
        Frames.Enqueue(frame);
        return true;
    }
}
