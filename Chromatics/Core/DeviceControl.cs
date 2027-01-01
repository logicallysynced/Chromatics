#nullable enable annotations

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Chromatics.Core
{
    /// <summary>
    /// Decides when Chromatics lets go of the devices so their own apps can
    /// light them, and when it takes them back.
    /// </summary>
    /// <param name="isIdle">Whether Chromatics has no use for the devices and the user wants them released.</param>
    /// <param name="setReleased">Releases the devices, or takes them back.</param>
    /// <param name="delay">The wait before a release. A game that restarts or a quick look at another tab stays within it.</param>
    public sealed class DeviceControl(Func<bool> isIdle, Func<bool, Task> setReleased, TimeSpan delay)
    {
        private readonly Lock _lock = new();
        private int _holds;
        private CancellationTokenSource? _pending;

        /// <summary>Call after anything that changes the answer. Takes the devices back at once.</summary>
        public void Update()
        {
            lock (_lock)
            {
                if (_holds == 0 && isIdle())
                {
                    if (_pending != null) return;
                    _pending = new CancellationTokenSource();
                    _ = ReleaseLaterAsync(_pending);
                    return;
                }

                _pending?.Cancel();
                _pending = null;
                _ = setReleased(false);
            }
        }

        /// <summary>Keeps the devices with Chromatics until the result is disposed.</summary>
        public IDisposable Hold()
        {
            lock (_lock) _holds++;
            Update();
            return new HoldToken(this);
        }

        private async Task ReleaseLaterAsync(CancellationTokenSource pending)
        {
            await Task.Delay(delay, pending.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            lock (_lock)
            {
                // Stays pending after the release, so the next update does not wait again.
                if (ReferenceEquals(_pending, pending)) _ = setReleased(true);
            }
        }

        private sealed class HoldToken(DeviceControl owner) : IDisposable
        {
            private bool _disposed;

            public void Dispose()
            {
                lock (owner._lock)
                {
                    if (_disposed) return;
                    _disposed = true;
                    owner._holds--;
                }
                owner.Update();
            }
        }
    }
}
