using System.IO;
using System.Text.Json;
using RGB.NET.Core;
using RGB.NET.Devices.Debug;
using RGB.NET.Layout;

namespace Chromatics.DecoratorHarnessUI;

/// <summary>A keyboard that only exists in the harness. It can be unplugged like a real one.</summary>
public sealed class VirtualKeyboard
{
    private const double KeySize = 19;

    private readonly record struct Key(LedId Id, double Width = 1, double Gap = 0, double Height = 1);

    // A full-size keyboard, measured in letter keys. Gap is the space to the left.
    private static readonly (double Top, Key[] Keys)[] _rows =
    [
        (0, [new(LedId.Keyboard_Escape),
            new(LedId.Keyboard_F1, Gap: 1), new(LedId.Keyboard_F2), new(LedId.Keyboard_F3), new(LedId.Keyboard_F4),
            new(LedId.Keyboard_F5, Gap: 0.5), new(LedId.Keyboard_F6), new(LedId.Keyboard_F7), new(LedId.Keyboard_F8),
            new(LedId.Keyboard_F9, Gap: 0.5), new(LedId.Keyboard_F10), new(LedId.Keyboard_F11), new(LedId.Keyboard_F12),
            new(LedId.Keyboard_PrintScreen, Gap: 0.25), new(LedId.Keyboard_ScrollLock), new(LedId.Keyboard_PauseBreak)]),
        (1.25, [new(LedId.Keyboard_GraveAccentAndTilde), new(LedId.Keyboard_1), new(LedId.Keyboard_2), new(LedId.Keyboard_3),
            new(LedId.Keyboard_4), new(LedId.Keyboard_5), new(LedId.Keyboard_6), new(LedId.Keyboard_7), new(LedId.Keyboard_8),
            new(LedId.Keyboard_9), new(LedId.Keyboard_0), new(LedId.Keyboard_MinusAndUnderscore), new(LedId.Keyboard_EqualsAndPlus),
            new(LedId.Keyboard_Backspace, 2),
            new(LedId.Keyboard_Insert, Gap: 0.25), new(LedId.Keyboard_Home), new(LedId.Keyboard_PageUp),
            new(LedId.Keyboard_NumLock, Gap: 0.25), new(LedId.Keyboard_NumSlash), new(LedId.Keyboard_NumAsterisk), new(LedId.Keyboard_NumMinus)]),
        (2.25, [new(LedId.Keyboard_Tab, 1.5), new(LedId.Keyboard_Q), new(LedId.Keyboard_W), new(LedId.Keyboard_E), new(LedId.Keyboard_R),
            new(LedId.Keyboard_T), new(LedId.Keyboard_Y), new(LedId.Keyboard_U), new(LedId.Keyboard_I), new(LedId.Keyboard_O),
            new(LedId.Keyboard_P), new(LedId.Keyboard_BracketLeft), new(LedId.Keyboard_BracketRight), new(LedId.Keyboard_Backslash, 1.5),
            new(LedId.Keyboard_Delete, Gap: 0.25), new(LedId.Keyboard_End), new(LedId.Keyboard_PageDown),
            new(LedId.Keyboard_Num7, Gap: 0.25), new(LedId.Keyboard_Num8), new(LedId.Keyboard_Num9), new(LedId.Keyboard_NumPlus, Height: 2)]),
        (3.25, [new(LedId.Keyboard_CapsLock, 1.75), new(LedId.Keyboard_A), new(LedId.Keyboard_S), new(LedId.Keyboard_D), new(LedId.Keyboard_F),
            new(LedId.Keyboard_G), new(LedId.Keyboard_H), new(LedId.Keyboard_J), new(LedId.Keyboard_K), new(LedId.Keyboard_L),
            new(LedId.Keyboard_SemicolonAndColon), new(LedId.Keyboard_ApostropheAndDoubleQuote), new(LedId.Keyboard_Enter, 2.25),
            new(LedId.Keyboard_Num4, Gap: 3.5), new(LedId.Keyboard_Num5), new(LedId.Keyboard_Num6)]),
        (4.25, [new(LedId.Keyboard_LeftShift, 2.25), new(LedId.Keyboard_Z), new(LedId.Keyboard_X), new(LedId.Keyboard_C), new(LedId.Keyboard_V),
            new(LedId.Keyboard_B), new(LedId.Keyboard_N), new(LedId.Keyboard_M), new(LedId.Keyboard_CommaAndLessThan),
            new(LedId.Keyboard_PeriodAndBiggerThan), new(LedId.Keyboard_SlashAndQuestionMark), new(LedId.Keyboard_RightShift, 2.75),
            new(LedId.Keyboard_ArrowUp, Gap: 1.25),
            new(LedId.Keyboard_Num1, Gap: 1.25), new(LedId.Keyboard_Num2), new(LedId.Keyboard_Num3), new(LedId.Keyboard_NumEnter, Height: 2)]),
        (5.25, [new(LedId.Keyboard_LeftCtrl, 1.25), new(LedId.Keyboard_LeftGui, 1.25), new(LedId.Keyboard_LeftAlt, 1.25),
            new(LedId.Keyboard_Space, 6.25),
            new(LedId.Keyboard_RightAlt, 1.25), new(LedId.Keyboard_RightGui, 1.25), new(LedId.Keyboard_Application, 1.25), new(LedId.Keyboard_RightCtrl, 1.25),
            new(LedId.Keyboard_ArrowLeft, Gap: 0.25), new(LedId.Keyboard_ArrowDown), new(LedId.Keyboard_ArrowRight),
            new(LedId.Keyboard_Num0, 2, 0.25), new(LedId.Keyboard_NumPeriodAndDelete)]),
    ];

    private readonly DeviceLayout _layout = CreateLayout();
    private DeviceId? _pluggedIn;

    public DebugDeviceProvider Provider { get; } = new();

    public bool IsPluggedIn => _pluggedIn is not null;

    public void Plug() => _pluggedIn ??= Provider.SimulateArrive(_layout, "virtual keyboard");

    public void Unplug()
    {
        if (_pluggedIn is not { } id) return;
        Provider.SimulateDepart(id);
        _pluggedIn = null;
    }

    private static IEnumerable<(Key Key, double Left, double Top)> PlacedKeys()
    {
        foreach (var (top, keys) in _rows)
        {
            double left = 0;
            foreach (var key in keys)
            {
                left += key.Gap;
                yield return (key, left, top);
                left += key.Width;
            }
        }
    }

    private static DeviceLayout CreateLayout()
    {
        var keys = PlacedKeys().ToList();

        // RGB.NET only reads layouts from a file.
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, JsonSerializer.Serialize(new
            {
                format = 2, name = "Virtual keyboard", type = nameof(RGBDeviceType.Keyboard), vendor = "Chromatics", model = "Virtual keyboard",
                w = keys.Max(k => k.Left + k.Key.Width) * KeySize, h = keys.Max(k => k.Top + k.Key.Height) * KeySize,
                leds = keys.Select(k => new
                {
                    id = k.Key.Id.ToString(), x = k.Left * KeySize, y = k.Top * KeySize, w = k.Key.Width * KeySize, h = k.Key.Height * KeySize,
                }),
            }));
            return DeviceLayoutSerializer.Load(file);
        }
        finally { File.Delete(file); }
    }
}
