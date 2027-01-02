#nullable enable annotations

using Chromatics.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Enumeration;
using Windows.Devices.Lights;
using Windows.System;
using WinColor = Windows.UI.Color;

namespace Chromatics.Extensions.RGB.NET.Devices.DynamicLighting;

/// <summary>The Dynamic Lighting devices Windows lists. Tests replace it with simulated ones.</summary>
public class WindowsLamps
{
    private DeviceWatcher? _watcher;

    /// <summary>A device was plugged in or pulled out.</summary>
    public event Action? Changed;

    /// <summary>How long to wait after a change, because Windows can report one cable several times.</summary>
    public virtual TimeSpan SettleTime => TimeSpan.FromMilliseconds(250);

    /// <summary>How long until a device that could not be opened is tried again.</summary>
    public virtual TimeSpan RetryInterval => TimeSpan.FromSeconds(30);

    public virtual void StartWatching()
    {
        try
        {
            _watcher = DeviceInformation.CreateWatcher(LampArray.GetDeviceSelector());
            _watcher.Added += OnAdded;
            _watcher.Removed += OnRemoved;
            _watcher.Start();
        }
        catch (Exception ex)
        {
            Core.Logger.WriteConsole(LoggerTypes.Devices, $"[DynamicLighting] Windows does not report new devices: {ex.Message}", forwardToSentry: false);
        }
    }

    public virtual void StopWatching()
    {
        if (_watcher is not { } watcher) return;

        _watcher = null;
        watcher.Added -= OnAdded;
        watcher.Removed -= OnRemoved;
        try { watcher.Stop(); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[DynamicLighting] watcher stop failed: {ex.Message}"); }
    }

    public virtual async Task<IReadOnlyList<(string Id, string Name)>> ListAsync(CancellationToken cancellationToken)
    {
        var found = await DeviceInformation.FindAllAsync(LampArray.GetDeviceSelector()).AsTask(cancellationToken).ConfigureAwait(false);
        return [.. found.Select(d => (d.Id, d.Name))];
    }

    public virtual async Task<ILamps?> OpenAsync(string id) =>
        await LampArray.FromIdAsync(id).AsTask().ConfigureAwait(false) is { } lamps ? new Lamps(lamps) : null;

    protected void RaiseChanged() => Changed?.Invoke();

    private void OnAdded(DeviceWatcher sender, DeviceInformation device) => RaiseChanged();

    private void OnRemoved(DeviceWatcher sender, DeviceInformationUpdate device) => RaiseChanged();

    private sealed class Lamps(LampArray lamps) : ILamps
    {
        public int Count => lamps.LampCount;
        public LampArrayKind Kind => lamps.LampArrayKind;
        public int VendorId => lamps.HardwareVendorId;
        public int ProductId => lamps.HardwareProductId;
        public bool IsConnected => lamps.IsConnected;
        public bool IsEnabled => lamps.IsEnabled;

        public int[] FindKey(VirtualKey key)
        {
            try { return lamps.GetIndicesForKey(key) ?? []; }
            catch { return []; }
        }

        public (float X, float Y)? PositionOf(int lamp)
        {
            try { return lamps.GetLampInfo(lamp) is { } info ? (info.Position.X, info.Position.Y) : null; }
            catch { return null; }
        }

        public void Show(WinColor[] colors, int[] indices) => lamps.SetColorsForIndices(colors, indices);
    }
}

/// <summary>The lamps of one device.</summary>
public interface ILamps
{
    int Count { get; }
    LampArrayKind Kind { get; }
    int VendorId { get; }
    int ProductId { get; }

    /// <summary>Whether it is plugged in.</summary>
    bool IsConnected { get; }

    /// <summary>Whether Windows lets this app paint it. An app in front or higher in the list goes first.</summary>
    bool IsEnabled { get; }

    /// <summary>The lamps of a key. Empty if it has none.</summary>
    int[] FindKey(VirtualKey key);

    /// <summary>Millimetres from the top left. Null if the device does not say.</summary>
    (float X, float Y)? PositionOf(int lamp);

    /// <summary>Throws a <see cref="System.Runtime.InteropServices.COMException"/> if another app just got the device.</summary>
    void Show(WinColor[] colors, int[] indices);
}
