using RGB.NET.Core;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.Devices.Lights;

namespace Chromatics.Extensions.RGB.NET.Devices.DynamicLighting
{
    public class DynamicLightingDevice(DeviceId id, DynamicLightingDeviceInfo info, DynamicLightingUpdateQueue updateQueue, DynamicLightingClientDefinition def)
        : OwnDevice<DynamicLightingDeviceInfo>(id, info, updateQueue)
    {
        public override string DevicePath => def.DeviceId;

        // Windows cannot say what the lamps showed before. Most devices keep the last
        // frame, and setting LampArray.IsEnabled to false broke turning them on again
        // in the same session.
        public override Task RestoreAsync() => updateQueue.TurnDarkAsync();

        // Layout pulls per-lamp metadata from the WinRT LampArray:
        //
        //   - For keyboard-kind devices, LampInfo.GetPurposes() identifies
        //     control lamps (the actual keys); we map each by its
        //     VirtualKey association via LampArray.GetIndicesForKey() so
        //     the Highlight / Keybind layers light the right physical
        //     keys without manual setup.
        //
        //   - For non-keyboard devices (mice, chassis, headsets, etc.),
        //     we expose each lamp as Custom1..N and use LampInfo.Position
        //     for the RGB.NET Point so spatial decorators (radial pulses)
        //     can compute distances correctly.
        //
        // LampArray.MinUpdateInterval is the OEM's claimed cap on update
        // rate; we don't enforce it client-side because the trigger's
        // 30Hz cadence is already inside the documented envelope for
        // every shipping LampArray device family.
        protected override void InitializeLeds(LedCollection.Builder leds)
        {
            var lamps = def.Lamps;
            int lampCount = lamps.Count;

            // Bounding box is in millimetres. RGB.NET uses arbitrary
            // units, but ratios are what matter for decorators — so
            // multiply by a fixed scale that keeps positions in the
            // same numerical range as our other providers (Custom1..N
            // grids use a 30-unit cell). 10 units per mm produces a
            // ~430-unit-wide keyboard, which sits comfortably alongside
            // the QMK and Alienware layouts at default cell sizes.
            const float MmToUnits = 10f;

            // Try VirtualKey-based semantic mapping first for keyboards.
            // GetIndicesForKey returns the lamp indices the OS associates
            // with that virtual key; for the standard ANSI 104 we walk
            // each LedId.Keyboard_* and look it up.
            bool isKeyboard = lamps.Kind == LampArrayKind.Keyboard;
            var assigned = new HashSet<int>();
            var ledIndexByLedId = new Dictionary<LedId, int>();

            if (isKeyboard)
            {
                foreach (var (ledId, vk) in DynamicLightingKeyMap.LedIdToVirtualKey)
                {
                    int[] indices = lamps.FindKey(vk);
                    if (indices.Length == 0) continue;
                    int lampIndex = indices[0];
                    if (lampIndex < 0 || lampIndex >= lampCount) continue;
                    if (assigned.Contains(lampIndex)) continue;

                    AddLed(leds, lamps, lampIndex, ledId, MmToUnits);
                    ledIndexByLedId[ledId] = lampIndex;
                    assigned.Add(lampIndex);
                }
            }

            // Anything not claimed by the semantic mapping (non-keyboard
            // devices, plus keyboard lamps that aren't standard ANSI keys
            // — function row extras, status LEDs, logos) gets Custom1..N
            // in lamp-index order. This guarantees every lamp the OS
            // exposes is addressable from Chromatics.
            int customCounter = 0;
            for (int i = 0; i < lampCount; i++)
            {
                if (assigned.Contains(i)) continue;
                var ledId = (LedId)((int)LedId.Custom1 + customCounter);
                AddLed(leds, lamps, i, ledId, MmToUnits);
                ledIndexByLedId[ledId] = i;
                customCounter++;
            }

            updateQueue.SetLedIndexMap(ledIndexByLedId);
        }

        private void AddLed(LedCollection.Builder leds, ILamps lamps, int lampIndex, LedId ledId, float mmToUnits)
        {
            // Lamp positions are Vector3 in millimetres relative to the
            // device bounding box origin. We project to 2D by dropping Z
            // (depth) since RGB.NET decorators operate in 2D space; for
            // every shipping LampArray device the keys are coplanar so
            // dropping Z loses no information.
            Point location;
            Size size = new Size(20, 20);
            if (lamps.PositionOf(lampIndex) is { } position)
            {
                location = new Point(position.X * mmToUnits, position.Y * mmToUnits);
            }
            else
            {
                // Fallback: arrange in a wider-than-tall grid like the
                // synthetic layouts in DeviceGridHelper.
                int cols = System.Math.Max(1, (int)System.Math.Ceiling(System.Math.Sqrt(lamps.Count * 4.0 / 3.0)));
                int row = lampIndex / cols;
                int col = lampIndex % cols;
                location = new Point(col * 30f, row * 30f);
            }

            leds.Add(ledId, location, size).Shape = Shape.Rectangle;
        }
    }
}
