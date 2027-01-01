using Chromatics.Core;
using Chromatics.Models;

namespace Chromatics.Tests.Core;

public sealed class DeviceControlTests
{
    private static readonly TimeSpan _delay = TimeSpan.FromMilliseconds(150);

    private volatile bool _idle;
    private volatile bool _released;
    private readonly DeviceControl _control;

    public DeviceControlTests() => _control = new(() => _idle, released =>
    {
        _released = released;
        return Task.CompletedTask;
    }, _delay);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public void Setting_IsOffByDefault() => Assert.False(new SettingsModel().releaseDevicesWhenDisconnected);

    [Fact]
    public async Task Idle_ReleasesAfterTheDelay()
    {
        _idle = true;
        _control.Update();
        Assert.False(_released);

        await Wait.UntilAsync(() => _released);
    }

    [Fact]
    public async Task GameAttaching_TakesTheDevicesBackAtOnce()
    {
        _idle = true;
        _control.Update();
        await Wait.UntilAsync(() => _released);

        _idle = false;
        _control.Update();

        Assert.False(_released);
    }

    [Fact]
    public async Task GameBackWithinTheDelay_KeepsTheDevices()
    {
        _idle = true;
        _control.Update();
        _idle = false;
        _control.Update();

        await Task.Delay(_delay * 3, Cancel);
        Assert.False(_released);
    }

    [Fact]
    public async Task RepeatedUpdates_DoNotPutTheReleaseOff()
    {
        _idle = true;
        for (var i = 0; i < 30 && !_released; i++)
        {
            _control.Update();
            await Task.Delay(_delay / 5, Cancel);
        }

        Assert.True(_released);
    }

    [Fact]
    public async Task Hold_KeepsTheDevicesUntilTheLastOneEnds()
    {
        _idle = true;
        _control.Update();
        await Wait.UntilAsync(() => _released);

        var first = _control.Hold();
        var second = _control.Hold();
        Assert.False(_released);

        first.Dispose();
        first.Dispose();
        await Task.Delay(_delay * 3, Cancel);
        Assert.False(_released);

        second.Dispose();
        await Wait.UntilAsync(() => _released);
    }
}
