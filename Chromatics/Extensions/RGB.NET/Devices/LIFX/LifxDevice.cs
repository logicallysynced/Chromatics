using Chromatics.Extensions.RGB.NET.Devices.LIFX.Protocol;
using RGB.NET.Core;
using System.Threading;
using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices.LIFX
{
    public class LifxDevice(DeviceId id, LifxDeviceInfo info, LifxUpdateQueue updateQueue, LifxClientDefinition def)
        : OwnDevice<LifxDeviceInfo>(id, info, updateQueue)
    {
        public Task<bool> CaptureOriginalStateAsync(bool turnOnIfOff, CancellationToken cancellationToken) => updateQueue.CaptureOriginalStateAsync(turnOnIfOff, cancellationToken);

        public override Task RestoreAsync() => updateQueue.RestoreOriginalStateAsync();

        // Painting does not switch a light on. Capturing its state again would,
        // but would also save our own colours as the ones to put back.
        public override Task WakeAsync()
        {
            updateQueue.EnsurePoweredOn();
            return Task.CompletedTask;
        }

        // Layout maps device shape to RGB.NET LEDs. Three families:
        //   - multizone strips → N LEDs in a row, where N is whatever the
        //     device just told us via StateExtendedColorZones (chained
        //     Beams report combined zones; e.g. 7 Beams = 70 zones)
        //   - matrix tiles → width*height LEDs in a grid, capped at 64
        //   - single-colour bulbs / spots / candles → 1 LED at Custom1
        //
        // ZoneCount > 1 wins over the product catalog: an unknown SKU that
        // reports 70 zones is treated as multizone even though the catalog
        // doesn't flag its product id, because the device itself is the
        // ground truth.
        protected override void InitializeLeds(LedCollection.Builder leds)
        {
            var product = LifxProductCatalog.GetOrDefault(def.ProductId);

            // Multizone if either the device reports more than one zone OR
            // the catalog hints it (covers the case where the discovery
            // GetExtendedColorZones reply was dropped on the network).
            int zones = def.ZoneCount > 1 ? def.ZoneCount
                      : product.IsMultizone && product.HintZones > 0 ? product.HintZones
                      : 0;

            if (zones > 1)
            {
                if (zones > 82) zones = 82;

                const float cellWidth = 60f;
                for (int i = 0; i < zones; i++)
                {
                    var led = leds.Add((LedId)((int)LedId.Custom1 + i),
                        new Point(i * cellWidth, 0),
                        new Size(cellWidth, 14));
                    led.Shape = Shape.Rectangle;
                }
                return;
            }

            if (product.IsMatrix)
            {
                int width = product.HintMatrixWidth > 0 ? product.HintMatrixWidth : 8;
                int height = product.HintMatrixHeight > 0 ? product.HintMatrixHeight : 8;
                if (width * height > 64) { width = 8; height = 8; }

                const float cellSize = 36f;
                for (int row = 0; row < height; row++)
                {
                    for (int col = 0; col < width; col++)
                    {
                        int idx = row * width + col;
                        var led = leds.Add((LedId)((int)LedId.Custom1 + idx),
                            new Point(col * cellSize, row * cellSize),
                            new Size(cellSize, cellSize));
                        led.Shape = Shape.Rectangle;
                    }
                }
                return;
            }

            var single = leds.Add(LedId.Custom1, new Point(0, 0), new Size(80));
            single.Shape = Shape.Circle;
        }
    }
}
