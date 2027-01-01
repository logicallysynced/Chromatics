using System;
using System.Collections.Generic;
using System.Threading;

namespace Chromatics.Extensions.RGB.NET.Devices.DynamicLighting;

/// <summary>
/// Decides when to tell the user that Windows gave their lights to another app.
/// Short losses are normal, for example while another app's window is in front.
/// </summary>
public sealed class LostControlNotice(TimeProvider clock)
{
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly Lock _lock = new();
    private readonly Dictionary<object, long> _lostAt = [];
    private bool _told;

    /// <returns>True once for all devices, after control of one was gone without a break for <see cref="Patience"/>.</returns>
    public bool Check(object device, bool hasControl)
    {
        lock (_lock)
        {
            if (hasControl) _lostAt.Remove(device);
            else _lostAt.TryAdd(device, clock.GetTimestamp());

            if (_told || !_lostAt.TryGetValue(device, out var since) || clock.GetElapsedTime(since) < Patience) return false;
            return _told = true;
        }
    }
}
