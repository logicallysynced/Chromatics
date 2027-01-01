using Chromatics.Core;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Helpers;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;

namespace Chromatics.Layers
{
    public class ReactiveWeatherProcessor : LayerProcessor
    {
        private static ReactiveWeatherProcessor _instance;
        private static Dictionary<int, ReactiveWeatherBaseModel> layerProcessorModel = new Dictionary<int, ReactiveWeatherBaseModel>();


        private SolidColorBrush weather_brush;
        private bool _disposed = false;


        // Private constructor to prevent direct instantiation
        private ReactiveWeatherProcessor() { }

        // Singleton instance access
        public static ReactiveWeatherProcessor Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new ReactiveWeatherProcessor();
                }
                return _instance;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    // Dispose managed resources
                    foreach (var model in layerProcessorModel.Values)
                    {
                        model.Running?.Stop();
                    }

                    weather_brush = null;

                    layerProcessorModel.Clear();
                }

                _disposed = true;
            }

            // Call base class implementation to clean up base resources
            base.Dispose(disposing);
            _instance = null;
        }

        public override void Process(IMappingLayer layer)
        {
            if (RGBController.IsBaseLayerEffectRunning(layer.deviceGuid))
            {
                return;
            }

            ReactiveWeatherBaseModel model;

            if (!layerProcessorModel.ContainsKey(layer.layerID))
            {
                model = new ReactiveWeatherBaseModel();
                layerProcessorModel.Add(layer.layerID, model);
            }
            else
            {
                model = layerProcessorModel[layer.layerID];
            }

            //Reactive Weather Base Layer Implementation
            var _colorPalette = RGBController.GetActivePalette();
            // Animated reactive-weather decorators (storms, rain, etc.) are
            // gated on BOTH the global Effects-tab toggle AND the per-device
            // EffectLayer enable. Base weather colour painting below is
            // unaffected — that's the user's chosen base layer, not an "effect".
            var reactiveWeatherEffects = RGBController.GetEffectsSettings().effect_reactiveweather
                                         && MappingLayers.IsDeviceEffectsEnabled(layer.deviceGuid);
            var raidEffects = RGBController.GetEffectsSettings().effect_raideffects;

            var weather_color = ColorHelper.ColorToRGBColor(_colorPalette.WeatherUnknownBase.Color);

            weather_brush = new SolidColorBrush(weather_color);

            var _layergroups = RGBController.GetLiveLayerGroups();
            var effectApplied = false;

            EffectLedGroup layergroup;
            var ledArray = GetLedArray(layer);

            if (_layergroups.ContainsKey(layer.layerID))
            {
                layergroup = _layergroups[layer.layerID].FirstOrDefault();
            }
            else
            {
                layergroup = new EffectLedGroup(surface, ledArray)
                {
                    ZIndex = layer.zindex,
                };

                var lg = new EffectLedGroup[] { layergroup };
                _layergroups[layer.layerID] = lg;

                layergroup.Brush = weather_brush;
                layergroup.Detach();
            }

            if (model._reactiveWeatherEffects != reactiveWeatherEffects)
            {
                if (!reactiveWeatherEffects)
                {
                    StopEffect(layergroup, model);
                }
            }

            // Raid-effect state is owned by RaidEffectProcessor / RaidEffectState
            // now. ReactiveWeather only tracks the toggle so it can re-evaluate
            // weather when the user changes the raid setting.

            if (!layer.Enabled)
            {
                StopEffect(layergroup, model);
                weather_brush.Color = ColorHelper.ColorToRGBColor(System.Drawing.Color.Black);
                layergroup.Brush = weather_brush;
            }
            else
            {
                // Process data from FFXIV
                var _memoryHandler = GameController.GetGameData();

                if (_memoryHandler?.Reader != null && _memoryHandler.Reader.CanGetActors())
                {
                    var getCurrentPlayer = _memoryHandler.Reader.GetCurrentPlayer();
                    if (getCurrentPlayer.Entity == null) return;

                    var currentZone = GameHelper.GetZoneNameById(getCurrentPlayer.Entity.MapTerritory);

                    // Single-per-tick snapshot of game state (InInstance + current weather + name).
                    // DutyFinderBell + Weather extensions' caches are obsolete — GetGameState reads
                    // WeatherManager.WeatherId + Conditions directly from memory and resolves the
                    // weather name via Lumina.
                    var gameState = _memoryHandler.Reader.GetGameState();
                    bool inInstance = gameState.InInstance;

                    if (currentZone != "???" && currentZone != "")
                    {
                        // Weather name comes straight from Sharlayan (WeatherManager.WeatherId →
                        // Lumina Weather sheet). Matches the names in EffectCatalog
                        // ("Rain"/"Thunderstorms"/etc.). May be null if Lumina sqpack
                        // isn't configured — bail the tick if so rather than running effects
                        // with stale/unknown data.
                        var currentWeather = gameState.CurrentWeatherName;
                        if (string.IsNullOrEmpty(currentWeather)) return;

                        if ((model._currentWeather != currentWeather || model._currentZone != currentZone || model._reactiveWeatherEffects != reactiveWeatherEffects || model._raidEffects != raidEffects || layer.requestUpdate || model._inInstance != inInstance) && currentWeather != "CutScene")
                        {
                            effectApplied = ShowWeather(layergroup, currentZone, currentWeather, weather_brush, _colorPalette, reactiveWeatherEffects, surface, model);

                            model._currentWeather = currentWeather;
                            model._currentZone = currentZone;
                            model._inInstance = inInstance;
                        }
                    }
                }
            }

            // Apply lighting
            if (model._reactiveWeatherEffects != reactiveWeatherEffects)
            {
                model._reactiveWeatherEffects = reactiveWeatherEffects;
            }

            if (model._raidEffects != raidEffects)
            {
                model._raidEffects = raidEffects;
            }

            // Both can be null during app shutdown: the surface is disposed
            // by RGBController.Exit while a game-loop tick is still running
            // this Process(), and `layergroup` resolves to null when the
            // _layergroups[layer.layerID] array exists but is empty
            // (FirstOrDefault → null). Either case used to throw a
            // NullReferenceException occasionally on close.
            if (!effectApplied && layergroup != null && surface != null && layergroup.Decorators.Length <= 0)
            {
                layergroup.Attach(surface);
            }

            _init = true;
            layer.requestUpdate = false;
        }

        private class ReactiveWeatherBaseModel
        {
            public RunningEffect Running { get; set; }
            public string _currentWeather { get; set; }
            public string _currentZone { get; set; }
            public bool _reactiveWeatherEffects { get; set; }
            public bool _raidEffects { get; set; }
            public bool _inInstance { get; set; }
        }


        private static void StopEffect(EffectLedGroup group, ReactiveWeatherBaseModel model)
        {
            RGBController.RemoveRunningEffect(group);
            model.Running?.Stop();
            model.Running = null;
            group.RemoveAllDecorators();
        }

        // True when an animation runs, false when the group shows a still colour.
        private static bool ShowWeather(
            EffectLedGroup group, string zone, string weather, SolidColorBrush still, PaletteColorModel palette, bool animate,
            RGBSurface surface, ReactiveWeatherBaseModel model)
        {
            StopEffect(group, model);

            var settings = RGBController.GetEffectsSettings();
            if (animate && EffectCatalog.WeatherFor(zone, weather).FirstOrDefault(e => e.IsOn(settings)) is { } effect)
            {
                model.Running = effect.Recipe.Start(group, surface, effect.Colors(palette));
                RGBController.AddRunningEffect(group);
                return true;
            }

            still.Color = GetStillColor(zone, weather, palette);
            group.Brush = still;
            return false;
        }

        public static Color GetStillColor(string zone, string weather, PaletteColorModel palette) => (zone, weather) switch
        {
            ("Mare Lamentorum", "Fair Skies" or "Moon Dust") => ColorHelper.ColorToRGBColor(palette.WeatherMoonDustBase.Color),
            ("Ultima Thule", "Fair Skies") => ColorHelper.ColorToRGBColor(palette.WeatherUltimaThuleAnimationBase.Color),
            (_, "Astromagnetic Storms") => ColorHelper.ColorToRGBColor(palette.WeatherAstromagneticStormBase.Color),
            _ => GetWeatherColor(weather, palette),
        };

        public static Color GetWeatherColor(string weatherType, PaletteColorModel colorPalette)
        {
        var paletteType = typeof(PaletteColorModel);
        var fieldName = @"Weather" + weatherType.Replace(" ", "") + @"Base";
        var fieldInfo = paletteType.GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);

        if (fieldInfo == null)
        {
            Debug.WriteLine($"Unknown Weather Color Model: {fieldName}");

            return ColorHelper.ColorToRGBColor(colorPalette.WeatherUnknownBase.Color);
        }

        var colorMapping = (ColorMapping)fieldInfo.GetValue(colorPalette);

        return ColorHelper.ColorToRGBColor(colorMapping.Color);
        }

    }

}
