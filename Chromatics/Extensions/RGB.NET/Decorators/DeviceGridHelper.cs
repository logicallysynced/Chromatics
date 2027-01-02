using Chromatics.Core;
using Chromatics.Helpers;
using Chromatics.Localization;
using Chromatics.Layers;
using Chromatics.ViewModels.Mapping;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Extensions.RGB.NET.Decorators
{
    public static class DeviceGridHelper
    {
        // Returns a row/col grid for the LEDs in the group. Tries three sources
        // in order: the US keyboard grid, the Mappings tab once the user has moved
        // a key there, and finally a synthetic default grid.
        public static (Dictionary<LedId, int[]> grid, int maxRow, int maxCol) GetGrid(EffectLedGroup ledGroup)
        {
            var kbGrid = _keyboard;
            if (HasCoverage(ledGroup, kbGrid))
            {
                int maxR = kbGrid.Values.Max(p => p[0]);
                int maxC = kbGrid.Values.Max(p => p[1]);
                return (kbGrid, maxR, maxC);
            }

            var overrideGrid = BuildFromMappingOverrides(ledGroup);
            if (overrideGrid != null)
                return overrideGrid.Value;

            return BuildDefaultGrid(ledGroup);
        }

        // The two keys only ISO keyboards have sit in gaps of the US grid.
        private static readonly Dictionary<LedId, int[]> _keyboard = new(KeyLocalization.QWERTY_Grid)
        {
            [LedId.Keyboard_NonUsTilde] = [3, 12],
            [LedId.Keyboard_NonUsBackslash] = [4, 1],
        };

        private static bool HasCoverage(EffectLedGroup ledGroup, Dictionary<LedId, int[]> grid)
        {
            foreach (var led in ledGroup)
                if (grid.ContainsKey(led.Id))
                    return true;
            return false;
        }

        private static (Dictionary<LedId, int[]> grid, int maxRow, int maxCol)? BuildFromMappingOverrides(EffectLedGroup ledGroup)
        {
            var leds = ledGroup.ToArray();
            if (leds.Length == 0) return null;

            var device = leds[0].Device;
            if (device == null) return null;

            var overrides = MappingLayers.GetDeviceLayoutOverrides(RGBController.GetDeviceGuid(device));
            if (overrides.Count == 0) return null;

            var centres = LightPositions.Read(device);
            if (RazerMouseLights.IsRazerMouse(device))
            {
                var real = RazerMouseLights.Names(device.DeviceInfo.Model);
                centres = centres.Where(c => real.ContainsKey(c.Key)).ToDictionary();
            }

            var keys = centres.Keys.OrderBy(id => (int)id).ToList();
            if (!keys.Any(overrides.ContainsKey)) return null;

            var places = LightPositions.Place(keys, LightPositions.Start(keys, centres), overrides);
            var matched = leds.Where(l => places.ContainsKey(l.Id)).ToDictionary(l => l.Id, l => places[l.Id]);

            return matched.Count < 2 ? null : ToGrid(matched);
        }

        private static (Dictionary<LedId, int[]> grid, int maxRow, int maxCol) BuildDefaultGrid(EffectLedGroup ledGroup)
        {
            var leds = ledGroup.ToArray();
            int count = leds.Length;
            if (count == 0)
                return (new Dictionary<LedId, int[]>(), 0, 0);

            // Arrange as a rectangle: wider than tall, like most devices
            int cols = (int)Math.Ceiling(Math.Sqrt(count * 2));
            int rows = (int)Math.Ceiling((double)count / cols);
            cols = Math.Max(1, cols);
            rows = Math.Max(1, rows);

            var grid = new Dictionary<LedId, int[]>();
            for (int i = 0; i < count; i++)
            {
                int r = i / cols;
                int c = i % cols;
                grid[leds[i].Id] = [r, c];
            }

            return (grid, Math.Max(0, rows - 1), Math.Max(0, cols - 1));
        }

        private static (Dictionary<LedId, int[]> grid, int maxRow, int maxCol) ToGrid(Dictionary<LedId, (double X, double Y)> places)
        {
            var rows = Lines(places.Values.Select(p => p.Y), LightPositions.CellHeight);
            var cols = Lines(places.Values.Select(p => p.X), LightPositions.CellWidth);

            return (places.ToDictionary(p => p.Key, p => new[] { rows.Of(p.Value.Y), cols.Of(p.Value.X) }), rows.Last, cols.Last);
        }

        // Keys far apart must not leave many empty lines between them, or an
        // effect that crosses the grid would miss every light most of the time.
        private static (Func<double, int> Of, int Last) Lines(IEnumerable<double> places, double cell)
        {
            var all = places.ToList();
            double first = all.Min(), range = all.Max() - first;
            int last = Math.Min((int)Math.Round(range / cell), all.Count - 1);
            return (place => last == 0 ? 0 : (int)Math.Round((place - first) / range * last), last);
        }
    }
}
