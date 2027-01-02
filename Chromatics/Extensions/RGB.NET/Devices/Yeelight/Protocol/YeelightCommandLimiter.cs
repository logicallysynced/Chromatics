using System;
using System.Threading;

namespace Chromatics.Extensions.RGB.NET.Devices.Yeelight.Protocol
{
    /// <summary>
    /// Counts the commands sent outside of Music Mode. A light ignores everything
    /// after 60 commands in a minute, also what should be put back at the end.
    /// Allows <see cref="Capacity"/> at once and then one every 1.4 seconds, which
    /// is at most 55 a minute.
    /// </summary>
    public sealed class YeelightCommandLimiter(TimeProvider time)
    {
        public const int Capacity = 12;

        private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(1400);

        private readonly Lock _lock = new();
        private readonly long _start = time.GetTimestamp();

        // When all commands are available again.
        private TimeSpan _full;

        private TimeSpan Now => time.GetElapsedTime(_start);

        public void Count()
        {
            lock (_lock) _full = (_full > Now ? _full : Now) + Interval;
        }

        /// <summary>How long until this many commands can be sent. Zero if they can go now.</summary>
        public TimeSpan GetDelay(int commands)
        {
            lock (_lock)
            {
                var delay = _full - Now - Interval * (Capacity - commands);
                return delay > TimeSpan.Zero ? delay : TimeSpan.Zero;
            }
        }
    }
}
