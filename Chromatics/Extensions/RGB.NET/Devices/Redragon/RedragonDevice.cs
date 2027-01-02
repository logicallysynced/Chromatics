using HidSharp;
using RGB.NET.Core;

namespace Chromatics.Extensions.RGB.NET.Devices.Redragon
{
    // Single-LED mouse device. The firmware exposes one addressable colour
    // zone (the logo + DPI underglow share the same register) so we model
    // the device with a single LedId.Mouse1 LED placed at the origin of a
    // tiny synthetic grid. The Mapping tab places it visually wherever the
    // user wants - Chromatics doesn't infer a physical mouse layout.
    public class RedragonDevice(DeviceId id, RedragonDeviceInfo info, RedragonUpdateQueue updateQueue, RedragonClientDefinition def, HidStream stream)
        : OwnDevice<RedragonDeviceInfo>(id, info, updateQueue, stream)
    {
        public override string DevicePath => def.DevicePath;

        protected override void InitializeLeds(LedCollection.Builder leds)
        {
            const float cell = 30f;
            var led = leds.Add(LedId.Mouse1, new Point(0, 0), new Size(cell, cell));
            led.Shape = Shape.Rectangle;
        }
    }
}
