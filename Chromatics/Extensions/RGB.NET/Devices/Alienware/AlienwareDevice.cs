using Chromatics.Extensions.RGB.NET.Devices.Alienware.Protocol;
using Chromatics.Helpers;
using HidSharp;
using RGB.NET.Core;
using System.Collections.Generic;

namespace Chromatics.Extensions.RGB.NET.Devices.Alienware
{
    public class AlienwareDevice(DeviceId id, AlienwareDeviceInfo info, AlienwareUpdateQueue updateQueue, AlienwareClientDefinition def, HidStream stream, IHidControl control, string devicePath)
        : OwnDevice<AlienwareDeviceInfo>(id, info, updateQueue, stream)
    {
        // Not the saved path, because the keyboard can be in another port by now.
        public override string DevicePath => devicePath;

        /// <summary>The LEDs it had in 4.4, if they were others.</summary>
        public IReadOnlyList<LedId> EarlierLeds => AlienwareDefaultKeymap.EarlierLeds(def);

        public override void Close()
        {
            control?.Dispose();
            base.Close();
        }

        // Zones have no known places. The user puts them where they belong in the
        // Mappings tab.
        protected override void InitializeLeds(LedCollection.Builder leds)
        {
            int count = System.Math.Max(1, def.LightCount);

            if (def.ApiVersion == AlienwareApiVersion.PerKeyV5
                || def.ApiVersion == AlienwareApiVersion.PerKeyV8)
            {
                foreach (var entry in AlienwareDefaultKeymap.Build(def))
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
