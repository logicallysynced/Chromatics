using System.IO;
using System.Text.Json;
using Chromatics.Enums;
using Chromatics.ViewModels.Mapping;
using RGB.NET.Core;
using RGB.NET.Devices.Debug;
using RGB.NET.Layout;

namespace Chromatics.DecoratorHarnessUI;

/// <summary>A keyboard that only exists in the harness. It can be unplugged like a real one.</summary>
public sealed class VirtualKeyboard
{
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

    // The keyboard of the Mappings tab without its row of macro keys.
    private static DeviceLayout CreateLayout()
    {
        const double millimetres = 19 / 35.0;
        var keys = VirtualDeviceViewModel.BuildForKeyboard(Guid.Empty, "", KeyboardLocalization.qwerty).Keycaps
            .Where(k => k.LedType is not (LedId.Logo or >= LedId.Keyboard_Programmable1 and <= LedId.Keyboard_Programmable32)).ToList();

        // RGB.NET only reads layouts from a file.
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, JsonSerializer.Serialize(new
            {
                format = 2, name = "Virtual keyboard", type = nameof(RGBDeviceType.Keyboard), vendor = "Chromatics", model = "Virtual keyboard",
                w = keys.Max(k => k.X + k.Width) * millimetres, h = keys.Max(k => k.Y + k.Height) * millimetres,
                leds = keys.Select(k => new
                {
                    id = k.LedType.ToString(), x = k.X * millimetres, y = k.Y * millimetres, w = k.Width * millimetres, h = k.Height * millimetres,
                }),
            }));
            return DeviceLayoutSerializer.Load(file);
        }
        finally { File.Delete(file); }
    }
}
