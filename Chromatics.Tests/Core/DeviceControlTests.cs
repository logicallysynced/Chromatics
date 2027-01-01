using Chromatics.Core;
using Chromatics.Models;

namespace Chromatics.Tests.Core;

public sealed class DeviceControlTests
{
    private bool _idle;
    private bool _released;
    private readonly DeviceControl _control;

    public DeviceControlTests() => _control = new(() => _idle, released =>
    {
        _released = released;
        return Task.CompletedTask;
    });

    [Fact]
    public void Setting_IsOffByDefault() => Assert.False(new SettingsModel().releaseDevicesWhenDisconnected);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Update_FollowsTheGameAtOnce(bool idle)
    {
        _released = !idle;
        _idle = idle;
        _control.Update();

        Assert.Equal(idle, _released);
    }

    [Fact]
    public void Hold_KeepsTheDevicesUntilTheLastOneEnds()
    {
        _idle = true;
        _control.Update();

        var first = _control.Hold();
        var second = _control.Hold();
        Assert.False(_released);

        first.Dispose();
        first.Dispose();
        Assert.False(_released);

        second.Dispose();
        Assert.True(_released);
    }

    [Fact]
    public void EndOfAHold_KeepsTheDevicesWhileTheGameRuns()
    {
        _control.Hold().Dispose();

        Assert.False(_released);
    }
}
