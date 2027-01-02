#nullable enable

using System.Collections.Concurrent;
using System.Reflection;
using Chromatics.Core;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Layers
{
    /// <summary>The weather of the zone, with an animation where <see cref="EffectCatalog"/> has one.</summary>
    public sealed class ReactiveWeatherProcessor : LayerProcessor
    {
        private readonly Dictionary<int, State> _states = [];

        private sealed class State
        {
            public EffectLedGroup? Group;
            public RunningEffect? Running;

            /// <summary>What the colours were picked for. Null while the weather has not been known yet.</summary>
            public (string Zone, string Weather, bool Animate, bool Raids, bool InInstance)? Shown;
        }

        public override void Process(IMappingLayer layer, GameFrame game)
        {
            if (surface is not { } live || RGBController.IsBaseLayerEffectRunning(layer.deviceGuid)) return;

            if (!_states.TryGetValue(layer.layerID, out var state)) _states[layer.layerID] = state = new State();

            var group = GroupOf(layer, out bool isNew);
            if (isNew)
            {
                Stop(state);
                state.Group = group;
                state.Shown = null;
            }

            var palette = RGBController.GetActivePalette();
            if (!layer.Enabled)
            {
                Stop(state);
                state.Shown = null;
                group.Brush = new SolidColorBrush(Rgb.Of(0, 0, 0));
            }
            else if (game.Player != null)
            {
                var settings = RGBController.GetEffectsSettings();
                bool animate = settings.effect_reactiveweather && MappingLayers.IsDeviceEffectsEnabled(layer.deviceGuid);

                var zone = game.Zone ?? "";
                if (zone == "???" || game.Weather is not { Length: > 0 } weather)
                {
                    if (state.Shown == null) group.Brush = new SolidColorBrush(ColorOf(palette.WeatherUnknownBase));
                }
                else if (weather != "CutScene")
                {
                    var now = (zone, weather, animate, settings.effect_raideffects, game.InInstance);
                    if (state.Shown != now)
                    {
                        Stop(state);
                        state.Shown = now;
                        if (animate && EffectCatalog.WeatherFor(zone, weather).FirstOrDefault(e => e.IsOn(settings)) is { } effect)
                        {
                            state.Running = effect.Recipe.Start(group, live, effect.Colors(palette));
                            RGBController.AddRunningEffect(group);
                        }
                        else group.Brush = new SolidColorBrush(GetStillColor(zone, weather, palette));
                    }
                }
            }

            // An animation that paints the lights itself leaves its group off the surface.
            if (group.Decorators.IsEmpty) Attach(group);
            layer.requestUpdate = false;
        }

        private static void Stop(State state)
        {
            state.Running?.Stop();
            state.Running = null;
            if (state.Group is not { } group) return;
            RGBController.RemoveRunningEffect(group);
            group.RemoveAllDecorators();
        }

        public override void CleanupLayer(int layerID)
        {
            if (_states.Remove(layerID, out var state)) Stop(state);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                foreach (var id in _states.Keys.ToList()) CleanupLayer(id);

            base.Dispose(disposing);
        }

        public static Color GetStillColor(string zone, string weather, PaletteColorModel palette) => (zone, weather) switch
        {
            ("Mare Lamentorum", "Fair Skies" or "Moon Dust") => ColorOf(palette.WeatherMoonDustBase),
            ("Ultima Thule", "Fair Skies") => ColorOf(palette.WeatherUltimaThuleAnimationBase),
            (_, "Astromagnetic Storms") => ColorOf(palette.WeatherAstromagneticStormBase),
            _ => GetWeatherColor(weather, palette),
        };

        public static Color GetWeatherColor(string weather, PaletteColorModel palette) =>
            ColorOf(PaletteEntry(weather, "Base", palette) ?? palette.WeatherUnknownBase);

        /// <summary>The palette entry named after a weather, such as WeatherClearSkiesBase.</summary>
        internal static ColorMapping? PaletteEntry(string weather, string suffix, PaletteColorModel palette) =>
            _paletteFields.GetOrAdd((weather, suffix), name => typeof(PaletteColorModel).GetField("Weather" + name.Weather.Replace(" ", "") + name.Suffix))?.GetValue(palette) as ColorMapping;

        private static readonly ConcurrentDictionary<(string Weather, string Suffix), FieldInfo?> _paletteFields = new();
    }
}
