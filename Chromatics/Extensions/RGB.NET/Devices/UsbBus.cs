#nullable enable annotations

using Chromatics.Helpers;
using HidSharp;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Chromatics.Extensions.RGB.NET.Devices;

/// <summary>The USB devices on this PC. Tests replace it with simulated ones.</summary>
public partial class UsbBus(DeviceList devices)
{
    public static UsbBus Local { get; } = new(DeviceList.Local);

    /// <summary>
    /// How long to wait after a change. Windows reports one plugged cable several
    /// times. Opening the device before it settles gives a handle whose first
    /// write fails.
    /// </summary>
    public virtual TimeSpan SettleTime => TimeSpan.FromMilliseconds(1500);

    /// <summary>How long until a device that could not be opened is tried again. Another app closing it is not reported.</summary>
    public virtual TimeSpan RetryInterval => TimeSpan.FromSeconds(30);

    public event EventHandler<DeviceListChangedEventArgs> Changed
    {
        add => devices.Changed += value;
        remove => devices.Changed -= value;
    }

    /// <summary>Throws if a device leaves while Windows lists it.</summary>
    public IReadOnlyList<HidDevice> List() => [.. devices.GetHidDevices()];

    public virtual bool TryReadCapabilities(HidDevice device, out HidCapabilities.HIDP_CAPS capabilities) =>
        HidCapabilities.TryRead(device.DevicePath, out capabilities);

    /// <summary>Null if Windows does not allow it.</summary>
    public virtual IHidControl? OpenControl(HidDevice device) => HidControl.TryOpen(device.DevicePath);

    /// <summary>
    /// The interfaces that take lighting commands, one for each device. A second
    /// one of the same device would double the traffic and make the lights flicker.
    /// </summary>
    /// <param name="isKnown">Which vendor and product ids to look at.</param>
    /// <param name="reportLength">Windows can split one interface into several. The one with the longest report takes the commands.</param>
    /// <param name="onUnreadable">Called for each interface that does not say what it is for. It is left out, because commands for the lights can break something else.</param>
    public IReadOnlyList<HidDevice> FindLighting(Func<HidDevice, bool> isKnown, int interfaceNumber, ushort usagePage, Func<HidCapabilities.HIDP_CAPS, int> reportLength, Action? onUnreadable = null)
    {
        IReadOnlyList<HidDevice> all;
        try { all = List(); }
        catch { return []; }

        var found = new Dictionary<string, (HidDevice Hid, int Length)>(StringComparer.OrdinalIgnoreCase);
        foreach (var hid in all)
        {
            if (!isKnown(hid)) continue;

            // A device with a single interface has no number in its path.
            var number = InterfaceNumber().Match(hid.DevicePath);
            if (number.Success && Convert.ToInt32(number.Groups[1].Value, 16) != interfaceNumber) continue;

            if (!TryReadCapabilities(hid, out var caps))
            {
                onUnreadable?.Invoke();
                continue;
            }
            if (caps.UsagePage != usagePage) continue;

            var length = reportLength(caps);
            var device = CollectionNumber().Replace(hid.DevicePath, "");
            if (!found.TryGetValue(device, out var other) || length > other.Length) found[device] = (hid, length);
        }
        return [.. found.Values.Select(f => f.Hid)];
    }

    /// <summary>Empty if the device does not say.</summary>
    public static string ReadName(Func<string?> read)
    {
        try { return read() ?? ""; }
        catch { return ""; }
    }

    [GeneratedRegex("[&#]mi_([0-9a-f]{2})", RegexOptions.IgnoreCase)]
    private static partial Regex InterfaceNumber();

    // In "&mi_01&col05#8&1a2b3c4d&0&0004#" the parts that differ are "&col05" and "&0004".
    [GeneratedRegex("&col[0-9a-f]{2}|&[0-9a-f]{4}(?=#)", RegexOptions.IgnoreCase)]
    private static partial Regex CollectionNumber();
}
