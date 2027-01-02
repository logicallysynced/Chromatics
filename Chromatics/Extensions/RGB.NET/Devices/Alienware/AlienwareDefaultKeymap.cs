using Chromatics.Extensions.RGB.NET.Devices.Alienware.Protocol;
using Chromatics.Localization;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Extensions.RGB.NET.Devices.Alienware
{
    /// <summary>
    /// The LEDs of a per-key keyboard, with the lights under each key. A keyboard
    /// that is not in <see cref="AlienwareKeyTables"/> gets a guess: its lights in
    /// reading order. Keys can then be in the wrong place, and the user moves
    /// them in the Mappings tab.
    /// </summary>
    internal static class AlienwareDefaultKeymap
    {
        private const float CellSize = 30f;

        // The gaps that the US layout leaves for them.
        private static readonly Dictionary<LedId, int[]> _isoPlaces = new()
        {
            [LedId.Keyboard_NonUsTilde] = [3, 12],
            [LedId.Keyboard_NonUsBackslash] = [4, 1],
        };

        public sealed record KeymapEntry(LedId LedId, byte[] Lights, Point Location, Size Size);

        public static IReadOnlyList<KeymapEntry> Build(AlienwareClientDefinition def)
        {
            var grid = KeyLocalization.QWERTY_Grid;
            var isNotebook = def.ApiVersion == AlienwareApiVersion.PerKeyV5;
            var keys = AlienwareKeyTables.Find(def.VendorId, def.ProductId) is { } table
                ? [.. table.Select(key => (key.Key, Lights: isNotebook ? [key.Light, .. AlienwareKeyTables.MoreUnder(key.Light)] : new[] { key.Light }))]
                : Guess(Math.Max(1, def.LightCount));

            // Lights that are no ordinary key, such as logos, go in a row below the others.
            var extraRow = grid.Values.Max(place => place[0]) + 2;
            var extras = 0;
            return [.. keys.Select(key =>
            {
                var (row, column) = grid.TryGetValue(key.Key, out var place) || _isoPlaces.TryGetValue(key.Key, out place) ? (place[0], place[1]) : (extraRow + extras / 24, extras++ % 24);
                return new KeymapEntry(key.Key, key.Lights, new Point(column * CellSize, row * CellSize), new Size(CellSize, CellSize));
            })];
        }

        /// <summary>The LEDs 4.4 gave this keyboard, before its keys were known. Empty if they are still the same.</summary>
        public static IReadOnlyList<LedId> EarlierLeds(AlienwareClientDefinition def) =>
            def.ApiVersion == AlienwareApiVersion.ZoneV4 || AlienwareKeyTables.Find(def.VendorId, def.ProductId) == null
                ? []
                : [.. Guess(Math.Max(1, def.LightCount)).Select(key => key.Key)];

        private static List<(LedId Key, byte[] Lights)> Guess(int count)
        {
            var keys = KeyLocalization.QWERTY_Grid.OrderBy(key => key.Value[0]).ThenBy(key => key.Value[1]).Select(key => key.Key).ToList();
            return [.. Enumerable.Range(0, count).Select(i => (i < keys.Count ? keys[i] : LedId.Custom1 + (i - keys.Count), new[] { (byte)i }))];
        }
    }
}
