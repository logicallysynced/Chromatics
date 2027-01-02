using Chromatics.Layers;
using Chromatics.Models;
using Chromatics.ViewModels.Mapping;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Tests.Mapping;

// Device-layout override tests for VirtualDeviceViewModel. Separated from the
// main VirtualDeviceViewModelTests class because these tests read and write
// MappingLayers._deviceLayouts and therefore need the shared [Collection]
// serialisation guard to avoid races with other MappingLayers tests.
[Collection("MappingLayers")]
public class VirtualDeviceViewModelLayoutTests : IDisposable
{
    private readonly List<Guid> _devicesToClean = new();

    public VirtualDeviceViewModelLayoutTests() { }

    public void Dispose()
    {
        foreach (var id in _devicesToClean)
            MappingLayers.ClearDeviceLayoutOverrides(id);
    }

    private Guid NewDevice()
    {
        var id = Guid.NewGuid();
        _devicesToClean.Add(id);
        return id;
    }

    [Fact]
    public void BuildFromKeys_NonKeyboard_AppliesDeviceLayoutOverride()
    {
        var deviceId = NewDevice();
        MappingLayers.SetDeviceKeyPosition(deviceId, LedId.Custom1, 200.0, 300.0);

        var keys = new[] { new KeyboardKey("Custom1", LedId.Custom1) };
        var vm = VirtualDeviceViewModel.BuildFromKeys(deviceId, "Mouse", RGBDeviceType.Mouse, keys);

        var keycap = vm.Keycaps.Single(k => k.LedType == LedId.Custom1);
        Assert.Equal(200.0, keycap.X);
        Assert.Equal(300.0, keycap.Y);
    }

    [Fact]
    public void BuildFromKeys_NonKeyboard_DefaultPositionPreservedWhenOverrideApplied()
    {
        var deviceId = NewDevice();
        MappingLayers.SetDeviceKeyPosition(deviceId, LedId.Custom1, 200.0, 300.0);

        var keys = new[] { new KeyboardKey("Custom1", LedId.Custom1) };
        var vm = VirtualDeviceViewModel.BuildFromKeys(deviceId, "Mouse", RGBDeviceType.Mouse, keys);

        var keycap = vm.Keycaps.Single(k => k.LedType == LedId.Custom1);
        // Override moved the key visually, but DefaultX/Y must stay at the grid position
        // so Reset can restore it without rebuilding the whole VM.
        Assert.Equal(0.0, keycap.DefaultX);
        Assert.Equal(0.0, keycap.DefaultY);
    }

    [Fact]
    public void BuildFromKeys_NonKeyboard_NoOverride_PositionEqualsDefault()
    {
        var deviceId = NewDevice(); // no overrides set

        var keys = new[] { new KeyboardKey("Custom1", LedId.Custom1) };
        var vm = VirtualDeviceViewModel.BuildFromKeys(deviceId, "Mouse", RGBDeviceType.Mouse, keys);

        var keycap = vm.Keycaps.Single(k => k.LedType == LedId.Custom1);
        Assert.Equal(keycap.DefaultX, keycap.X);
        Assert.Equal(keycap.DefaultY, keycap.Y);
    }

    private static VirtualDeviceViewModel Draw(Guid id, params (float X, float Y)[] lights)
    {
        var centres = lights.Select((l, i) => (Led: LedId.Mouse1 + i, l)).ToDictionary(l => l.Led, l => new Point(l.l.X, l.l.Y));
        return VirtualDeviceViewModel.BuildFromKeys(id, "Mouse", RGBDeviceType.Mouse,
            centres.Keys.Select(led => new KeyboardKey(led.ToString(), led)), lightCentres: centres);
    }

    private static bool IsGrid(VirtualDeviceViewModel vm)
        => vm.Keycaps.Select((k, i) => k.DefaultX == i % 10 * 72 && k.DefaultY == i / 10 * 46).All(same => same);

    private static void AssertNoOverlap(VirtualDeviceViewModel vm)
    {
        foreach (var a in vm.Keycaps)
            foreach (var b in vm.Keycaps.Where(k => k != a))
                Assert.True(Math.Abs(a.X - b.X) >= 63.9 || Math.Abs(a.Y - b.Y) >= 37.9, $"{a.LedType} overlaps {b.LedType}");
    }

    [Fact]
    public void LightsStartWhereTheDeviceSaysTheyAre()
    {
        var keys = Draw(NewDevice(), (10, 0), (0, 10), (20, 10), (10, 30)).Keycaps;

        Assert.Equal(keys[0].X, keys[3].X, 3);
        Assert.Equal(keys[1].Y, keys[2].Y, 3);
        Assert.True(keys[1].X < keys[0].X && keys[0].X < keys[2].X);
        Assert.Equal(3, (keys[3].Y - keys[0].Y) / (keys[1].Y - keys[0].Y), 3);
        Assert.Equal((0.0, 0.0), (keys[1].X, keys[0].Y));
    }

    [Fact]
    public void AMatrixFitsTheHeightWithoutOverlap()
    {
        var lights = Enumerable.Range(0, 63).Select(i => (i % 7 * 10f, i / 7 * 10f)).ToArray();
        var vm = Draw(NewDevice(), lights);

        Assert.False(IsGrid(vm));
        Assert.Equal(520, vm.Height);
        Assert.All(vm.Keycaps, k => Assert.InRange(k.Y + k.Height, 0, 520));
        AssertNoOverlap(vm);
    }

    [Fact]
    public void UselessPositionsKeepTheGrid()
    {
        Assert.True(IsGrid(Draw(NewDevice(), Enumerable.Range(0, 25).Select(i => (i * 10f, 0f)).ToArray())), "one row");
        Assert.True(IsGrid(Draw(NewDevice(), Enumerable.Repeat((0f, 0f), 12).ToArray())), "one spot");
        Assert.True(IsGrid(Draw(NewDevice(), (0, 0), (0, 0), (10, 10))), "two lights in one spot");
        Assert.True(IsGrid(Draw(NewDevice(), (0, 0), (float.NaN, 5), (10, 10))), "not a number");
        Assert.True(IsGrid(Draw(NewDevice(), Enumerable.Range(0, 120).Select(i => (i % 60 * 10f, i / 60 * 10f)).ToArray())), "too wide");
    }

    [Fact]
    public void AMovedKeyStaysAndResetGoesToTheDevicesPositions()
    {
        var id = NewDevice();
        var plain = Draw(id, (0, 0), (10, 10), (20, 0)).Keycaps.Select(k => (k.X, k.Y)).ToList();
        MappingLayers.SetDeviceKeyPosition(id, LedId.Mouse1, 700, 400);

        var keys = Draw(id, (0, 0), (10, 10), (20, 0)).Keycaps;

        Assert.Equal((700.0, 400.0), (keys[0].X, keys[0].Y));
        Assert.Equal(plain, keys.Select(k => (k.DefaultX, k.DefaultY)));
        Assert.Equal(plain.Skip(1), keys.Skip(1).Select(k => (k.X, k.Y)));
    }

    [Fact]
    public void AKeyMovedInAnOlderVersionIsNotCovered()
    {
        // The second light's own place is (0, 92). The user had put the first key there.
        var id = NewDevice();
        MappingLayers.SetDeviceKeyPosition(id, LedId.Mouse1, 0, 92);

        var vm = Draw(id, (10, 0), (0, 20), (10, 10));

        AssertNoOverlap(vm);
        Assert.Equal((72.0, 0.0), (vm.Keycaps[1].X, vm.Keycaps[1].Y));
        Assert.NotEqual(vm.Keycaps[1].X, vm.Keycaps[1].DefaultX);
    }

    // An import changes the positions of a device that is already drawn.
    [Fact]
    public void PositionsAreAppliedTheSameWayLater()
    {
        var id = NewDevice();
        var vm = Draw(id, (10, 0), (0, 20), (10, 10));
        var start = Places(vm);

        MappingLayers.SetDeviceKeyPosition(id, LedId.Mouse1, 0, 92);
        vm.ApplySavedPositions();
        Assert.Equal(Places(Draw(id, (10, 0), (0, 20), (10, 10))), Places(vm));
        AssertNoOverlap(vm);

        MappingLayers.SetDeviceKeyPosition(id, LedId.Mouse1, 1200, 700);
        vm.ApplySavedPositions();
        Assert.Equal((1264.0, 738.0), (vm.Width, vm.Height));

        MappingLayers.ClearDeviceLayoutOverrides(id);
        vm.ApplySavedPositions();
        Assert.Equal(start, Places(vm));
        Assert.Equal((960.0, 520.0), (vm.Width, vm.Height));

        static List<(double, double)> Places(VirtualDeviceViewModel vm) => [.. vm.Keycaps.Select(k => (k.X, k.Y))];
    }
}
