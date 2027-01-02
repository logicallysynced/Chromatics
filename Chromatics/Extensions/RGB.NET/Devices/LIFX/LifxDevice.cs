using Chromatics.Extensions.RGB.NET.Devices.LIFX.Protocol;
using RGB.NET.Core;
using System.Threading;
using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices.LIFX
{
    public class LifxDevice(DeviceId id, LifxDeviceInfo info, LifxUpdateQueue updateQueue, LifxClientDefinition def)
        : OwnDevice<LifxDeviceInfo>(id, info, updateQueue)
    {
        public string Mac => def.Mac;

        public Task<bool> CaptureOriginalStateAsync(CancellationToken cancellationToken) => updateQueue.CaptureOriginalStateAsync(cancellationToken);

        public Task<bool> IsReachableAsync(CancellationToken cancellationToken) => updateQueue.IsReachableAsync(cancellationToken);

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

            int zones = def.ZoneCount;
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
                int width = product.MatrixWidth;
                int height = product.MatrixHeight;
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
