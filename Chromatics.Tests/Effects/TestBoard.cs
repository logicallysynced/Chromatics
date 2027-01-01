using System.Text.Json;
using RGB.NET.Core;
using RGB.NET.Devices.Debug;
using RGB.NET.Layout;

namespace Chromatics.Tests.Effects;

internal static class TestBoard
{
    /// <summary>The surface settings the app needs to keep version 3's blending.</summary>
    public static RGBSurface Surface(TimeProvider? clock = null) => new(new SurfaceOptions
    {
        ClearAfterCommit = false,
        CompositeOverBlack = false,
        TimeProvider = clock ?? TimeProvider.System,
    });

    public static DeviceLayout OneKey(RGBDeviceType type = RGBDeviceType.Keyboard) => Layout(type, [(LedId.Keyboard_A, 0, 0)]);

    public static (RGBSurface, IReadOnlyList<Led>) Create(
        RGBDeviceType type, IEnumerable<(LedId Id, int Row, int Column)> keys, TimeProvider? clock = null)
    {
        var order = keys.ToList();
        var surface = Surface(clock);
        var provider = new DebugDeviceProvider();
        provider.SimulateArrive(Layout(type, order), "board");
        surface.AddProvider(provider);

        var leds = surface.Devices[0].Leds.ToDictionary(l => l.Id);
        return (surface, [.. order.Select(k => leds[k.Id])]);
    }

    private static DeviceLayout Layout(RGBDeviceType type, IReadOnlyCollection<(LedId Id, int Row, int Column)> keys)
    {
        var file = Path.Combine(Path.GetTempPath(), $"chromatics-board-{Guid.NewGuid():N}.json");
        File.WriteAllText(file, JsonSerializer.Serialize(new
        {
            format = 2, name = "Board", type = type.ToString(), vendor = "Test", model = "Board",
            w = (keys.Max(k => k.Column) + 1) * 19, h = (keys.Max(k => k.Row) + 1) * 19,
            leds = keys.Select(k => new { id = k.Id.ToString(), x = k.Column * 19, y = k.Row * 19, w = 19, h = 19 }),
        }));
        try { return DeviceLayoutSerializer.Load(file); }
        finally { File.Delete(file); }
    }
}
