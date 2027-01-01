using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Helpers;
using RGB.NET.Core;

namespace Chromatics.Extensions.RGB.NET;

/// <summary>
/// Turns providers on and off for the surface and reports devices coming and
/// going. In version 4 an unplugged device keeps its object and its LEDs, so a
/// pulled cable and a removed device are different events.
/// </summary>
public sealed class DeviceHost
{
    private readonly RGBSurface _surface;
    private readonly Action<IRGBDevice> _prepare;
    private readonly Func<IRGBDevice, bool> _isDisabled;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Slot> _slots = [];
    private readonly HashSet<IRGBDevice> _announced = [];
    private bool _closed;

    /// <param name="prepare">Identifies a new device and applies its layout and brightness, before it is drawn.</param>
    /// <param name="isDisabled">Whether the user turned the device off. Asked after <paramref name="prepare"/>.</param>
    public DeviceHost(RGBSurface surface, Action<IRGBDevice> prepare, Func<IRGBDevice, bool> isDisabled)
    {
        _surface = surface;
        _prepare = prepare;
        _isDisabled = isDisabled;
        surface.DevicesChanged += OnSurfaceDevicesChanged;
    }

    /// <summary>A new device, on the surface unless the user disabled it.</summary>
    public event Action<IRGBDevice>? Added;

    /// <summary>Unplugged, or its vendor app closed. The device keeps its place on the surface.</summary>
    public event Action<IRGBDevice>? Lost;

    public event Action<IRGBDevice>? Returned;

    /// <summary>Gone for good. The same hardware comes back as another object.</summary>
    public event Action<IRGBDevice>? Removed;

    /// <summary>
    /// Turns a provider on in the background. Changes to one provider run in the
    /// order they were asked for.
    /// </summary>
    /// <param name="create">Creates the provider. Vendor types belong inside it, where a blocked library can be caught.</param>
    /// <returns>How the start went, or null if it was blocked or turned off again.</returns>
    public Task<ProviderStartResult?> AddAsync(string name, Func<object?> create)
    {
        lock (_lock)
        {
            if (_closed) return Task.FromResult<ProviderStartResult?>(null);

            if (!_slots.TryGetValue(name, out var slot))
                _slots[name] = slot = new Slot(name);
            var wanted = (slot.Wanted ??= new CancellationTokenSource()).Token;
            return slot.Enqueue(() => StartAsync(slot, create, wanted));
        }
    }

    /// <summary>Turns a provider off. A start that is still running is cancelled.</summary>
    public Task RemoveAsync(string name)
    {
        lock (_lock)
        {
            if (!_slots.TryGetValue(name, out var slot)) return Task.CompletedTask;

            // Async because a cancelled start runs on into provider events, which must not happen under this lock.
            _ = slot.Wanted?.CancelAsync();
            slot.Wanted = null;
            return slot.Enqueue(() => StopAsync(slot));
        }
    }

    /// <summary>
    /// Takes a device off the surface or puts it back. Works while it is
    /// unplugged, and lasts through replugging.
    /// </summary>
    public void SetDisabled(IRGBDevice device, bool disabled)
    {
        if (disabled)
        {
            _surface.Detach(device);
            return;
        }

        try { _surface.Attach(device); }
        catch (InvalidOperationException) { /* already on, or removed by its provider */ }
    }

    /// <summary>
    /// Turns every provider off at once, because putting smart lights back takes
    /// seconds each. Returns false if some had to be left behind.
    /// </summary>
    public async Task<bool> CloseAsync(TimeSpan limit)
    {
        string[] names;
        lock (_lock)
        {
            _closed = true;
            names = [.. _slots.Keys];
        }

        var closing = names.Select(name => (Name: name, Task: RemoveAsync(name))).ToList();
        try
        {
            await Task.WhenAll(closing.Select(c => c.Task)).WaitAsync(limit).ConfigureAwait(false);
            return true;
        }
        catch (TimeoutException)
        {
            var late = string.Join(", ", closing.Where(c => !c.Task.IsCompleted).Select(c => c.Name));
            Logger.WriteConsole(LoggerTypes.Devices, $"Gave up waiting for {late} to close. Some lights may keep their last colour.");
            return false;
        }
        finally
        {
            _surface.DevicesChanged -= OnSurfaceDevicesChanged;
        }
    }

    private async Task<ProviderStartResult?> StartAsync(Slot slot, Func<object?> create, CancellationToken wanted)
    {
        if (wanted.IsCancellationRequested) return null;
        if (slot.Provider is { } running) return new ProviderStartResult(running.State, running.Devices, []);

        IRGBDeviceProvider? provider = null;
        AssemblyLoadGuard.TryRun(slot.Name, () => provider = create() as IRGBDeviceProvider);
        if (provider == null) return null;

        // Before the start, so nothing that happens during it is missed.
        EventHandler<ProviderStateChangedEventArgs> onState = (_, e) => OnStateChanged(slot, e);
        provider.DevicesChanged += OnProviderDevicesChanged;
        provider.DeviceConnectionChanged += OnConnectionChanged;
        provider.StateChanged += onState;

        try
        {
            var result = await _surface.AddProviderAsync(provider, options => options.Filter = Admit, wanted).ConfigureAwait(false);
            slot.Provider = provider;
            return result;
        }
        catch (Exception ex)
        {
            if (ex is not OperationCanceledException)
                Logger.WriteConsole(LoggerTypes.Error, $"[{slot.Name}] could not start: {ex.Message}");
            await provider.DisposeAsync().ConfigureAwait(false);
            return null;
        }
    }

    private async Task<bool> StopAsync(Slot slot)
    {
        if (slot.Provider is not { } provider) return false;

        slot.Provider = null;
        slot.Reported = false;
        try { await _surface.RemoveProviderAsync(provider).ConfigureAwait(false); }
        catch (Exception ex)
        {
            Logger.WriteConsole(LoggerTypes.Error, $"[{slot.Name}] did not close cleanly: {ex.Message}");
        }
        return true;
    }

    // The surface asks once per device, before it draws it.
    private bool Admit(IRGBDevice device)
    {
        try { _prepare(device); }
        catch (Exception ex)
        {
            Logger.WriteConsole(LoggerTypes.Error, $"Could not set up {device.DeviceInfo.DeviceName}: {ex.Message}");
        }

        if (!_isDisabled(device)) return true;

        Announce(device);
        return false;
    }

    // Raised once the devices are on the surface, so a running animation can take them in.
    private void OnSurfaceDevicesChanged(object? sender, DevicesChangedEventArgs e)
    {
        foreach (var device in e.Added) Announce(device);
    }

    private void Announce(IRGBDevice device)
    {
        lock (_lock)
            if (!_announced.Add(device)) return;

        Logger.WriteConsole(LoggerTypes.Devices, $"Found {Describe(device)}.");
        Added?.Invoke(device);
    }

    private void OnProviderDevicesChanged(object? sender, DevicesChangedEventArgs e)
    {
        foreach (var device in e.Removed)
        {
            lock (_lock)
                if (!_announced.Remove(device)) continue;
            Removed?.Invoke(device);
        }
    }

    private void OnConnectionChanged(object? sender, DeviceConnectionChangedEventArgs e)
    {
        // Suspended is Chromatics letting go of a device, not a pulled cable.
        if (e.NewState == DeviceConnectionState.Disconnected)
        {
            // When the vendor app closes, one line about the provider covers all its devices.
            if (e.Reason != ConnectionChangeReason.SessionLost)
                Logger.WriteConsole(LoggerTypes.Devices, $"Lost {Describe(e.Device)}.");
            Lost?.Invoke(e.Device);
        }
        else if (e.OldState == DeviceConnectionState.Disconnected && e.NewState == DeviceConnectionState.Connected)
        {
            if (e.Reason != ConnectionChangeReason.SessionRestored)
                Logger.WriteConsole(LoggerTypes.Devices, $"Reconnected {Describe(e.Device)}.");
            Returned?.Invoke(e.Device);
        }
    }

    // A provider that cannot connect is retried for as long as it is on, so only the first failure is reported.
    private static void OnStateChanged(Slot slot, ProviderStateChangedEventArgs e)
    {
        switch (e.NewState)
        {
            case ProviderState.Ready when slot.Reported:
                slot.Reported = false;
                Logger.WriteConsole(LoggerTypes.Devices, $"[{slot.Name}] is connected.");
                break;
            case ProviderState.Lost when !slot.Reported:
                slot.Reported = true;
                Logger.WriteConsole(LoggerTypes.Devices, $"[{slot.Name}] stopped responding. Its devices come back when it does.");
                break;
            case ProviderState.Unavailable when !slot.Reported:
                slot.Reported = true;
                Logger.WriteConsole(LoggerTypes.Error, $"[{slot.Name}] is not available yet: {e.Problem?.Message}", forwardToSentry: false);
                break;
        }
    }

    private static string Describe(IRGBDevice device) =>
        $"{device.DeviceInfo.Manufacturer} {device.DeviceInfo.DeviceType}: {device.DeviceInfo.DeviceName}";

    private sealed class Slot(string name)
    {
        private Task _last = Task.CompletedTask;

        public string Name { get; } = name;
        public IRGBDeviceProvider? Provider { get; set; }

        /// <summary>Cancelled when the user turns the provider off.</summary>
        public CancellationTokenSource? Wanted { get; set; }

        /// <summary>The user has been told it is not connected.</summary>
        public bool Reported { get; set; }

        public Task<T> Enqueue<T>(Func<Task<T>> change)
        {
            var next = _last.ContinueWith(_ => change(), TaskScheduler.Default).Unwrap();
            _last = next;
            return next;
        }
    }
}
