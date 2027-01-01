using RGB.NET.Core;

namespace Chromatics.Extensions.RGB.NET;

/// <summary>
/// Reports devices coming and going. In version 4 an unplugged device keeps its
/// object and its LEDs, so a pulled cable and a removed device are different events.
/// </summary>
public sealed class DevicePresence : IDisposable
{
    private readonly IRGBDeviceProvider _provider;

    public DevicePresence(IRGBDeviceProvider provider)
    {
        _provider = provider;
        provider.DevicesChanged += OnDevicesChanged;
        provider.DeviceConnectionChanged += OnConnectionChanged;
    }

    /// <summary>A device this provider has not had before.</summary>
    public event Action<IRGBDevice>? Found;

    /// <summary>Unplugged. The device stays on the surface.</summary>
    public event Action<IRGBDevice>? Lost;

    /// <summary>Plugged back in.</summary>
    public event Action<IRGBDevice>? Returned;

    /// <summary>Removed for good.</summary>
    public event Action<IRGBDevice>? Gone;

    public void Dispose()
    {
        _provider.DevicesChanged -= OnDevicesChanged;
        _provider.DeviceConnectionChanged -= OnConnectionChanged;
    }

    private void OnDevicesChanged(object? sender, DevicesChangedEventArgs e)
    {
        foreach (var device in e.Removed) Gone?.Invoke(device);
        foreach (var device in e.Added) Found?.Invoke(device);
    }

    private void OnConnectionChanged(object? sender, DeviceConnectionChangedEventArgs e)
    {
        // Suspended is Chromatics letting go of a device, not a pulled cable.
        if (e.NewState == DeviceConnectionState.Disconnected)
            Lost?.Invoke(e.Device);
        else if (e.OldState == DeviceConnectionState.Disconnected && e.NewState == DeviceConnectionState.Connected)
            Returned?.Invoke(e.Device);
    }
}
