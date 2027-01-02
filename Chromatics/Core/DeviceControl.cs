#nullable enable annotations

using Chromatics.Enums;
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
    public sealed class DeviceControl(Func<bool> isIdle, Func<bool, Task> setReleased)
    {
        private readonly Lock _lock = new();
        private int _holds;
        private bool _reported;

        /// <summary>Call after anything that changes the answer. Calls that change nothing are fine.</summary>
        public void Update()
        {
            lock (_lock)
            {
                try
                {
                    _ = setReleased(_holds == 0 && isIdle());
                    _reported = false;
                }
                catch (Exception ex)
                {
                    // Windows can refuse to list processes. The loop that looks for
                    // the game calls this and must go on, so the devices stay as they are.
                    if (!_reported) Logger.WriteConsole(LoggerTypes.Error, $"Could not check whether FFXIV is running: {ex.Message}", forwardToSentry: false);
                    _reported = true;
                }
            }
        }

        /// <summary>Whether Chromatics has no use for the devices.</summary>
        /// <param name="isGameRunning">Only asked when the rest allows a release, because it is slow.</param>
        public static bool IsIdle(bool isLoaded, bool isWanted, bool isAttached, Func<bool> isGameRunning) =>
            isLoaded && isWanted && !isAttached && !isGameRunning();

        /// <summary>Keeps the devices with Chromatics until the result is disposed.</summary>
        public IDisposable Hold()
        {
            lock (_lock) _holds++;
            Update();
            return new HoldToken(this);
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
