#nullable enable annotations

using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;

namespace Chromatics.Extensions.RGB.NET.Devices;

/// <summary>Sends the colours of one of our own devices. Brightness is already applied to them.</summary>
public abstract class OwnUpdateQueue(DeviceUpdateLoop loop) : UpdateQueue<LedId>(loop)
{
    private volatile bool _isShuttingDown;
    private volatile bool _isPaused;
    private volatile bool _hasFailed;
    private volatile bool _isLost;

    /// <summary>The last frame did not arrive. Cleared by one that does, and by a reconnect.</summary>
    public bool HasFailed => _hasFailed;

    public bool IsPaused => _isPaused;

    /// <summary>Whether frames are dropped. Anything that sends outside of <see cref="Paint"/> asks first.</summary>
    protected bool IsSilent => _isShuttingDown || _isPaused;

    /// <summary>The connection is dead. Every frame fails until the device is opened again.</summary>
    protected bool IsLost => _isLost;

    protected void LoseConnection() => _isLost = true;

    /// <summary>Ends all painting, so nothing lands on top of the restore.</summary>
    public virtual void BeginShutdown() => _isShuttingDown = true;

    public void Pause() => _isPaused = true;

    public void Resume()
    {
        ResetCache();
        _isPaused = false;
    }

    /// <summary>Forgets what was sent, so the next frame goes out in full.</summary>
    protected virtual void ResetCache() { }

    /// <summary>Sends the LEDs that changed. A frame that returns false or throws is sent again.</summary>
    protected abstract bool Paint(ReadOnlySpan<LedUpdate<LedId>> changed);

    /// <summary>Runs while no colour changes, if the update loop has a heartbeat.</summary>
    protected virtual void KeepAlive() { }

    protected sealed override UpdateResult Update(in UpdateBatch<LedId> batch)
    {
        if (IsSilent) return UpdateResult.Ok;

        if (batch.Changed.IsEmpty)
        {
            KeepAlive();
            return UpdateResult.Ok;
        }

        var sent = false;
        try { sent = !_isLost && Paint(batch.Changed) && !_isLost; }
        finally { _hasFailed = !sent; }
        return sent ? UpdateResult.Ok : UpdateResult.Retry;
    }

    protected override void OnRebind()
    {
        ResetCache();
        _hasFailed = false;
        _isLost = false;
    }

    protected static void ToRgb255(Color color, out byte r, out byte g, out byte b)
    {
        r = ToByte(color.R);
        g = ToByte(color.G);
        b = ToByte(color.B);
    }

    private static byte ToByte(float value) => (byte)MathF.Round(Math.Clamp(value, 0f, 1f) * 255f);
}
