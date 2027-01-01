using Chromatics.Core;
using Chromatics.Models;

namespace Chromatics.Tests.Core;

[Collection("Console")]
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

    // The loop that looks for the game calls this, so an error must not end it.
    [Fact]
    public void CheckThatFails_ChangesNothingAndIsReportedOnce()
    {
        using var log = new ConsoleLog();
        var fails = false;
        var released = new List<bool>();
        var control = new DeviceControl(() => fails ? throw new InvalidOperationException("access denied") : true, value =>
        {
            released.Add(value);
            return Task.CompletedTask;
        });
        control.Update();
        var hold = control.Hold();
        Assert.Equal([true, false], released);

        fails = true;
        hold.Dispose();
        control.Update();
        Assert.Equal([true, false], released);
        Assert.Single(log.Lines, line => line.Contains("access denied"));

        fails = false;
        control.Update();
        Assert.Equal([true, false, true], released);
    }

    [Theory]
    [InlineData(true, true, false, false, true)]
    [InlineData(false, true, false, false, false)]
    [InlineData(true, false, false, false, false)]
    [InlineData(true, true, true, false, false)]
    // The game runs, but Chromatics has not attached to it yet or cannot.
    [InlineData(true, true, false, true, false)]
    public void Devices_AreOnlyFreeWithoutTheGame(bool isLoaded, bool isWanted, bool isAttached, bool isGameRunning, bool isIdle) =>
        Assert.Equal(isIdle, DeviceControl.IsIdle(isLoaded, isWanted, isAttached, () => isGameRunning));

    [Fact]
    public void EndOfAHold_KeepsTheDevicesWhileTheGameRuns()
    {
        _control.Hold().Dispose();

        Assert.False(_released);
    }
}
