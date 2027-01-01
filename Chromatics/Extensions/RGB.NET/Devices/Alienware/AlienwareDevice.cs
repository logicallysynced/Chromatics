using Chromatics.Extensions.RGB.NET.Devices.Alienware.Protocol;
using HidSharp;
using RGB.NET.Core;

namespace Chromatics.Extensions.RGB.NET.Devices.Alienware
{
    public class AlienwareDevice(DeviceId id, AlienwareDeviceInfo info, AlienwareUpdateQueue updateQueue, AlienwareClientDefinition def, HidStream stream, string devicePath)
        : OwnDevice<AlienwareDeviceInfo>(id, info, updateQueue, stream)
    {
        // Not the saved path, because the keyboard can be in another port by now.
        public override string DevicePath => devicePath;

        // Layout decision is per dialect:
        //
        //   Per-key keyboards (V5 notebook, V8 external) — apply the
        //   default ANSI 104 QWERTY keymap so Highlight / Keybind layers
        //   light approximately the right keys out of the box. Lights
        //   past the first 104 surface as Custom* in a tail row below
        //   the keyboard. Where the firmware's enumeration order doesn't
        //   match standard matrix-scan order the user can remap via
        //   the Mapping tab. See AlienwareDefaultKeymap for the
        //   reasoning + tradeoff.
        //
        //   Zone-based chassis (V4) — each light is an opaque per-board
        //   zone (Front, Rear, Left, Right, Logo, etc.) with no
        //   universal layout. Surface as Custom1..N in a synthetic
        //   grid; user positions them in the Mapping tab.
        protected override void InitializeLeds(LedCollection.Builder leds)
        {
            int count = System.Math.Max(1, def.LightCount);

            if (def.ApiVersion == AlienwareApiVersion.PerKeyV5
                || def.ApiVersion == AlienwareApiVersion.PerKeyV8)
            {
                var keymap = AlienwareDefaultKeymap.BuildAnsi104(count);
                foreach (var entry in keymap)
                {
                    var led = leds.Add(entry.LedId, entry.Location, entry.Size);
                    led.Shape = Shape.Rectangle;
                }
                return;
            }

            // Zone-based fallback: synthetic wider-than-tall grid.
            const float cell = 30f;
            int cols = System.Math.Max(1, (int)System.Math.Ceiling(System.Math.Sqrt(count * 4.0 / 3.0)));
            for (int i = 0; i < count; i++)
            {
                int col = i % cols;
                int row = i / cols;
                var led = leds.Add(
                    (LedId)((int)LedId.Custom1 + i),
                    new Point(col * cell, row * cell),
                    new Size(cell, cell));
                led.Shape = Shape.Rectangle;
            }
        }
    }
}
