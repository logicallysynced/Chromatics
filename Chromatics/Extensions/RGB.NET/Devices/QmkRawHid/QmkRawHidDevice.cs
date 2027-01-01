using HidSharp;
using RGB.NET.Core;
using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices.QmkRawHid
{
    public class QmkRawHidDevice(DeviceId id, QmkRawHidDeviceInfo info, QmkRawHidUpdateQueue updateQueue, QmkRawHidClientDefinition def, HidStream stream, string devicePath)
        : OwnDevice<QmkRawHidDeviceInfo>(id, info, updateQueue, stream)
    {
        public override string DevicePath => devicePath;

        public override Task RestoreAsync() => updateQueue.RestoreAsync();

        // Layout: VIA-only devices show up as a single representative LED
        // (LedId.Custom1) since VIA can't drive per-key from the host.
        // OpenRGB-QMK devices iterate the Layout entries the provider built
        // — these carry LedId.Keyboard_* semantic IDs where the firmware reports
        // the keycode, or LedId.Custom1+i synthetic ids as a fallback. RGB.NET treats both identically; the
        // semantic IDs are just what lets Chromatics' Highlight / Keybinds
        // layers light the right physical keys out of the box.
        protected override void InitializeLeds(LedCollection.Builder leds)
        {
            if (def.Protocol == QmkRawHidProtocolMode.ViaOnly || def.Layout.Count == 0)
            {
                var single = leds.Add(LedId.Custom1, new Point(0, 0), new Size(60, 60));
                single.Shape = Shape.Rectangle;
                return;
            }

            // OpenRGB-QMK: one LED per firmware index, ordered by FirmwareIndex
            // so the UpdateQueue's bulk-set path can pack rgbBytes in the
            // canonical strip order without a re-sort per frame.
            for (int i = 0; i < def.Layout.Count; i++)
            {
                var entry = def.Layout[i];
                var led = leds.Add(entry.PreferredLedId, entry.Location, entry.Size);
                led.Shape = Shape.Rectangle;
            }
        }
    }
}
