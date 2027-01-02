#nullable enable

using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using System.Collections.Generic;

namespace Chromatics.Layers
{
    public static partial class EffectCatalog
    {
        public static IReadOnlyList<WeatherEffect> Weather { get; } =
        [
            new("Moon Dust (Mare Lamentorum)", ["Fair Skies", "Moon Dust"], s => s.weather_marelametorum_animation,
                p => EffectColors.From(p.WeatherMoonDustAnimationBase, p.WeatherMoonDustAnimationHighlight),
                new(c => new StarfieldDecorator(c.Group, c.Leds / 4, 20, 900, c.Highlights, c.Surface, false, c.Base)))
                { Zone = "Mare Lamentorum" },

            // The repeated colour makes three stars in four look like moon dust.
            new("Umbral Wind (Mare Lamentorum)", ["Umbral Wind"], s => s.weather_marelametorum_umbralwind_animation,
                p => EffectColors.From(p.WeatherMoonDustAnimationBase, p.WeatherMoonDustAnimationHighlight, p.WeatherMoonDustAnimationHighlight, p.WeatherMoonDustAnimationHighlight, p.WeatherUmbralWindAnimationHighlight),
                new(c => new StarfieldDecorator(c.Group, c.Leds / 4, 20, 800, c.Highlights, c.Surface, false, c.Base)))
                { Zone = "Mare Lamentorum" },

            new("Fair Skies (Ultima Thule)", ["Fair Skies"], s => s.weather_ultimathule_animation,
                p => EffectColors.From(p.WeatherUltimaThuleAnimationBase, p.WeatherUltimaThuleAnimationHighlight1, p.WeatherUltimaThuleAnimationHighlight2, p.WeatherUltimaThuleAnimationHighlight3, p.WeatherUltimaThuleAnimationHighlight4),
                new(c => new StarfieldDecorator(c.Group, c.Leds / 4, 20, 500, c.Highlights, c.Surface, false, c.Base)))
                { Zone = "Ultima Thule" },

            new("Rain", ["Rain"], s => s.weather_rain_animation,
                p => EffectColors.From(p.WeatherRainBase, p.WeatherRainAnimation),
                new(c => new StarfieldDecorator(c.Group, c.Leds / 4, 20, 200, c.Highlights, c.Surface, false, c.Base))),

            new("Showers", ["Showers"], s => s.weather_showers_animation,
                p => EffectColors.From(p.WeatherShowersBase, p.WeatherShowersHighlight),
                new(c => new StarfieldDecorator(c.Group, c.Leds / 4, 20, 100, c.Highlights, c.Surface, false, c.Base))),

            new("Wind", ["Wind"], s => s.weather_wind_animation,
                p => EffectColors.From(p.WeatherWindBase, p.WeatherWindAnimation),
                new(c => GradientMotion.PerSecond(c.Surface, 180, true), Bands)),

            new("Gales", ["Gales"], s => s.weather_gales_animation,
                p => EffectColors.From(p.WeatherGalesBase, p.WeatherGalesAnimation),
                new(c => GradientMotion.PerSecond(c.Surface, 220, true), Bands)),

            new("Dust Storms / Sandstorms", ["Dust Storms", "Sandstorms"], s => s.weather_sandstorms_animation,
                p => EffectColors.From(p.WeatherSandstormsBase, p.WeatherSandstormsAnimationHighlight),
                new(c => GradientMotion.PerSecond(c.Surface, 220, false), Bands)),

            new("Thunder / Thunderstorms", ["Thunder", "Thunderstorms"], s => s.weather_thunder_animation,
                p => EffectColors.From(p.WeatherThunderBase, p.WeatherThunderAnimation),
                new(c => new StrobeDecorator(c.Group, 10000, 100, true, c.Highlights, c.Surface, false, c.Base, false))),

            new("Umbral Wind", ["Umbral Wind"], s => s.weather_umbralwind_animation,
                p => EffectColors.From(p.WeatherUmbralWindAnimationBase, p.WeatherUmbralWindAnimationHighlight),
                new(c => GradientMotion.PerSecond(c.Surface, 200, true), Bands)),

            new("Umbral Static", ["Umbral Static"], s => s.weather_umbralstatic_animation,
                p => EffectColors.From(p.WeatherUmbralStaticAnimationBase, p.WeatherUmbralStaticAnimationHighlight),
                new(c => GradientMotion.PerSecond(c.Surface, 100, true), new(Conical: true, (0f, 0), (0.35f, 1), (0.75f, 0), (1f, 1)))),

            new("Snow", ["Snow"], s => s.weather_snow_animation,
                p => EffectColors.From(p.WeatherSnowBase, p.WeatherSnowAnimationHighlight),
                new(c => new StarfieldDecorator(c.Group, c.Leds / 4, 40, 1500, c.Highlights, c.Surface, false, c.Base))),

            new("Blizzards", ["Blizzards"], s => s.weather_blizzard_animation,
                p => EffectColors.From(p.WeatherBlizzardsBase, p.WeatherBilzzardsAnimationHighlight),
                new(c => new StarfieldDecorator(c.Group, c.Leds / 4, 20, 200, c.Highlights, c.Surface, false, c.Base))),

            new("Everlasting Light", ["Everlasting Light"], s => s.weather_everlastinglight_animation,
                p => EffectColors.From(p.WeatherEverlastingLightBase, p.WeatherEverlastingLightAnimationHighlight),
                new(c => GradientMotion.PerSecond(c.Surface, 80, true), new(Conical: false, (0f, 0), (0.25f, 1), (0.50f, 0), (0.75f, 1), (1f, 0)))),

            new("Astromagnetic Storms", ["Astromagnetic Storms"], s => s.weather_astromagneticstorm_animation,
                p => EffectColors.From(p.WeatherAstromagneticStormBase, p.WeatherAstromagneticStormHighlight1, p.WeatherAstromagneticStormHighlight2, p.WeatherAstromagneticStormHighlight3),
                new(c => GradientMotion.PerSecond(c.Surface, 120, true), Wheel(conical: true))),

            new("Atmospheric Phantasms", ["Atmospheric Phantasms"], s => s.weather_atmosphericphantasms_animation,
                p => EffectColors.From(p.WeatherAtmosphericPhantasmsAnimationBase, p.WeatherAtmosphericPhantasmsHighlight1, p.WeatherAtmosphericPhantasmsHighlight2),
                new(c => new CircularPulseEffect(c.Group, 6, 12, 0.5, 2, c.Highlights, c.Surface, c.Base))),

            new("Illusory Disturbances", ["Illusory Disturbances"], s => s.weather_illusorydisturbances_animation,
                p => EffectColors.From(p.WeatherIllusoryDisturbancesAnimationBase, p.WeatherIllusoryDisturbancesHighligh1, p.WeatherIllusoryDisturbancesHighligh2, p.WeatherIllusoryDisturbancesHighligh3),
                new(c => new CircularPulseEffect(c.Group, 6, 12, 0.5, 2, c.Highlights, c.Surface, c.Base))),

            new("Gravitational Flux", ["Gravitational Flux"], s => s.weather_gravitationalflux_animation,
                p => EffectColors.From(p.WeatherGravitationalFluxAnimationBase, p.WeatherGravitationalFluxHighlight1, p.WeatherGravitationalFluxHighlight2),
                new(c => new BPMHeartbeatEffect(c.Group, 36, 2, c.Highlights, c.Surface, c.Base))),

            new("Meteor Showers", ["Meteor Showers"], s => s.weather_meteorshowers_animation,
                p => EffectColors.From(p.WeatherMeteorShowersBase, p.WeatherMeteorShowersHighlight1, p.WeatherMeteorShowersHighlight2),
                new(c => new StarfieldDecorator(c.Group, c.Leds / 4, 20, 900, c.Highlights, c.Surface, false, c.Base))),

            new("Sporing Mist", ["Sporing Mist"], s => s.weather_sporingmist_animation,
                p => EffectColors.From(p.WeatherSporingMistBase, p.WeatherSporingMistHighlight1, p.WeatherSporingMistHighlight2),
                new(c => new StarfieldDecorator(c.Group, 10, 20, 900, c.Highlights, c.Surface, false, c.Base))),

            new("Annealing Winds", ["Annealing Winds"], s => s.weather_annealingwinds_animation,
                p => EffectColors.From(p.WeatherAnnealingWindsBase, p.WeatherAnnealingWindsHighlight1),
                new(c => GradientMotion.PerSecond(c.Surface, 200, true), Bands)),

            new("Glass Storms", ["Glass Storms"], s => s.weather_glassstorms_animation,
                p => EffectColors.From(p.WeatherGlassStormsAnimationBase, p.WeatherGlassStormsHighlight1),
                new(c => new StarfieldDecorator(c.Group, 10, 20, 900, c.Highlights, c.Surface, false, c.Base))),

            new("Bubble Bloom", ["Bubble Bloom"], s => s.weather_bubblebloom_animation,
                p => EffectColors.From(p.WeatherBubbleBloomAnimationBase, p.WeatherBubbleBloomHighlight1),
                new(c => new BPMSpinnerEffect(c.Group, 32, 1, 180, c.Highlights, c.Surface, c.Base))),
        ];
    }
}
