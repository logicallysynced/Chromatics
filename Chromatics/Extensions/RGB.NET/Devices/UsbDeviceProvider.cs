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
public abstract class UsbDeviceProvider<TDevice>(string name) : OwnDeviceProvider<TDevice>(name, CreateOptions())
    where TDevice : RGBDevice, IOwnDevice
{
    /// <summary>
    /// True until the first search is done. Messages about missing or blocked
    /// devices are for then, or every other device plugged in repeats them.
    /// </summary>
    protected bool IsFirstSearch { get; private set; } = true;

    protected bool IsOpen(string devicePath) => OpenDevices.Any(d => string.Equals(d.DevicePath, devicePath, StringComparison.OrdinalIgnoreCase));

    /// <summary>The port is not part of the id, so a device can move to another one.</summary>
    protected DeviceId MakeId(int vendorId, int productId, string? product) => MakeId($"{vendorId:X4}-{productId:X4} {product}".Trim());

    protected override void OnConnecting()
    {
        IsFirstSearch = true;
        DeviceList.Local.Changed += OnDeviceListChanged;
    }

    protected override void OnDisconnected() => DeviceList.Local.Changed -= OnDeviceListChanged;

    protected abstract IAsyncEnumerable<TDevice> OpenNewUsbDevicesAsync(CancellationToken cancellationToken);

    protected sealed override async IAsyncEnumerable<TDevice> OpenNewDevicesAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var device in OpenNewUsbDevicesAsync(cancellationToken).ConfigureAwait(false)) yield return device;
        IsFirstSearch = false;
    }

    protected sealed override ValueTask<IReadOnlyCollection<string>?> ListPresentAsync(CancellationToken cancellationToken)
    {
        List<string> paths = [];
        try { paths.AddRange(DeviceList.Local.GetHidDevices().Select(hid => hid.DevicePath)); }
        catch (Exception ex)
        {
            // A device that leaves while Windows lists it can end the list. Nothing is closed on a guess.
            System.Diagnostics.Debug.WriteLine($"[{Name}] device list failed: {ex.Message}");
            return new(OpenDevices.Select(d => d.DevicePath!).ToList());
        }
        return new(paths);
    }

    private void OnDeviceListChanged(object? sender, DeviceListChangedEventArgs e) => DevicesMayHaveChanged();

    // Windows reports one plugged cable several times. Opening the device
    // before it settles gives a handle whose first write fails.
    private static RGBDeviceProviderOptions CreateOptions() => new() { Watch = { Debounce = TimeSpan.FromMilliseconds(1500) } };
}
