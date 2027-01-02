#nullable enable annotations

using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Helpers;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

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
    private readonly TimeSpan _settleTime;
    private readonly TimeSpan _handoverLimit;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Slot> _slots = [];
    private readonly HashSet<IRGBDevice> _announced = [];
    private bool _closed;
    private bool _released;
    private Task _handover = Task.CompletedTask;

    /// <param name="prepare">Identifies a new device and applies its layout and brightness, before it is drawn.</param>
    /// <param name="isDisabled">Whether the user turned the device off. Asked after <paramref name="prepare"/>.</param>
    /// <param name="settleTime">How long a provider has to stay connected before silence counts as an answer. 10 seconds if left out.</param>
    /// <param name="handoverLimit">How long to wait for a provider to let go of its devices. 10 seconds if left out.</param>
    public DeviceHost(RGBSurface surface, Action<IRGBDevice> prepare, Func<IRGBDevice, bool> isDisabled, TimeSpan? settleTime = null, TimeSpan? handoverLimit = null)
    {
        _handoverLimit = handoverLimit ?? TimeSpan.FromSeconds(10);
        _settleTime = settleTime ?? TimeSpan.FromSeconds(10);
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
            return slot.Enqueue(async () =>
            {
                var result = await StartAsync(slot, create, wanted).ConfigureAwait(false);
                await HandOverAsync(slot).ConfigureAwait(false);
                return result;
            });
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
    /// Lets a provider look for devices again, after a change it cannot see. One
    /// that is still starting does it afterwards.
    /// </summary>
    public Task SearchAgainAsync(string name)
    {
        lock (_lock)
        {
            if (_closed || !_slots.TryGetValue(name, out var slot)) return Task.CompletedTask;

            return slot.Enqueue(() =>
            {
                slot.Provider?.RequestRescan();
                return Task.FromResult(true);
            });
        }
    }

    /// <summary>
    /// Gives every device back to its own app, or takes them all back. Providers
    /// that start meanwhile follow.
    /// </summary>
    /// <returns>Done once every provider has changed hands or ran out of time.</returns>
    public Task SetReleasedAsync(bool released)
    {
        lock (_lock)
        {
            if (_closed || _released == released) return _handover;

            _released = released;
            if (_slots.Values.Any(slot => slot.Provider != null))
                Logger.WriteConsole(LoggerTypes.Devices, released
                    ? "Chromatics released your devices because \"Let other lighting apps control your devices while FFXIV is not running\" is turned on in Settings."
                    : "Chromatics is taking your devices back.");
            return _handover = HandOverAll();
        }
    }

    // Called under the lock. Providers don't wait for an earlier change of the
    // others, because one that hangs would keep all of them dark.
    private Task HandOverAll()
    {
        var all = new List<Task>();
        var restarts = new List<Task>();
        foreach (var slot in _slots.Values)
        {
            // Devices with the same name are numbered as they arrive, so providers
            // that have to start again take turns, as they do at launch.
            var takesTurn = slot.IsStopped && slot.IsIdle;
            Task[] earlier = takesTurn ? [.. restarts] : [];
            var change = slot.Enqueue(async () =>
            {
                await WaitForTurnAsync(earlier).ConfigureAwait(false);
                return await HandOverAsync(slot).ConfigureAwait(false);
            });
            all.Add(change);
            if (takesTurn) restarts.Add(change);
        }
        return Task.WhenAll(all);
    }

    private async Task WaitForTurnAsync(Task[] earlier)
    {
        try { await Task.WhenAll(earlier).WaitAsync(_handoverLimit).ConfigureAwait(false); }
        catch (TimeoutException) { /* an earlier one hangs, its number does not matter more than these lights */ }
    }

    // Reads what is wanted when its turn comes, because that can have changed again.
    private async Task<bool> HandOverAsync(Slot slot)
    {
        bool release;
        CancellationToken wanted;
        lock (_lock)
        {
            // Turned off, or about to be.
            if (_closed || slot.Provider == null || slot.Wanted == null || slot.IsReleased == _released) return false;
            release = slot.IsReleased = _released;
            wanted = slot.Wanted.Token;
        }

        var provider = slot.Provider;
        try
        {
            if (release && provider.SupportsControlHandoff) await LetGoAsync(slot, provider.ReleaseControlAsync()).ConfigureAwait(false);
            else if (release) await PauseAsync(slot, provider).ConfigureAwait(false);
            else if (slot.IsStopped) await RestartAsync(slot, provider, wanted).ConfigureAwait(false);
            else await TakeBackAsync(slot, provider, wanted).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { /* turned off meanwhile */ }
        catch (Exception ex)
        {
            Logger.WriteConsole(LoggerTypes.Error, $"[{slot.Name}] could not {(release ? "give its devices back" : "take its devices back")}: {ex.Message}", forwardToSentry: false);
        }
        return true;
    }

    private async Task TakeBackAsync(Slot slot, IRGBDeviceProvider provider, CancellationToken wanted)
    {
        try { await provider.ResumeControlAsync(wanted).ConfigureAwait(false); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Its devices would stay dark. A new connection is tried again until it works.
            Logger.WriteVerbose($"[{slot.Name}] could not resume and connects again: {ex.Message}");
            await PauseAsync(slot, provider).ConfigureAwait(false);
            await RestartAsync(slot, provider, wanted).ConfigureAwait(false);
        }
    }

    // For providers without a way to let go. The connection is closed as it is
    // on exit, but the provider keeps its place and the names it gave.
    private async Task PauseAsync(Slot slot, IRGBDeviceProvider provider)
    {
        slot.IsStopped = true;
        lock (_lock) slot.Version++;
        await LetGoAsync(slot, provider.StopAsync()).ConfigureAwait(false);
    }

    // Only the waiting ends. The provider goes on letting go, and a later start
    // waits for that by itself.
    private async Task LetGoAsync(Slot slot, Task release)
    {
        try { await release.WaitAsync(_handoverLimit).ConfigureAwait(false); }
        catch (TimeoutException)
        {
            Logger.WriteConsole(LoggerTypes.Devices, $"[{slot.Name}] is taking a long time to let go of its devices.");
            release.OnLateFailure(ex => Logger.WriteConsole(LoggerTypes.Error, $"[{slot.Name}] could not give its devices back: {ex.Message}", forwardToSentry: false));
        }
    }

    private static async Task RestartAsync(Slot slot, IRGBDeviceProvider provider, CancellationToken wanted)
    {
        slot.IsStopped = false;
        await provider.StartAsync(wanted).ConfigureAwait(false);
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
        lock (_lock) slot.Begin();
        provider.DevicesChanged += (_, e) => OnProviderDevicesChanged(slot, e);
        provider.DeviceConnectionChanged += (_, e) => OnConnectionChanged(slot, e);
        provider.StateChanged += (_, e) => OnStateChanged(slot, e);

        try
        {
            // Not owned by the surface, which would give up on a stop after five seconds.
            var result = await _surface.AddProviderAsync(provider, options =>
            {
                options.Filter = Admit;
                options.OwnsProvider = false;
            }, wanted).ConfigureAwait(false);
            slot.Provider = provider;
            ReportSlowStart(slot, provider, result);
            return result;
        }
        catch (Exception ex)
        {
            if (ex is not OperationCanceledException)
                Logger.WriteConsole(LoggerTypes.Error, $"[{slot.Name}] could not start: {ex.Message}",
                    sentryMessage: $"[{slot.Name}] could not start: {ex.GetType().Name}");
            await ReleaseAsync(slot, provider).ConfigureAwait(false);
            return null;
        }
    }

    private async Task<bool> StopAsync(Slot slot)
    {
        if (slot.Provider is not { } provider) return false;

        slot.Provider = null;
        await ReleaseAsync(slot, provider).ConfigureAwait(false);
        return true;
    }

    // Disposing alone waits five seconds and then leaves smart lights half
    // restored. Stopping first has no limit, CloseAsync sets one for exit.
    private async Task ReleaseAsync(Slot slot, IRGBDeviceProvider provider)
    {
        lock (_lock) slot.End();
        try
        {
            await _surface.RemoveProviderAsync(provider).ConfigureAwait(false);
            await provider.StopAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logger.WriteConsole(LoggerTypes.Error, $"[{slot.Name}] did not close cleanly: {ex.Message}",
                sentryMessage: $"[{slot.Name}] did not close cleanly: {ex.GetType().Name}");
        }
        await provider.DisposeAsync().ConfigureAwait(false);
    }

    // The surface asks once per device, before it draws it.
    private bool Admit(IRGBDevice device)
    {
        try { _prepare(device); }
        catch (Exception ex)
        {
            Logger.WriteConsole(LoggerTypes.Error, $"Could not set up {device.DeviceInfo.DeviceName}: {ex.Message}",
                sentryMessage: $"Could not set up a {Kind(device)}: {ex.GetType().Name}");
        }

        if (!IsDisabled(device)) return true;

        Announce(device);
        return false;
    }

    private bool IsDisabled(IRGBDevice device)
    {
        try { return _isDisabled(device); }
        catch (Exception ex)
        {
            Logger.WriteConsole(LoggerTypes.Error, $"Could not read whether {device.DeviceInfo.DeviceName} is turned off: {ex.Message}",
                sentryMessage: $"Could not read whether a {Kind(device)} is turned off: {ex.GetType().Name}");
            return false;
        }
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

        Logger.WriteConsole(LoggerTypes.Devices, $"Found {Describe(device)}.", sentryMessage: $"Found a {Kind(device)}.");
        Raise(Added, device);
    }

    // One subscriber that throws must not hide the device from the others, or
    // hide the other devices of the same change.
    private static void Raise(Action<IRGBDevice>? handlers, IRGBDevice device)
    {
        foreach (var handler in Delegate.EnumerateInvocationList(handlers))
        {
            try { handler(device); }
            catch (Exception ex)
            {
                Logger.WriteConsole(LoggerTypes.Error, $"Could not handle a change to {device.DeviceInfo.DeviceName}: {ex.Message}",
                    sentryMessage: $"Could not handle a change to a {Kind(device)}: {ex.GetType().Name}");
            }
        }
    }

    private void OnProviderDevicesChanged(Slot slot, DevicesChangedEventArgs e)
    {
        if (e.Added.Length > 0) ConfirmConnected(slot);

        foreach (var device in e.Removed)
        {
            bool unexplained;
            lock (_lock)
            {
                if (!_announced.Remove(device)) continue;
                slot.Missing.Remove(device);
                unexplained = !slot.ReportedLost.Remove(device) && !slot.IsEnding && !slot.IsStopped;
            }

            if (unexplained) Logger.WriteConsole(LoggerTypes.Devices, $"Lost {Describe(device)}.", sentryMessage: $"Lost a {Kind(device)}.");

            // The surface hears about it after us and would still list the device.
            _surface.Detach(device);
            Raise(Removed, device);
        }
    }

    private void OnConnectionChanged(Slot slot, DeviceConnectionChangedEventArgs e)
    {
        // Suspended is Chromatics letting go of a device, not a pulled cable.
        if (e.NewState == DeviceConnectionState.Disconnected)
        {
            // When the vendor app closes, one line about the provider covers all its devices.
            var explained = e.Reason == ConnectionChangeReason.SessionLost;
            lock (_lock) (explained ? slot.Missing : slot.ReportedLost).Add(e.Device);

            if (!explained) Logger.WriteConsole(LoggerTypes.Devices, $"Lost {Describe(e.Device)}.", sentryMessage: $"Lost a {Kind(e.Device)}.");
            Raise(Lost, e.Device);
        }
        else if (e.OldState == DeviceConnectionState.Disconnected && e.NewState is DeviceConnectionState.Connected or DeviceConnectionState.Suspended)
        {
            bool reportedLost;
            lock (_lock)
            {
                slot.Missing.Remove(e.Device);
                reportedLost = slot.ReportedLost.Remove(e.Device);
            }

            ConfirmConnected(slot);
            if (reportedLost) Logger.WriteConsole(LoggerTypes.Devices, $"Reconnected {Describe(e.Device)}.", sentryMessage: $"Reconnected a {Kind(e.Device)}.");
            Raise(Returned, e.Device);
        }
    }

    // A provider that cannot connect is retried for as long as it is on, so only the first failure is reported.
    private void OnStateChanged(Slot slot, ProviderStateChangedEventArgs e)
    {
        switch (e.NewState)
        {
            case ProviderState.Ready:
                _ = SettleAsync(slot);
                break;
            case ProviderState.Lost when slot.TryReport(_lock, Outage.Down):
                Logger.WriteConsole(LoggerTypes.Devices, $"[{slot.Name}] stopped responding. Its devices come back when it does.");
                break;
            case ProviderState.Unavailable when slot.TryReport(_lock, Outage.Down):
                Logger.WriteConsole(LoggerTypes.Error, $"[{slot.Name}] is not available yet: {Explain(e.Problem)}", forwardToSentry: false);
                break;
        }
    }

    private void ReportSlowStart(Slot slot, IRGBDeviceProvider provider, ProviderStartResult result)
    {
        if (result.Devices.Length > 0 || result.Problems.All(p => p.Kind != ProviderProblemKind.Timeout)) return;
        if (!slot.TryReport(_lock, Outage.Slow)) return;

        Logger.WriteConsole(LoggerTypes.Devices, $"[{slot.Name}] is slow to answer. Its devices appear when it does.");

        // It can have answered before the line above, and then nothing else would follow it.
        if (provider.State == ProviderState.Ready) _ = SettleAsync(slot);
    }

    // Ready comes before the first device list, and a list that fails ends it
    // again. Devices prove the connection at once. Without any, it has to last.
    private async Task SettleAsync(Slot slot)
    {
        int version;
        lock (_lock) version = ++slot.Version;
        await Task.Delay(_settleTime).ConfigureAwait(false);

        List<IRGBDevice> gone;
        lock (_lock)
        {
            if (slot.Version != version) return;
            gone = [.. slot.Missing];
            slot.Missing.Clear();
            slot.ReportedLost.UnionWith(gone);
        }

        ConfirmConnected(slot);
        foreach (var device in gone) Logger.WriteConsole(LoggerTypes.Devices, $"Lost {Describe(device)}.", sentryMessage: $"Lost a {Kind(device)}.");
    }

    private void ConfirmConnected(Slot slot)
    {
        lock (_lock)
        {
            if (slot.Reported == Outage.None) return;
            slot.Reported = Outage.None;
        }
        Logger.WriteConsole(LoggerTypes.Devices, $"[{slot.Name}] is connected.");
    }

    private static string Explain(ProviderProblem? problem)
    {
        var message = problem?.Message ?? "";
        return problem?.Exception is { } ex && !message.Contains(ex.Message) ? $"{message} {ex.Message}" : message;
    }

    // Smart lights carry the names people give their rooms, so Sentry only gets this.
    private static string Kind(IRGBDevice device) => $"{device.DeviceInfo.Manufacturer} {device.DeviceInfo.DeviceType}";

    private static string Describe(IRGBDevice device) =>
        $"{device.DeviceInfo.Manufacturer} {device.DeviceInfo.DeviceType}: {device.DeviceInfo.DeviceName}";

    private enum Outage { None, Slow, Down }

    private sealed class Slot(string name)
    {
        private Task _last = Task.CompletedTask;

        public string Name { get; } = name;
        public IRGBDeviceProvider? Provider { get; set; }

        /// <summary>Every change asked for so far is done.</summary>
        public bool IsIdle => _last.IsCompleted;

        /// <summary>Cancelled when the user turns the provider off.</summary>
        public CancellationTokenSource? Wanted { get; set; }

        // Everything below is read and written under the lock of the host.

        /// <summary>What the user was last told about the connection.</summary>
        public Outage Reported { get; set; }

        /// <summary>Its devices are with their own app.</summary>
        public bool IsReleased { get; set; }

        /// <summary>Released by closing the connection, so its devices left without a message.</summary>
        public volatile bool IsStopped;

        /// <summary>Changes with the connection, so an old wait knows it is out of date.</summary>
        public int Version { get; set; }

        /// <summary>It is being turned off, so its devices leave without a message.</summary>
        public bool IsEnding { get; private set; }

        /// <summary>Gone with the connection and not back yet. The user does not know which ones.</summary>
        public HashSet<IRGBDevice> Missing { get; } = [];

        public HashSet<IRGBDevice> ReportedLost { get; } = [];

        public void Begin()
        {
            IsEnding = false;
            IsReleased = false;
            IsStopped = false;
            Reported = Outage.None;
            Missing.Clear();
            ReportedLost.Clear();
        }

        public void End()
        {
            IsEnding = true;
            Version++;
        }

        public bool TryReport(Lock hostLock, Outage outage)
        {
            lock (hostLock)
            {
                if (outage == Outage.Down) Version++;
                if (IsEnding || Reported >= outage) return false;
                Reported = outage;
                return true;
            }
        }

        public Task<T> Enqueue<T>(Func<Task<T>> change)
        {
            var next = _last.ContinueWith(_ => change(), TaskScheduler.Default).Unwrap();
            _last = next;
            return next;
        }
    }
}
