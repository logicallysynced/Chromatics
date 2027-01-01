#nullable enable

using Chromatics.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Layers
{
    /// <summary>An effect for a fight, or for one phase of it.</summary>
    /// <param name="Name">What the decorator harness calls it.</param>
    /// <param name="Zones">Zone names as the game gives them in English.</param>
    public sealed record RaidEffect(string Name, string[] Zones, Func<PaletteColorModel, EffectColors> Colors, EffectRecipe Recipe)
    {
        /// <summary>The music this effect belongs to. Null plays for any other music in the zone.</summary>
        public uint? BgmId { get; init; }

        /// <summary>Waits for the music and starts again when it changes.</summary>
        public bool FollowsMusic { get; init; }

        /// <summary>The colour of highlighted keys during the effect.</summary>
        public Func<PaletteColorModel, ColorMapping>? KeyColor { get; init; }
    }

    /// <summary>An animation for a weather, or for a weather in one zone.</summary>
    /// <param name="Name">What the decorator harness calls it.</param>
    /// <param name="Weathers">Weather names as the game gives them in English.</param>
    /// <param name="IsOn">The user's setting for this animation.</param>
    public sealed record WeatherEffect(
        string Name, string[] Weathers, Func<EffectTypesModel, bool> IsOn,
        Func<PaletteColorModel, EffectColors> Colors, EffectRecipe Recipe)
    {
        /// <summary>Plays only in this zone, and there before one for any zone.</summary>
        public string? Zone { get; init; }
    }

    /// <summary>
    /// Every raid and weather effect. The app plays them from here and the
    /// decorator harness lists them from here.
    /// </summary>
    public static partial class EffectCatalog
    {
        public static RaidEffect? RaidFor(string zone, uint bgmId) =>
            Raid.FirstOrDefault(e => e.Zones.Contains(zone) && e.BgmId == bgmId)
            ?? Raid.FirstOrDefault(e => e.Zones.Contains(zone) && e.BgmId is null);

        /// <summary>The animations that fit, best first. The user can have any of them switched off.</summary>
        public static IEnumerable<WeatherEffect> WeatherFor(string zone, string weather) =>
            Weather.Where(e => e.Weathers.Contains(weather) && (e.Zone is null || e.Zone == zone)).OrderBy(e => e.Zone is null);

        // One highlight between two stretches of the base colour.
        private static GradientShape Bands => new(Conical: false, (0f, 0), (0.25f, 1), (0.75f, 0), (1f, 1));

        // The base colour once, then three highlights twice.
        private static GradientShape Wheel(bool conical) =>
            new(conical, (0f, 0), (0.20f, 1), (0.35f, 2), (0.50f, 3), (0.65f, 1), (0.80f, 2), (0.95f, 3));
    }
}
