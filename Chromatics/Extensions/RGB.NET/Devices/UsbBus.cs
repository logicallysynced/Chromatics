#nullable enable annotations

using Chromatics.Helpers;
using HidSharp;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Extensions.RGB.NET.Devices;

/// <summary>The USB devices on this PC. Tests replace it with simulated ones.</summary>
public class UsbBus(DeviceList devices)
{
    public static UsbBus Local { get; } = new(DeviceList.Local);

    /// <summary>
    /// How long to wait after a change. Windows reports one plugged cable several
    /// times. Opening the device before it settles gives a handle whose first
    /// write fails.
    /// </summary>
    public virtual TimeSpan SettleTime => TimeSpan.FromMilliseconds(1500);

    public event EventHandler<DeviceListChangedEventArgs> Changed
    {
        add => devices.Changed += value;
        remove => devices.Changed -= value;
    }

    /// <summary>Throws if a device leaves while Windows lists it.</summary>
    public IReadOnlyList<HidDevice> List() => [.. devices.GetHidDevices()];

    public virtual bool TryReadCapabilities(HidDevice device, out HidCapabilities.HIDP_CAPS capabilities) =>
        HidCapabilities.TryRead(device.DevicePath, out capabilities);
}
