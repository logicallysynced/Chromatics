using System.Collections.Concurrent;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Tests.Effects;
using RGB.NET.Core;
using RGB.NET.Devices.Debug;

namespace Chromatics.Tests.Extensions;

public class DevicePresenceTests
{
    private readonly ConcurrentQueue<string> _events = new();
    private readonly DebugDeviceProvider _provider = new(new DebugDeviceProviderOptions { RecordWrites = true });
    private readonly RGBSurface _surface = TestBoard.Surface();

    private async Task ExpectAsync(params string[] expected)
    {
        for (int i = 0; i < 250 && _events.Count < expected.Length; i++)
            await Task.Delay(20, TestContext.Current.CancellationToken);
        Assert.Equal(expected, _events);
    }

    private DevicePresence Watch()
    {
        var presence = new DevicePresence(_provider);
        presence.Found += _ => _events.Enqueue("found");
        presence.Lost += _ => _events.Enqueue("lost");
        presence.Returned += _ => _events.Enqueue("returned");
        presence.Gone += _ => _events.Enqueue("gone");
        return presence;
    }

    [Fact]
    public async Task Replugging_RepaintsWithoutRebuildingTheLayer()
    {
        using var presence = Watch();
        _surface.AddProvider(_provider);
        var id = _provider.SimulateArrive(TestBoard.OneKey(), "keyboard");
        await ExpectAsync("found");

        var device = Assert.Single(_surface.Devices);
        var group = new EffectLedGroup(_surface, device.Leds) { Brush = new SolidColorBrush(Rgb.Of(200, 0, 0)) };
        _surface.Update();
        await _provider.WaitForPendingWritesAsync(TestContext.Current.CancellationToken);

        _provider.SimulateDepart(id);
        await ExpectAsync("found", "lost");
        Assert.Same(device, Assert.Single(_surface.Devices));

        _provider.ClearWrites();
        _surface.Update();
        _provider.SimulateArrive(TestBoard.OneKey(), "keyboard");
        await ExpectAsync("found", "lost", "returned");
        _surface.Update();
        await _provider.WaitForPendingWritesAsync(TestContext.Current.CancellationToken);

        Assert.Same(device, Assert.Single(_surface.Devices));
        Assert.Same(device, Assert.Single(group).Device);
        Assert.Equal(200, _provider.GetWrites(id)[^1].Color.R);
    }

    [Fact]
    public async Task DisabledDevice_StaysOffAfterReplugging()
    {
        using var presence = Watch();
        _surface.AddProvider(_provider);
        var id = _provider.SimulateArrive(TestBoard.OneKey(), "keyboard");
        await ExpectAsync("found");

        _surface.Detach(_surface.Devices[0]);
        _provider.SimulateDepart(id);
        await ExpectAsync("found", "lost");
        _provider.SimulateArrive(TestBoard.OneKey(), "keyboard");
        await ExpectAsync("found", "lost", "returned");
        _surface.Update();

        Assert.Empty(_surface.Devices);
    }
}
