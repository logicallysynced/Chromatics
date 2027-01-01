using Chromatics.Extensions.RGB.NET;
using Chromatics.Tests.Core;
using Chromatics.Tests.Effects;
using RGB.NET.Core;

namespace Chromatics.Tests.Extensions;

/// <summary>What all nine of our own providers share, tried without their hardware.</summary>
[Collection("MappingLayers")]
public sealed class OwnDeviceProviderTests : IDisposable
{
    private readonly RGBSurface _surface = TestBoard.Surface();
    private EffectLedGroup? _group;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => _surface.Dispose();

    [Fact]
    public async Task Stopping_SilencesEveryLightBeforeItPutsThemBackOneByOne()
    {
        var provider = await StartAsync(new FakeProvider("a", "b"));

        await provider.StopAsync(Cancel);

        Assert.Equal(["silence a", "silence b", "restore a", "restore b", "close a", "close b"], provider.Steps);
    }

    [Fact]
    public async Task ALightThatCannotBePutBack_DoesNotStopTheOthers()
    {
        var provider = await StartAsync(new FakeProvider("a", "b", "c")
        {
            Limit = TimeSpan.FromMilliseconds(100),
            OnOpened = device =>
            {
                if (device.DevicePath == "a") device.Restore = () => Task.Delay(Timeout.Infinite, Cancel);
                if (device.DevicePath == "b") device.Restore = () => throw new IOException("no answer");
            },
        });

        await Wait.For(provider.StopAsync(Cancel));

        Assert.Equal(["restore a", "restore b", "restore c", "close a", "close b", "close c"], provider.Steps.Skip(3));
    }

    [Fact]
    public async Task EqualKeys_AreNumberedAndEmptyOnesGetAName()
    {
        var provider = new FakeProvider();
        provider.Plug("Twin", "1");
        provider.Plug("Twin", "2");
        provider.Plug(" ", "3");
        await StartAsync(provider);

        Assert.Equal(["Fake:Twin", "Fake:Twin #2", "Fake:unknown"], provider.Open.Select(d => d.Id.ToString()));
        Assert.Equal("Fake:Twin #3", provider.IdFor("Tw\nin").ToString());
    }

    [Fact]
    public async Task APulledCable_LeavesTheDeviceUntilItComesBackAsAnother()
    {
        var provider = await StartAsync(new FakeProvider("a", "b"));
        var old = provider.Open.First();

        provider.Unplug("a");
        await Wait.UntilAsync(() => old.ConnectionState == DeviceConnectionState.Disconnected);
        Assert.Equal(["close a"], provider.Steps);
        Assert.Contains(old, provider.Devices);

        provider.Plug("a");
        await Wait.UntilAsync(() => provider.Devices.Any(d => d.Id == old.Id && d != old));
        Assert.DoesNotContain(old, provider.Devices);
        Assert.Equal(2, provider.Devices.Length);
    }

    [Fact]
    public async Task MovingToAnotherPort_KeepsTheId()
    {
        var provider = await StartAsync(new FakeProvider("a"));
        var id = provider.Open.Single().Id;

        provider.Unplug("a");
        provider.Plug("a", "another port");
        await Wait.UntilAsync(() => provider.Devices.Any(d => d is FakeDevice { DevicePath: "another port" }));

        Assert.Equal(id, Assert.Single(provider.Devices).Id);
    }

    // A replug faster than the search looks as if nothing happened, but the old handle is dead.
    [Fact]
    public async Task ABrokenConnection_IsOpenedAgainOnTheNextSearch()
    {
        var provider = await StartAsync(new FakeProvider("a"));
        var old = provider.Open.Single();
        old.Hardware.Break();
        Paint(200);
        await Wait.UntilAsync(() => old.HasFailed);

        provider.SearchAgain();

        await Wait.UntilAsync(() => provider.Devices is [FakeDevice device] && device != old);
        Assert.Contains("close a", provider.Steps);
    }

    [Fact]
    public async Task AWorkingDevice_StaysOpenWhenOthersComeAndGo()
    {
        var provider = await StartAsync(new FakeProvider("a"));
        var device = provider.Open.Single();

        provider.Plug("b");
        await Wait.UntilAsync(() => provider.Devices.Length == 2);

        Assert.Contains(device, provider.Devices);
        Assert.Empty(provider.Steps);
    }

    [Fact]
    public async Task SmartLights_AreSearchedOnce()
    {
        var provider = await StartAsync(new FakeProvider("a") { FollowsPlugs = false });
        var device = provider.Open.Single();

        provider.Unplug("a");
        await Task.Delay(200, Cancel);

        Assert.Equal(1, provider.Searches);
        Assert.Equal(DeviceConnectionState.Connected, device.ConnectionState);
    }

    [Fact]
    public async Task AFailedFrame_IsSentAgain()
    {
        var device = (await StartAsync(new FakeProvider("a"))).Open.Single();
        device.Hardware.Failures = 2;

        Paint(200);

        await Wait.UntilAsync(() => !device.Hardware.Frames.IsEmpty);
        Assert.Equal([200, 200], Assert.Single(device.Hardware.Frames));
        Assert.False(device.HasFailed);
    }

    [Fact]
    public async Task APausedDevice_IsSilentAndThenGetsTheWholeFrame()
    {
        var device = (await StartAsync(new FakeProvider("a"))).Open.Single();
        Paint(100);
        await Wait.UntilAsync(() => device.Hardware.Frames.Count == 1);

        device.Pause();
        Paint(150);
        await Task.Delay(100, Cancel);
        Assert.Single(device.Hardware.Frames);

        device.Resume();
        _surface.Update();
        await Wait.UntilAsync(() => device.Hardware.Frames.Count == 2);
        Assert.Equal([150, 150], device.Hardware.Frames.Last());
    }

    [Fact]
    public async Task ADeviceThatIsClosing_IsNotPaintedAnymore()
    {
        var device = (await StartAsync(new FakeProvider("a"))).Open.Single();

        device.BeginShutdown();
        Paint(100);
        await Task.Delay(100, Cancel);

        Assert.Empty(device.Hardware.Frames);
    }

    private async Task<FakeProvider> StartAsync(FakeProvider provider)
    {
        await _surface.AddProviderAsync(provider, cancellationToken: Cancel);
        return provider;
    }

    private void Paint(int red)
    {
        _group ??= new EffectLedGroup(_surface, _surface.Devices.SelectMany(d => d.Leds));
        _group.Brush = new SolidColorBrush(Rgb.Of(red, 0, 0));
        _surface.Update();
    }
}
