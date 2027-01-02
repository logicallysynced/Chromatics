using System.Runtime.InteropServices;
using Chromatics.Extensions.RGB.NET.Devices.DynamicLighting;
using Windows.Devices.Lights;
using Windows.System;
using WinColor = Windows.UI.Color;

namespace Chromatics.Tests.Extensions.DynamicLighting;

/// <summary>Windows with simulated Dynamic Lighting devices.</summary>
internal sealed class FakeWindowsLamps : WindowsLamps
{
    private readonly List<FakeLamps> _devices = [];

    public bool IsWatching { get; private set; }

    public override TimeSpan SettleTime => TimeSpan.FromMilliseconds(20);

    public override TimeSpan RetryInterval => TimeSpan.FromMilliseconds(300);

    /// <summary>Windows lists the devices but does not open them.</summary>
    public volatile bool IsRefusing;

    public override void StartWatching() => IsWatching = true;

    public override void StopWatching() => IsWatching = false;

    public override Task<IReadOnlyList<(string Id, string Name)>> ListAsync(CancellationToken cancellationToken)
    {
        lock (_devices) return Task.FromResult<IReadOnlyList<(string, string)>>([.. _devices.Select(d => (d.Path, d.Name))]);
    }

    public override Task<ILamps?> OpenAsync(string id)
    {
        if (IsRefusing) return Task.FromResult<ILamps?>(null);

        lock (_devices)
        {
            var device = _devices.Single(d => d.Path == id);
            device.Opens++;
            return Task.FromResult<ILamps?>(device);
        }
    }

    public void Plug(params FakeLamps[] devices)
    {
        lock (_devices) _devices.AddRange(devices);
        RaiseChanged();
    }

    public void Unplug(FakeLamps device)
    {
        device.IsConnected = false;
        lock (_devices) _devices.Remove(device);
        RaiseChanged();
    }
}

/// <summary>Follows the documentation of LampArray: colours for a device that is not enabled are lost.</summary>
internal sealed class FakeLamps(string path, string name, int vendorId, int count, LampArrayKind kind = LampArrayKind.Mouse) : ILamps
{
    private static readonly WinColor _windowsEffect = WinColor.FromArgb(255, 9, 9, 9);

    public string Path => path;
    public string Name => name;
    public int Opens { get; set; }

    public int Count => count;
    public LampArrayKind Kind => kind;
    public int VendorId => vendorId;
    public int ProductId => 1;
    public bool IsConnected { get; set; } = true;
    public bool IsEnabled { get; set; } = true;

    /// <summary>The lamps of each key.</summary>
    public Dictionary<VirtualKey, int[]> Keys { get; init; } = [];

    /// <summary>Thrown by the next frames, one each.</summary>
    public Queue<Exception> Errors { get; } = new();

    public WinColor[] Shown { get; } = [.. Enumerable.Repeat(_windowsEffect, count)];

    /// <summary>The lamps that the last frame changed.</summary>
    public int[] LastFrame { get; private set; } = [];

    public int Frames { get; private set; }

    public bool Shows(byte r, byte g, byte b) => Shown.All(lamp => lamp == WinColor.FromArgb(255, r, g, b));

    public void ShowWindowsEffect() => Array.Fill(Shown, _windowsEffect);

    public int[] FindKey(VirtualKey key) => Keys.GetValueOrDefault(key, []);

    public Func<int, (float X, float Y)?> Place { get; init; } = lamp => lamp == 0 ? null : (lamp, 2 * lamp);

    public (float X, float Y)? PositionOf(int lamp) => Place(lamp);

    public void Show(WinColor[] colors, int[] indices)
    {
        Assert.Equal(colors.Length, indices.Length);
        lock (Errors)
            if (Errors.TryDequeue(out var error)) throw error;
        if (!IsConnected) throw new COMException("The device is gone.");
        if (!IsEnabled) return;

        LastFrame = [.. indices.Distinct()];
        for (var i = 0; i < indices.Length; i++) Shown[indices[i]] = colors[i];
        Frames++;
    }
}
