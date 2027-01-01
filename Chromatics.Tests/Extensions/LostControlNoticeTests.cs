using Chromatics.Extensions.RGB.NET.Devices.DynamicLighting;
using Chromatics.Tests.Effects;

namespace Chromatics.Tests.Extensions;

public class LostControlNoticeTests
{
    private readonly ManualClock _clock = new();
    private readonly LostControlNotice _notice;

    public LostControlNoticeTests() => _notice = new LostControlNotice(_clock);

    [Fact]
    public void ALongLoss_IsReportedOnceForAllDevices()
    {
        Assert.False(_notice.Check("a", false));
        Assert.False(_notice.Check("b", false));
        _clock.Advance(9.9);
        Assert.False(_notice.Check("a", false));
        _clock.Advance(0.1);
        Assert.True(_notice.Check("a", false));
        Assert.False(_notice.Check("b", false));

        _notice.Check("a", true);
        _notice.Check("a", false);
        _clock.Advance(60);
        Assert.False(_notice.Check("a", false));
    }

    [Fact]
    public void ShortLosses_DoNotAddUp()
    {
        for (var i = 0; i < 5; i++)
        {
            Assert.False(_notice.Check("a", false));
            _clock.Advance(6);
            Assert.False(_notice.Check("a", true));
        }
    }

    [Fact]
    public void ADeviceWithControl_DoesNotHideAnotherWithout()
    {
        _notice.Check("a", false);
        _clock.Advance(6);
        Assert.False(_notice.Check("b", true));
        _clock.Advance(6);
        Assert.True(_notice.Check("a", false));
    }
}
