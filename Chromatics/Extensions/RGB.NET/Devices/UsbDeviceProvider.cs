#nullable enable annotations

using HidSharp;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices;

/// <summary>Base of our providers for USB devices. They follow devices being plugged in and pulled out.</summary>
/// <param name="bus">Where the devices are plugged in. This PC if left out.</param>
public abstract class UsbDeviceProvider<TDevice>(string name, UsbBus? bus = null) : OwnDeviceProvider<TDevice>(name, CreateOptions(bus ?? UsbBus.Local))
    where TDevice : RGBDevice, IOwnDevice
{
    protected UsbBus Bus { get; } = bus ?? UsbBus.Local;

    /// <summary>
    /// True until the first search is done. Messages about missing or blocked
    /// devices are for then, or every other device plugged in repeats them.
    /// </summary>
    protected bool IsFirstSearch { get; private set; } = true;

    // An interface that does not say what it is for can stay that way for good.
    // After this many searches only a change on the USB bus starts another one.
    private const int MaxUnreadableSearches = 10;
    private int _unreadableSearches;
    private bool _isUnreadable;

    /// <summary>Searches again for an interface that does not say what it is for, but not forever.</summary>
    protected void TryUnreadableAgain() => _isUnreadable = true;

    protected bool IsOpen(string devicePath) => OpenDevices.Any(d => string.Equals(d.DevicePath, devicePath, StringComparison.OrdinalIgnoreCase));

    /// <summary>The port is not part of the id, so a device can move to another one.</summary>
    protected DeviceId MakeId(int vendorId, int productId, string? product) => MakeId($"{vendorId:X4}-{productId:X4} {product}".Trim());

    protected override void OnConnecting()
    {
        IsFirstSearch = true;
        Volatile.Write(ref _unreadableSearches, 0);
        Bus.Changed += OnDeviceListChanged;
    }

    protected override void OnDisconnected() => Bus.Changed -= OnDeviceListChanged;

    protected abstract IAsyncEnumerable<TDevice> OpenNewUsbDevicesAsync(CancellationToken cancellationToken);

    protected sealed override async IAsyncEnumerable<TDevice> OpenNewDevicesAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        _isUnreadable = false;
        await foreach (var device in OpenNewUsbDevicesAsync(cancellationToken).ConfigureAwait(false)) yield return device;
        IsFirstSearch = false;
        if (_isUnreadable && Interlocked.Increment(ref _unreadableSearches) <= MaxUnreadableSearches) TryAgainLater();
    }

    protected sealed override ValueTask<IReadOnlyCollection<string>?> ListPresentAsync(CancellationToken cancellationToken)
    {
        List<string> paths = [];
        try { paths.AddRange(Bus.List().Select(hid => hid.DevicePath)); }
        catch (Exception ex)
        {
            // A device that leaves while Windows lists it can end the list. Nothing is closed on a guess.
            System.Diagnostics.Debug.WriteLine($"[{Name}] device list failed: {ex.Message}");
            return new(OpenDevices.Select(d => d.DevicePath!).ToList());
        }
        return new(paths);
    }

    private void OnDeviceListChanged(object? sender, DeviceListChangedEventArgs e)
    {
        Volatile.Write(ref _unreadableSearches, 0);
        DevicesMayHaveChanged();
    }

    private static RGBDeviceProviderOptions CreateOptions(UsbBus bus) => new() { Watch = { Debounce = bus.SettleTime, FallbackPollInterval = bus.RetryInterval } };
}
