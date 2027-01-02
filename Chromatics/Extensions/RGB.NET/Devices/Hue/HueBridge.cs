using HueApi;
using System;
using System.Threading;

namespace Chromatics.Extensions.RGB.NET.Devices.Hue;

/// <summary>A bridge we are connected to. All of its bulbs share it.</summary>
public sealed class HueBridge(LocalHueApi api)
{
    // Above about 10 requests a second it answers with error pages.
    private static readonly long _interval = TimeSpan.FromMilliseconds(100).Ticks;

    private readonly Lock _lock = new();
    private long _nextTurn;
    private volatile bool _isSilent;
    private volatile LocalHueApi _api = api;

    /// <summary>Changes when the bridge moved to another address.</summary>
    public LocalHueApi Api
    {
        get => _api;
        set => _api = value;
    }

    /// <summary>
    /// It did not answer in time. Until the next check its bulbs send nothing,
    /// because each request would hold up the other lights for seconds.
    /// </summary>
    public bool IsSilent
    {
        get => _isSilent;
        set => _isSilent = value;
    }

    /// <summary>Reserves the next request and returns how long to wait before it.</summary>
    public TimeSpan TakeTurn()
    {
        lock (_lock)
        {
            var now = TimeProvider.System.GetUtcNow().UtcTicks;
            var turn = Math.Clamp(_nextTurn, now, now + 10 * _interval);
            _nextTurn = turn + _interval;
            return TimeSpan.FromTicks(turn - now);
        }
    }

    /// <summary>How long a bulb takes to change colour, from the time since its last change.</summary>
    /// <remarks>
    /// A fade has to last until the next colour, or an animation moves in steps.
    /// Bulbs share the requests of the bridge, so with more of them each one
    /// waits longer. A single change stays quick.
    /// </remarks>
    internal static TimeSpan FadeFor(TimeSpan sinceLastChange) => TimeSpan.FromMilliseconds(
        sinceLastChange >= TimeSpan.FromSeconds(1) ? 150 : Math.Clamp(sinceLastChange.TotalMilliseconds * 1.5, 150, 600));
}
