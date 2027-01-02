#nullable enable annotations

using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices;

/// <summary>A device of one of our own providers.</summary>
/// <param name="connection">What the device writes to, if it has one of its own. Closed with the device.</param>
public abstract class OwnDevice<TInfo>(DeviceId id, TInfo info, OwnUpdateQueue queue, IDisposable? connection = null)
    : RGBDevice<TInfo, LedId>(id, info, queue), IOwnDevice
    where TInfo : IRGBDeviceInfo
{
    public bool HasFailed => queue.HasFailed;

    public bool IsLost => queue.IsLost;

    public bool IsPaused => queue.IsPaused;

    public virtual string? DevicePath => null;

    public virtual void BeginShutdown() => queue.BeginShutdown();

    public virtual void Close() => connection?.Dispose();

    public void Pause() => queue.Pause();

    public virtual Task RestoreAsync() => queue.PutBackAsync();

    public void Resume()
    {
        queue.Resume();
        RequestFlush();
    }

    public virtual Task WakeAsync() => queue.WakeAsync();

    protected override bool TryResolveKey(LedId id, out LedId key)
    {
        key = id;
        return true;
    }
}

/// <summary>What <see cref="OwnDeviceProvider{TDevice}"/> needs from a device.</summary>
public interface IOwnDevice : ISwitchableDevice
{
    /// <summary>The last frame did not arrive, for example because the cable was pulled.</summary>
    bool HasFailed { get; }

    /// <summary>The connection is dead and the device has to be opened again.</summary>
    bool IsLost { get; }

    bool IsPaused { get; }

    /// <summary>Where the device is plugged in. Null for devices on the network.</summary>
    string? DevicePath { get; }

    void BeginShutdown();

    /// <summary>Lets go of the connection. Comes after the restore.</summary>
    void Close();
}
