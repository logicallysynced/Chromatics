using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.ViewModels.Mapping
{
    // Turns the light positions a device reports into keycap positions that do
    // not overlap. Only the drawing uses them. Moving the real lights would
    // change how effects look.
    public static class LightPositions
    {
        // A wider picture needs too much scrolling, so the grid is easier to use.
        private const double MaxWidth = 1600;

        public static IReadOnlyDictionary<LedId, Point> Read(IRGBDevice device)
            => device.Leds.ToDictionary(l => l.Id, l => new Point(l.Location.X + l.Size.Width / 2, l.Location.Y + l.Size.Height / 2));

        // Returns null when the positions say nothing useful. Providers that do
        // not know where the lights are put them all in one row or one spot.
        // cellWidth and cellHeight include the gap between two keycaps.
        public static Dictionary<LedId, (double X, double Y)> Arrange(IReadOnlyDictionary<LedId, Point> centres,
                                                                      double cellWidth, double cellHeight, double maxHeight)
        {
            if (centres == null || centres.Count < 2) return null;
            var points = centres.Values.ToList();
            if (points.Any(p => !float.IsFinite(p.X) || !float.IsFinite(p.Y))) return null;

            double left = points.Min(p => p.X), top = points.Min(p => p.Y);
            double rangeX = points.Max(p => p.X) - left, rangeY = points.Max(p => p.Y) - top;
            if (rangeX <= 0 || rangeY <= 0) return null;

            double scaleX = SmallestScale(points, cellWidth, cellHeight);
            double scaleY = scaleX;

            if (rangeY * scaleY + cellHeight > maxHeight)
            {
                scaleY = (maxHeight - cellHeight) / rangeY;
                scaleX = Math.Max(scaleY, SmallestScaleX(points, cellWidth, cellHeight, scaleY));
            }

            if (!double.IsFinite(scaleX) || rangeX * scaleX + cellWidth > MaxWidth) return null;

            return centres.ToDictionary(c => c.Key, c => ((c.Value.X - left) * scaleX, (c.Value.Y - top) * scaleY));
        }

        private static double SmallestScale(List<Point> points, double cellWidth, double cellHeight)
            => Pairs(points).Max(d => Math.Min(cellWidth / d.X, cellHeight / d.Y));

        private static double SmallestScaleX(List<Point> points, double cellWidth, double cellHeight, double scaleY)
            => Pairs(points).Where(d => d.Y * scaleY < cellHeight - 0.001).Select(d => cellWidth / d.X).DefaultIfEmpty(0).Max();

        private static IEnumerable<(double X, double Y)> Pairs(List<Point> points)
        {
            for (int a = 0; a < points.Count; a++)
                for (int b = a + 1; b < points.Count; b++)
                    yield return (Math.Abs((double)points[a].X - points[b].X), Math.Abs((double)points[a].Y - points[b].Y));
        }
    }
}
