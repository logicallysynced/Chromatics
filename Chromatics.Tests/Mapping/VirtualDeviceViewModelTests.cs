using Chromatics.Enums;
using Chromatics.Models;
using Chromatics.ViewModels.Mapping;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Tests.Mapping;

public class VirtualDeviceViewModelTests
{
    [Fact]
    public void BuildForKeyboard_Qwerty_HasAtLeastFiveRows()
    {
        var vm = VirtualDeviceViewModel.BuildForKeyboard(Guid.NewGuid(), "Kb", KeyboardLocalization.qwerty);

        var distinctY = vm.Keycaps.Select(k => k.Y).Distinct().ToList();

        // Full keyboard has Fn row + digits + 3 letter rows + spacebar row + macro/nav blocks.
        Assert.True(distinctY.Count >= 5,
            $"Expected at least 5 rows, got {distinctY.Count}");
    }

    [Fact]
    public void BuildFromKeys_LineBreak_StartsNewRowAtZeroX()
    {
        var keys = new List<KeyboardKey>
        {
            new KeyboardKey("A", LedId.Keyboard_A, linebreak: false, width: 30, height: 30),
            new KeyboardKey("B", LedId.Keyboard_B, linebreak: true,  width: 30, height: 30),
            new KeyboardKey("C", LedId.Keyboard_C, linebreak: false, width: 30, height: 30),
        };

        var vm = VirtualDeviceViewModel.BuildFromKeys(Guid.NewGuid(), "Kb", RGBDeviceType.Keyboard, keys);

        var a = vm.Keycaps.First(k => k.LedType == LedId.Keyboard_A);
        var b = vm.Keycaps.First(k => k.LedType == LedId.Keyboard_B);
        var c = vm.Keycaps.First(k => k.LedType == LedId.Keyboard_C);

        Assert.Equal(a.Y, b.Y);
        Assert.True(c.Y > a.Y, "C should be on a new row below A/B");
        Assert.Equal(0, c.X);
    }

    [Fact]
    public void BuildFromKeys_LargeMarginLeft_InsertsHorizontalGap()
    {
        // Default margin_left is 7 (the implicit gutter). A value > 7 should
        // introduce extra horizontal offset before the key.
        var keys = new List<KeyboardKey>
        {
            new KeyboardKey("A", LedId.Keyboard_A, margin_left: 7,  width: 30, height: 30),
            new KeyboardKey("B", LedId.Keyboard_B, margin_left: 50, width: 30, height: 30),
        };

        var vm = VirtualDeviceViewModel.BuildFromKeys(Guid.NewGuid(), "Kb", RGBDeviceType.Keyboard, keys);

        var a = vm.Keycaps.First(k => k.LedType == LedId.Keyboard_A);
        var b = vm.Keycaps.First(k => k.LedType == LedId.Keyboard_B);

        // Expected X for B = A.X + A.Width + 50
        double expected = a.X + a.Width + 50;
        Assert.Equal(expected, b.X);
    }

    [Fact]
    public void BuildFromKeys_AvailableLedsFilter_SkipsMissingButPreservesRowBreaks()
    {
        var keys = new List<KeyboardKey>
        {
            new KeyboardKey("A", LedId.Keyboard_A, linebreak: false, width: 30, height: 30),
            new KeyboardKey("B", LedId.Keyboard_B, linebreak: true,  width: 30, height: 30),
            new KeyboardKey("C", LedId.Keyboard_C, linebreak: false, width: 30, height: 30),
        };

        var filter = new HashSet<LedId> { LedId.Keyboard_A, LedId.Keyboard_C };
        var vm = VirtualDeviceViewModel.BuildFromKeys(Guid.NewGuid(), "Kb", RGBDeviceType.Keyboard, keys, filter);

        Assert.Equal(2, vm.Keycaps.Count);

        var a = vm.Keycaps.First(k => k.LedType == LedId.Keyboard_A);
        var c = vm.Keycaps.First(k => k.LedType == LedId.Keyboard_C);

        // Even though B was filtered, its line_break still moved C to a new row.
        Assert.True(c.Y > a.Y);
        Assert.Equal(0, c.X);
    }

    [Theory]
    [InlineData(KeyboardLocalization.qwerty)]
    [InlineData(KeyboardLocalization.qwertz)]
    [InlineData(KeyboardLocalization.azerty)]
    public void BuildForKeyboard_HasTheShapeOfARealKeyboard(KeyboardLocalization layout)
    {
        var vm = VirtualDeviceViewModel.BuildForKeyboard(Guid.NewGuid(), "Kb", layout);
        KeycapViewModel Key(LedId id) => vm.Keycaps.Single(k => k.LedType == id);
        double Right(LedId id) => Key(id).X + Key(id).Width;

        // Every row of the letter block, the arrows and the number pad ends at the same place.
        Assert.All([LedId.Keyboard_F12, LedId.Keyboard_Backspace, LedId.Keyboard_Backslash, LedId.Keyboard_Enter, LedId.Keyboard_RightShift, LedId.Keyboard_RightCtrl],
            id => Assert.Equal(15 * 35, Right(id), 3));
        Assert.All([LedId.Keyboard_PauseBreak, LedId.Keyboard_PageUp, LedId.Keyboard_PageDown, LedId.Keyboard_ArrowRight],
            id => Assert.Equal(18.25 * 35, Right(id), 3));
        Assert.All([LedId.Keyboard_NumMinus, LedId.Keyboard_NumPlus, LedId.Keyboard_NumEnter, LedId.Logo],
            id => Assert.Equal(22.5 * 35, Right(id), 0));
        Assert.All([LedId.Keyboard_Num8, LedId.Keyboard_Num5, LedId.Keyboard_Num2], id => Assert.Equal(Key(LedId.Keyboard_NumSlash).X, Key(id).X, 3));
        Assert.Equal(Key(LedId.Keyboard_ArrowDown).X, Key(LedId.Keyboard_ArrowUp).X, 3);
        Assert.Equal(70, Key(LedId.Keyboard_NumPlus).Height);
        Assert.Equal(70, Key(LedId.Keyboard_NumEnter).Height);

        foreach (var a in vm.Keycaps)
            foreach (var b in vm.Keycaps.Where(k => k != a))
                Assert.False(a.X + a.Width > b.X + 0.01 && b.X + b.Width > a.X + 0.01 && a.Y + a.Height > b.Y + 0.01 && b.Y + b.Height > a.Y + 0.01,
                    $"{a.LedType} overlaps {b.LedType}");
    }

    [Theory]
    [InlineData(KeyboardLocalization.qwerty, LedId.Keyboard_Q, LedId.Keyboard_A, LedId.Keyboard_Z)]
    [InlineData(KeyboardLocalization.qwertz, LedId.Keyboard_Q, LedId.Keyboard_A, LedId.Keyboard_Y)]
    [InlineData(KeyboardLocalization.azerty, LedId.Keyboard_A, LedId.Keyboard_Q, LedId.Keyboard_W)]
    public void BuildForKeyboard_PutsLettersWhereTheRegionHasThem(KeyboardLocalization layout, params LedId[] firstOfEachRow)
    {
        var keys = VirtualDeviceViewModel.BuildForKeyboard(Guid.NewGuid(), "Kb", layout).Keycaps;
        var before = new[] { LedId.Keyboard_Tab, LedId.Keyboard_CapsLock, LedId.Keyboard_LeftShift }
            .Select(id => keys.Single(k => k.LedType == id));

        Assert.Equal(firstOfEachRow, before.Select(k => keys.Single(n => n.Y == k.Y && Math.Abs(n.X - k.X - k.Width) < 0.01).LedType));
    }

    [Fact]
    public void BuildForKeyboard_ReportsWidthAndHeightCoveringAllKeys()
    {
        var vm = VirtualDeviceViewModel.BuildForKeyboard(Guid.NewGuid(), "Kb", KeyboardLocalization.qwerty);

        double maxRight = vm.Keycaps.Max(k => k.X + k.Width);
        double maxBottom = vm.Keycaps.Max(k => k.Y + k.Height);

        Assert.Equal(maxRight, vm.Width);
        Assert.True(vm.Height >= maxBottom - 0.001);
    }
}
