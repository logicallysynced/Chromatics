#nullable enable

using Chromatics.Core;
using Chromatics.Models;
using Sharlayan.Core;
using System;
using System.Linq;

namespace Chromatics.Layers
{
    /// <summary>One of the three gauge layers. Each shows another gauge of the player's job.</summary>
    public abstract class JobGaugeProcessor : BarProcessor
    {
        protected sealed override BarValue? Read(GameFrame game, PaletteColorModel palette) =>
            game.Player is { } player && game.Gauges is { } gauges ? ReadGauge(player, gauges, palette) ?? BarValue.Nothing : null;

        /// <summary>The gauge of this layer for the player's job, or null when the job has none.</summary>
        protected abstract BarValue? ReadGauge(ActorItem player, JobResourcesContainer gauges, PaletteColorModel palette);

        // Rounded up, so the last stack or second still lights a key.
        protected static BarValue Gauge(double value, double max, ColorMapping full, ColorMapping empty) =>
            new(value, max, ColorOf(full), ColorOf(empty), BarRounding.Up);

        protected static BarValue Gauge(TimeSpan left, double max, ColorMapping full, ColorMapping empty) =>
            Gauge(left.TotalSeconds, max, full, empty);

        protected static BarValue Switch(bool on, ColorMapping full, ColorMapping empty) => Gauge(on ? 1 : 0, 1, full, empty);

        protected static bool HasStatus(ActorItem player, string englishName) =>
            player.StatusItems.Any(status => status?.StatusNameEnglish == englishName);
    }
}
