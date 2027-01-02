using Chromatics.Extensions.RGB.NET.Devices.Yeelight.Protocol;
using Chromatics.Tests.Effects;

namespace Chromatics.Tests.Extensions.SmartLights;

public sealed class YeelightCommandLimiterTests
{
    private readonly ManualClock _time = new();

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void NoMinuteGetsMoreThanALampAccepts(int commandsAtOnce)
    {
        var limiter = new YeelightCommandLimiter(_time);
        var sent = new List<double>();
        for (var now = 0.0; now < 300; now += 0.02, _time.Advance(0.02))
        {
            if (limiter.GetDelay(commandsAtOnce) > TimeSpan.Zero) continue;
            for (var i = 0; i < commandsAtOnce; i++)
            {
                limiter.Count();
                sent.Add(now);
            }
        }

        Assert.InRange(sent.Max(start => sent.Count(at => at >= start && at < start + 60)), 40, 60);
    }

    [Fact]
    public void TheDelayIsExact()
    {
        var limiter = new YeelightCommandLimiter(_time);
        for (var i = 0; i < YeelightCommandLimiter.Capacity; i++) limiter.Count();

        var delay = limiter.GetDelay(2);
        Assert.Equal(TimeSpan.FromMilliseconds(2800), delay);
        _time.Advance(delay.TotalSeconds);
        Assert.Equal(TimeSpan.Zero, limiter.GetDelay(2));
        Assert.NotEqual(TimeSpan.Zero, limiter.GetDelay(3));
    }
}
