#nullable enable annotations

using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices;

/// <summary>Sends the colours of one of our own devices. Brightness is already applied to them.</summary>
public abstract class OwnUpdateQueue(DeviceUpdateLoop loop) : UpdateQueue<LedId>(loop)
{
    private volatile bool _isShuttingDown;
    private volatile bool _isPaused;
    private volatile bool _hasFailed;
    private volatile bool _isLost;

    // Switching on and putting back both take several commands. Mixed up, the
    // light would end on the wrong colour.
    private readonly SemaphoreSlim _switching = new(1, 1);
    private readonly Lock _painting = new();

    // Whether the light may show something else than the user last chose.
    private volatile bool _isTaken;

    /// <summary>The last frame did not arrive. Cleared by one that does, and by a reconnect.</summary>
    public bool HasFailed => _hasFailed;

    public bool IsPaused => _isPaused;

    /// <summary>Whether frames are dropped. Anything that sends outside of <see cref="Paint"/> asks first.</summary>
    protected bool IsSilent => _isShuttingDown || _isPaused;

    /// <summary>The connection is dead. Every frame fails until the device is opened again.</summary>
    public bool IsLost => _isLost;

    protected void LoseConnection() => _isLost = true;

    /// <summary>Ends all painting, so nothing lands on top of the restore.</summary>
    public virtual void BeginShutdown() => _isShuttingDown = true;

    public void Pause() => _isPaused = true;

    public void Resume()
    {
        ResetCache();
        _isPaused = false;
    }

    /// <summary>Gets the light ready to show our colours, after it was off or put back.</summary>
    public async Task WakeAsync()
    {
        await _switching.WaitAsync().ConfigureAwait(false);
        try
        {
            if (IsSilent) return;

            _isTaken = true;
            await SwitchOnAsync().ConfigureAwait(false);
        }
        finally { _switching.Release(); }
    }

    /// <summary>
    /// Shows what the light showed before Chromatics. Does nothing to one that
    /// was never painted or is already put back, because the user can have
    /// chosen another colour since.
    /// </summary>
    public async Task PutBackAsync()
    {
        await _switching.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!_isTaken || _isLost || !IsSilent) return;

            // A frame that is being sent would land on top.
            await Task.Run(() => { lock (_painting) { } }).ConfigureAwait(false);
            if (await ShowOriginalAsync().ConfigureAwait(false)) _isTaken = false;
        }
        finally { _switching.Release(); }
    }

    /// <summary>What a light needs before it shows our colours. Call <see cref="Repaint"/> at the end if it drops them until then.</summary>
    protected virtual Task SwitchOnAsync() => Task.CompletedTask;

    /// <summary>
    /// Puts the light back. Ask <see cref="IsSilent"/> before every command and
    /// return false once it is false, because the user then turned the light on again.
    /// </summary>
    protected virtual Task<bool> ShowOriginalAsync() => Task.FromResult(true);

    /// <summary>Sends every colour again.</summary>
    protected void Repaint()
    {
        ResetCache();
        RequestResend();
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
        try
        {
            lock (_painting)
            {
                if (IsSilent)
                {
                    sent = true;
                    return UpdateResult.Ok;
                }

                _isTaken = true;
                sent = !_isLost && Paint(batch.Changed) && !_isLost;
            }
        }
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
