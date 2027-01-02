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

        /// <summary>The ids 4.4 gave keys that are now named by their place, and the ids they have now.</summary>
        public IReadOnlyDictionary<LedId, LedId> MovedKeys { get; private set; } = new Dictionary<LedId, LedId>();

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
            var keys = new Dictionary<LedId, int>();

            if (isKeyboard)
            {
                foreach (var (ledId, vk) in DynamicLightingKeyMap.LedIdToVirtualKey)
                {
                    int[] indices = lamps.FindKey(vk);
                    if (indices.Length == 0) continue;
                    int lampIndex = indices[0];
                    if (lampIndex < 0 || lampIndex >= lampCount) continue;
                    if (assigned.Contains(lampIndex)) continue;

                    keys[ledId] = lampIndex;
                    assigned.Add(lampIndex);
                }

                MovedKeys = NameKeysByPlace(keys, lamps);
                assigned = [.. keys.Values];
                foreach (var (ledId, lampIndex) in keys)
                {
                    AddLed(leds, lamps, lampIndex, ledId, MmToUnits);
                    ledIndexByLedId[ledId] = lampIndex;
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

        // A LedId names a place on a US keyboard, but Windows may look a key up by
        // its own code, which moves with the layout. These give the code at each
        // place. Invalid means no code of ours is there.
        private static readonly Dictionary<LedId, LedId> _codesOnAzerty = new()
        {
            [LedId.Keyboard_Q] = LedId.Keyboard_A,
            [LedId.Keyboard_A] = LedId.Keyboard_Q,
            [LedId.Keyboard_W] = LedId.Keyboard_Z,
            [LedId.Keyboard_Z] = LedId.Keyboard_W,
            [LedId.Keyboard_SemicolonAndColon] = LedId.Keyboard_M,
            [LedId.Keyboard_M] = LedId.Keyboard_CommaAndLessThan,
            [LedId.Keyboard_CommaAndLessThan] = LedId.Keyboard_PeriodAndBiggerThan,
            [LedId.Keyboard_PeriodAndBiggerThan] = LedId.Keyboard_SlashAndQuestionMark,
            [LedId.Keyboard_SlashAndQuestionMark] = LedId.Invalid,
            [LedId.Keyboard_MinusAndUnderscore] = LedId.Keyboard_BracketLeft,
            [LedId.Keyboard_BracketLeft] = LedId.Keyboard_BracketRight,
            [LedId.Keyboard_BracketRight] = LedId.Keyboard_SemicolonAndColon,
            [LedId.Keyboard_ApostropheAndDoubleQuote] = LedId.Keyboard_GraveAccentAndTilde,
            [LedId.Keyboard_GraveAccentAndTilde] = LedId.Keyboard_ApostropheAndDoubleQuote,
        };

        private static readonly Dictionary<LedId, LedId> _codesOnQwertz = new()
        {
            [LedId.Keyboard_Y] = LedId.Keyboard_Z,
            [LedId.Keyboard_Z] = LedId.Keyboard_Y,
            [LedId.Keyboard_BracketLeft] = LedId.Keyboard_SemicolonAndColon,
            [LedId.Keyboard_SemicolonAndColon] = LedId.Keyboard_GraveAccentAndTilde,
            [LedId.Keyboard_GraveAccentAndTilde] = LedId.Keyboard_Backslash,
            [LedId.Keyboard_Backslash] = LedId.Keyboard_SlashAndQuestionMark,
            [LedId.Keyboard_SlashAndQuestionMark] = LedId.Keyboard_MinusAndUnderscore,
            [LedId.Keyboard_MinusAndUnderscore] = LedId.Keyboard_BracketLeft,
            [LedId.Keyboard_BracketRight] = LedId.Keyboard_EqualsAndPlus,
            [LedId.Keyboard_EqualsAndPlus] = LedId.Keyboard_BracketRight,
        };

        /// <summary>Renames the keys if the lamp positions show that Windows looked them up by their code.</summary>
        /// <returns>Old id to new, for the keys that were renamed.</returns>
        public static IReadOnlyDictionary<LedId, LedId> NameKeysByPlace(Dictionary<LedId, int> keys, ILamps lamps)
        {
            float? Y(LedId key) => keys.TryGetValue(key, out int lamp) ? lamps.PositionOf(lamp)?.Y : null;

            bool IsInRowOf(LedId key, LedId row, LedId otherRow) =>
                Y(key) is { } y && Y(row) is { } same && Y(otherRow) is { } other
                && System.Math.Abs(y - same) < System.Math.Abs(y - other);

            var codes = IsInRowOf(LedId.Keyboard_Q, LedId.Keyboard_G, LedId.Keyboard_T) ? _codesOnAzerty
                : IsInRowOf(LedId.Keyboard_Y, LedId.Keyboard_B, LedId.Keyboard_T) ? _codesOnQwertz : null;
            var moved = new Dictionary<LedId, LedId>();
            if (codes == null) return moved;

            var found = new Dictionary<LedId, int>(keys);
            foreach (var (place, code) in codes)
            {
                if (found.TryGetValue(code, out int lamp))
                {
                    keys[place] = lamp;
                    moved[code] = place;
                }
                else keys.Remove(place);
            }
            return moved;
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
