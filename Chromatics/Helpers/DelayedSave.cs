using Chromatics.Core;
using Chromatics.Enums;
using System;
using System.Collections.Generic;
using System.Threading;

namespace Chromatics.Helpers
{
    /// <summary>
    /// Saves once after a burst of changes, such as a slider being dragged.
    /// </summary>
    public sealed class DelayedSave : IDisposable
    {
        private static readonly TimeSpan _defaultDelay = TimeSpan.FromMilliseconds(400);
        private static readonly Lock _allLock = new();
        private static readonly List<DelayedSave> _all = [];

        private readonly Action _save;
        private readonly TimeSpan _delay;
        private readonly Timer _timer;
        private readonly Lock _saving = new();
        private int _pending;

        public DelayedSave(Action save, TimeSpan? delay = null)
        {
            _save = save;
            _delay = delay ?? _defaultDelay;
            _timer = new Timer(_ => Flush());
            lock (_allLock) _all.Add(this);
        }

        public void Request()
        {
            Volatile.Write(ref _pending, 1);
            _timer.Change(_delay, Timeout.InfiniteTimeSpan);
        }

        /// <summary>Saves now if a save is waiting. Returns once a save that already runs is done.</summary>
        public void Flush()
        {
            lock (_saving)
            {
                if (Interlocked.Exchange(ref _pending, 0) == 0) return;
                try { _save(); }
                catch (Exception ex)
                {
                    Logger.WriteConsole(LoggerTypes.Error, $"Could not save: {ex.Message}");
                }
            }
        }

        private void Cancel()
        {
            lock (_saving) Interlocked.Exchange(ref _pending, 0);
        }

        public static void FlushAll() => ForEach(save => save.Flush());

        /// <summary>Forgets waiting saves, so that a reset does not write the old files again.</summary>
        public static void CancelAll() => ForEach(save => save.Cancel());

        private static void ForEach(Action<DelayedSave> action)
        {
            DelayedSave[] all;
            lock (_allLock) all = [.. _all];
            foreach (var save in all) action(save);
        }

        public void Dispose()
        {
            lock (_allLock) _all.Remove(this);
            _timer.Dispose();
        }
    }
}
