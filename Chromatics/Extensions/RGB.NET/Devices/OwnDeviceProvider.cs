#nullable enable annotations

using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Helpers;
using Chromatics.Layers;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices;

/// <summary>
/// Base of the providers we wrote ourselves. They open a device and read what
/// it shows before RGB.NET hears about it, so a device arrives ready to paint.
/// </summary>
public abstract class OwnDeviceProvider<TDevice> : RGBDeviceProvider<RGBDeviceProviderOptions, ReadyDevice<TDevice>>
    where TDevice : RGBDevice, IOwnDevice
{
    // Only the device search and the end of a session use it, and those never overlap.
    private readonly List<TDevice> _open = [];
    private readonly HashSet<string> _reported = [];
    private readonly HashSet<string> _stillWrong = [];
    private readonly TimeSpan _settleTime;
    private readonly Timer _afterChange;
    private readonly Timer _nextSearch;
    private long _settledAt;
    private bool _hasSearched;
    private bool _isRetryWanted;
    private ChannelWatcher<ReadyDevice<TDevice>>? _watcher;

    /// <param name="options">The debounce is how long devices get to settle before they are opened.</param>
    protected OwnDeviceProvider(string name, RGBDeviceProviderOptions? options = null)
        : base(name, options ?? new RGBDeviceProviderOptions(), new ConsoleLoggerFactory())
    {
        // RGB.NET would wait after the search, when the devices are already open.
        _settleTime = Options.Watch.Debounce;
        Options.Watch.Debounce = TimeSpan.Zero;

        _afterChange = new Timer(_ => _watcher?.RequestSnapshot());
        _nextSearch = new Timer(_ => _watcher?.RequestSnapshot());
    }

    /// <summary>The devices opened so far in this session.</summary>
    protected IReadOnlyList<TDevice> OpenDevices => _open;

    /// <summary>Opens the devices that are not in <see cref="OpenDevices"/> yet.</summary>
    protected abstract IAsyncEnumerable<TDevice> OpenNewDevicesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The <see cref="IOwnDevice.DevicePath"/> of everything plugged in, for
    /// providers whose devices come and go. Null for the others. They keep their
    /// connections and only search again while <see cref="IsAnyMissing"/>.
    /// </summary>
    protected virtual ValueTask<IReadOnlyCollection<string>?> ListPresentAsync(CancellationToken cancellationToken) => new((IReadOnlyCollection<string>?)null);

    /// <summary>Called before every search. Override <see cref="KeepsSearching"/> too if it has to run on a schedule.</summary>
    protected virtual Task CheckOpenDevicesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Whether something the user picked is not open. It is then looked for every <see cref="SearchInterval"/>.</summary>
    protected virtual bool IsAnyMissing => false;

    /// <summary>Whether to search every <see cref="SearchInterval"/> even when nothing is missing.</summary>
    protected virtual bool KeepsSearching => false;

    protected virtual TimeSpan SearchInterval => Options.Watch.FallbackPollInterval;

    /// <summary>
    /// Whether a light that stopped taking frames answers again. Until then it
    /// stays lost, or every attempt tells the user that it is back.
    /// </summary>
    protected virtual bool IsAnswering(TDevice device) => true;

    /// <summary>The wait between two lights that are put back, for those that drop requests sent at once.</summary>
    protected virtual TimeSpan RestorePacing => TimeSpan.Zero;

    /// <summary>How long one light may take to be put back.</summary>
    protected virtual TimeSpan RestoreLimit => TimeSpan.FromSeconds(5);

    /// <summary>Called before the first search.</summary>
    protected virtual void OnConnecting() { }

    /// <summary>Called once every device is closed.</summary>
    protected virtual void OnDisconnected() { }

    /// <summary>Searches again once the devices had time to settle. Changes that come in a burst are handled as one.</summary>
    protected void DevicesMayHaveChanged()
    {
        Volatile.Write(ref _settledAt, Environment.TickCount64 + (long)_settleTime.TotalMilliseconds);
        _afterChange.Change(_settleTime, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Searches again after <see cref="SearchInterval"/>, for a device that is there but could not be opened.</summary>
    protected void TryAgainLater() => _isRetryWanted = true;

    /// <summary>Whether the device with this key is open.</summary>
    protected bool IsKeyOpen(string? hardwareKey)
    {
        var id = new DeviceId(Name, CleanKey(hardwareKey));
        return _open.Any(d => d.Id == id);
    }

    private static string CleanKey(string? hardwareKey)
    {
        var key = DeviceId.RemoveControlCharacters(hardwareKey ?? "");
        return string.IsNullOrWhiteSpace(key) ? "unknown" : key;
    }

    /// <summary>
    /// An id no open device has. Devices with the same key are numbered. Use a
    /// key that survives a change of address or USB port, or the device comes
    /// back as another one and loses its layers.
    /// </summary>
    protected DeviceId MakeId(string? hardwareKey)
    {
        var key = CleanKey(hardwareKey);
        var id = new DeviceId(Name, key);
        for (var number = 2; _open.Any(d => d.Id == id); number++) id = new DeviceId(Name, $"{key} #{number}");
        return id;
    }

    /// <summary>
    /// Whether the user turned the device off in the Mappings tab. It is then
    /// paused from the start and must not be switched on.
    /// </summary>
    protected static bool PauseIfDisabled(TDevice device)
    {
        if (!MappingLayers.IsDeviceDisabled(RGBController.GetSavedId(device))) return false;

        device.Pause();
        return true;
    }

    /// <summary>Tells the user that a device is missing. The next searches stay quiet about it while that lasts.</summary>
    protected void ReportMissing(string message)
    {
        _stillWrong.Add(message);
        if (_reported.Add(message)) Core.Logger.WriteConsole(LoggerTypes.Devices, $"[{Name}] {message}", forwardToSentry: false);
    }

    /// <summary>
    /// Like <see cref="ReportMissing"/>, for an error. A light or bridge that does
    /// not answer is the user's network, so that stays out of Sentry, and so does
    /// the message, because it can name a light or an address. What failed is
    /// tried again later.
    /// </summary>
    protected void ReportFailure(string what, Exception ex)
    {
        TryAgainLater();
        _stillWrong.Add(what);
        if (!_reported.Add(what)) return;

        var unreachable = NetworkFailureHelper.IsUnreachable(ex);
        Core.Logger.WriteConsole(unreachable ? LoggerTypes.Devices : LoggerTypes.Error, $"[{Name}] {what}: {ex.Message}",
            forwardToSentry: !unreachable, sentryMessage: $"[{Name}] a device or search failed: {ex.GetType().Name}");
    }

    protected sealed override ValueTask ConnectSessionAsync(CancellationToken cancellationToken)
    {
        OnConnecting();
        return ValueTask.CompletedTask;
    }

    protected sealed override IDeviceWatcher<ReadyDevice<TDevice>> CreateWatcher() => _watcher = new(SearchAsync);

    private async ValueTask<ImmutableArray<ReadyDevice<TDevice>>> SearchAsync(CancellationToken cancellationToken)
    {
        await WaitUntilSettledAsync(cancellationToken).ConfigureAwait(false);
        _isRetryWanted = false;
        _stillWrong.Clear();

        await CheckOpenDevicesAsync(cancellationToken).ConfigureAwait(false);
        var present = await ListPresentAsync(cancellationToken).ConfigureAwait(false);

        // Before the search, so a device that moved to another port gets its id back.
        foreach (var device in _open.ToList())
            if (device.IsLost || (present != null && (device.HasFailed || !present.Contains(device.DevicePath, StringComparer.OrdinalIgnoreCase)))) Close(device);

        if (present != null || !_hasSearched || IsAnyMissing)
        {
            // Kept one by one, because a stop can interrupt the search and still has to put back the ones already opened.
            await foreach (var device in OpenNewDevicesAsync(cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
                _open.Add(device);

            _hasSearched = true;
        }

        // After failed frames RGB.NET searches once, when its wait for the device is
        // over. Its timer can run out a few milliseconds early, and then it ignores
        // the device and never asks again.
        if (Devices.Any(d => d.ConnectionState == DeviceConnectionState.Disconnected))
            await Task.Delay(50, cancellationToken).ConfigureAwait(false);

        _reported.IntersectWith(_stillWrong);
        if (_isRetryWanted || IsAnyMissing || KeepsSearching) _nextSearch.Change(SearchInterval, Timeout.InfiniteTimeSpan);
        return Describe(_open.Where(d => d.ConnectionState != DeviceConnectionState.Disconnected || IsAnswering(d)));
    }

    // A search can also come from the timer or from RGB.NET after failed frames,
    // in the moment a device is plugged in.
    private async Task WaitUntilSettledAsync(CancellationToken cancellationToken)
    {
        while (Volatile.Read(ref _settledAt) - Environment.TickCount64 is > 0 and var left)
            await Task.Delay((int)left, cancellationToken).ConfigureAwait(false);
    }

    // Without the signature, a device replugged before the search counts as the
    // one that is still connected, and its new connection is never used.
    private static ImmutableArray<ReadyDevice<TDevice>> Describe(IEnumerable<TDevice> devices) =>
        [.. devices.Select(d => new ReadyDevice<TDevice>(d) { LedSignature = LedSetSignature.From(new LedMapping<TDevice> { { LedId.Invalid, d } }) })];

    protected sealed override RGBDevice CreateDevice(ReadyDevice<TDevice> descriptor) => descriptor.Device;

    // The same object is a light that answers again. A new one has another handle, so it replaces the old device.
    protected sealed override bool TryRebind(RGBDevice device, ReadyDevice<TDevice> descriptor) => ReferenceEquals(device, descriptor.Device);

    protected sealed override async ValueTask DisconnectSessionAsync(CancellationToken cancellationToken)
    {
        foreach (var device in _open) device.BeginShutdown();

        // One after another: a bridge drops most requests that arrive at once.
        foreach (var device in _open)
        {
            if (RestorePacing > TimeSpan.Zero) await Task.Delay(RestorePacing, cancellationToken).ConfigureAwait(false);
            await RestoreAsync(device).ConfigureAwait(false);
        }

        foreach (var device in _open.ToList()) Close(device);
        _hasSearched = false;
        _reported.Clear();
        OnDisconnected();
    }

    private async Task RestoreAsync(TDevice device)
    {
        var restore = Task.CompletedTask;
        try
        {
            restore = device.RestoreAsync();
            await restore.WaitAsync(RestoreLimit).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            restore.OnLateFailure(ex => Core.Logger.WriteVerbose($"[{Name}] {device.DeviceInfo.DeviceName} could not go back to how it was: {ex.Message}"));
            Core.Logger.WriteConsole(LoggerTypes.Devices, $"[{Name}] {device.DeviceInfo.DeviceName} took too long to go back to how it was.", forwardToSentry: false);
        }
        catch (Exception ex)
        {
            Core.Logger.WriteConsole(LoggerTypes.Devices, $"[{Name}] {device.DeviceInfo.DeviceName} could not go back to how it was: {ex.Message}", forwardToSentry: false);
        }
    }

    private void Close(TDevice device)
    {
        _open.Remove(device);
        try { device.Close(); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[{Name}] close failed: {ex.Message}"); }
    }
}

/// <summary>A device that is already open.</summary>
public sealed record ReadyDevice<TDevice>(TDevice Device)
    : DeviceDescriptor(Device.Id, Device.DeviceInfo.DeviceType, Device.DeviceInfo.Manufacturer, Device.DeviceInfo.Model)
    where TDevice : RGBDevice;
