using Chromatics.Extensions.RGB.NET.Devices.Nanoleaf.Protocol;
using RGB.NET.Core;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices.Nanoleaf
{
    public class NanoleafDevice(DeviceId id, NanoleafDeviceInfo info, NanoleafUpdateQueue updateQueue, IReadOnlyList<NanoleafPanelPosition> panels, IReadOnlyList<int> slotTable)
        : OwnDevice<NanoleafDeviceInfo>(id, info, updateQueue)
    {
        public Task CaptureAndStartAsync(bool turnOnIfOff = true) => updateQueue.CaptureAndStartAsync(turnOnIfOff);

        public override void Close() => updateQueue.CloseStream();

        public override Task RestoreAsync() => updateQueue.RestoreOriginalStateAsync();

        // The restore left streaming mode, and panels that started out turned
        // off never entered it. Until then they ignore our frames.
        public override Task WakeAsync() => updateQueue.EnsureStreamingAsync();

        // One LED per live panel at its real layout centroid, with the LedId
        // taken from the panel's SLOT in the persisted slot table - not its
        // enumeration order - so layer assignments survive panels being
        // added or removed from the wall. Tombstoned slots (panels currently
        // absent) simply create no LED; their LedId stays reserved for a
        // return. Nanoleaf coordinates are y-up; we flip to y-down to match
        // RGB.NET / screen space, and normalise so the minimum corner sits
        // at the origin.
        protected override void InitializeLeds(LedCollection.Builder leds)
        {
            if (panels == null || panels.Count == 0)
            {
                var single = leds.Add(LedId.Custom1, new Point(0, 0), new Size(60));
                single.Shape = Shape.Circle;
                return;
            }

            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (var p in panels)
            {
                if (p.X < minX) minX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.X > maxX) maxX = p.X;
                if (p.Y > maxY) maxY = p.Y;
            }

            // Nanoleaf units are relative panel-size lengths; scale so a
            // typical panel spacing reads as a sensible pixel size on the
            // Mappings canvas. Panel side lengths hover around 100 units, so
            // 0.6 keeps a big wall inside the canvas while staying legible.
            const float scale = 0.6f;
            float spanY = (maxY - minY);

            var byId = new Dictionary<int, NanoleafPanelPosition>();
            foreach (var p in panels) byId[p.PanelId] = p;

            for (int slot = 0; slot < slotTable.Count; slot++)
            {
                if (!byId.TryGetValue(slotTable[slot], out var p)) continue;
                float x = (p.X - minX) * scale;
                float y = (spanY - (p.Y - minY)) * scale; // flip y-up to y-down
                var led = leds.Add((LedId)((int)LedId.Custom1 + slot), new Point(x, y), new Size(60));
                led.Shape = Shape.Rectangle;
            }
        }
    }
}
