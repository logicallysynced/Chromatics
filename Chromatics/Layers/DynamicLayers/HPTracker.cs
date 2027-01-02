using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Helpers;
using Chromatics.Interfaces;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using static Chromatics.Helpers.MathHelper;

namespace Chromatics.Layers
{
    public class HPTrackerProcessor : LayerProcessor
    {
        private static HPTrackerProcessor _instance;
        private static Dictionary<int, HPTrackerDynamicModel> layerProcessorModel = new Dictionary<int, HPTrackerDynamicModel>();
        private bool _disposed = false;

        // Private constructor to prevent direct instantiation
        private HPTrackerProcessor() { }

        // Singleton instance access
        public static HPTrackerProcessor Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new HPTrackerProcessor();
                }
                return _instance;
            }
        }

        public override void Process(IMappingLayer layer)
        {
            var reader = layer.Enabled ? GameController.GetGameData()?.Reader : null;
            var player = reader != null && reader.CanGetActors() ? reader.GetCurrentPlayer().Entity : null;
            Show(layer, player is null ? null : (player.HPCurrent, player.HPMax));
        }

        /// <summary>Shows the player's HP. Null leaves the bar as it is.</summary>
        public void Show(IMappingLayer layer, (int Current, int Max)? hp)
        {
            if (_disposed) return;

            HPTrackerDynamicModel model;

            if (!layerProcessorModel.ContainsKey(layer.layerID))
            {
                model = new HPTrackerDynamicModel();
                layerProcessorModel.Add(layer.layerID, model);
            }
            else
            {
                model = layerProcessorModel[layer.layerID];
            }

            var _colorPalette = RGBController.GetActivePalette();
            var _layergroups = RGBController.GetLiveLayerGroups();
            var ledArray = GetLedSortedArray(layer);
            var countKeys = ledArray.Count();

            if (model.init && (layer.requestUpdate || !layer.Enabled))
            {
                DetachAndClearGroups(model._localgroups);
                if (!layer.Enabled) return;
            }

            if (hp is var (currentVal, maxVal))
            {
                var minVal = 0;

                var full_col = ColorHelper.ColorToRGBColor(_colorPalette.HpFull.Color);
                var critical_col = ColorHelper.ColorToRGBColor(_colorPalette.HpCritical.Color);
                var empty_col = ColorHelper.ColorToRGBColor(_colorPalette.HpEmpty.Color);

                if (maxVal <= 0) maxVal = currentVal + 1;

                // The keys keep these two brushes, so a new colour shows even
                // when the number of lit keys stays the same.
                var isCritical = MathHelper.CalculatePercentage(currentVal, maxVal) < AppSettings.GetSettings().criticalHpPercentage;
                model.full_brush.Color = isCritical ? critical_col : full_col;
                model.empty_brush.Color = layer.allowBleed ? Color.Transparent : empty_col;

                if (model._currentMode != layer.layerModes)
                {
                    DetachAndClearGroups(model._localgroups);
                    model._currentMode = layer.layerModes;
                }

                if (layer.layerModes == Enums.LayerModes.Interpolate)
                {
                    var currentVal_Interpolate = LinearInterpolation.Interpolate(currentVal, minVal, maxVal, 0, countKeys);
                    // One key stays lit until the player is dead, or a short bar
                    // goes dark before it can show the critical colour.
                    currentVal_Interpolate = Math.Clamp(currentVal_Interpolate, currentVal > 0 ? Math.Min(1, countKeys) : 0, countKeys);

                    if (currentVal_Interpolate != model._interpolateValue || model._localgroups.Count == 0)
                    {
                        var ledGroups = new List<EffectLedGroup>();

                        for (int i = 0; i < countKeys; i++)
                        {
                            var ledGroup = new EffectLedGroup(surface, [ledArray[i]])
                            {
                                ZIndex = layer.zindex,
                            };

                            ledGroup.Detach();

                            ledGroup.Brush = (i < currentVal_Interpolate) ? model.full_brush : model.empty_brush;
                            ledGroups.Add(ledGroup);
                        }

                        DetachAndClearGroups(model._localgroups);
                        model._localgroups = ledGroups;
                        model._interpolateValue = currentVal_Interpolate;
                    }
                }
                else if (layer.layerModes == Enums.LayerModes.Fade)
                {
                    var currentVal_Fader = ColorHelper.GetInterpolatedColor(currentVal, minVal, maxVal, model.empty_brush.Color, model.full_brush.Color);
                    if (currentVal_Fader != model._faderValue || model._localgroups.Count == 0)
                    {
                        var ledGroup = new EffectLedGroup(surface, ledArray)
                        {
                            ZIndex = layer.zindex,
                            Brush = new SolidColorBrush(currentVal_Fader)
                        };

                        ledGroup.Detach();
                        DetachAndClearGroups(model._localgroups);
                        model._localgroups.Add(ledGroup);
                        model._faderValue = currentVal_Fader;
                    }
                }

                var lg = model._localgroups.ToArray();
                _layergroups[layer.layerID] = lg;
                layer.requestUpdate = false;
            }

            foreach (var layergroup in model._localgroups)
            {
                layergroup.Attach(surface);
            }

            model.init = true;
        }

        private void DetachAndClearGroups(List<EffectLedGroup> groups)
        {
            foreach (var group in groups)
            {
                group?.Detach();
            }
            groups.Clear();
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    var _layergroups = RGBController.GetLiveLayerGroups();
                    if (_layergroups != null)
                    {
                        foreach (var layerGroupArray in _layergroups.Values)
                        {
                            foreach (var layerGroup in layerGroupArray)
                            {
                                layerGroup?.Detach();
                            }
                        }
                        _layergroups.Clear();
                    }
                }

                _disposed = true;
            }

            base.Dispose(disposing);
            _instance = null;
        }

        private class HPTrackerDynamicModel
        {
            public List<EffectLedGroup> _localgroups { get; set; } = new List<EffectLedGroup>();
            public SolidColorBrush empty_brush { get; } = new(Color.Transparent);
            public SolidColorBrush full_brush { get; } = new(Color.Transparent);
            public LayerModes _currentMode { get; set; }
            public int _interpolateValue { get; set; }
            public Color _faderValue { get; set; }
            public bool init { get; set; }
        }
    }
}
