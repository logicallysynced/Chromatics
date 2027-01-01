using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Helpers;
using Chromatics.Interfaces;
using Chromatics.Layers.DynamicLayers;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using static Chromatics.Helpers.MathHelper;

namespace Chromatics.Layers
{
    public class TargetCastbarProcessor : LayerProcessor
    {
        private static TargetCastbarProcessor _instance;
        private static Dictionary<int, TargetCastbarDynamicModel> layerProcessorModel = new Dictionary<int, TargetCastbarDynamicModel>();
        private bool _disposed = false;

        // Private constructor to prevent direct instantiation
        private TargetCastbarProcessor() { }

        // Singleton instance access
        public static TargetCastbarProcessor Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new TargetCastbarProcessor();
                }
                return _instance;
            }
        }

        public override void Process(IMappingLayer layer)
        {
            var reader = GameController.GetGameData()?.Reader;
            Show(layer, reader != null && reader.CanGetTargetInfo() ? ProgressOf(reader.GetTargetInfo().TargetInfo) : null);
        }

        /// <summary>How far the target's cast is. With no target the bar is empty.</summary>
        public static double ProgressOf(Sharlayan.Core.TargetInfo info) => info?.CurrentTarget?.CastingPercentage ?? 0.0;

        /// <summary>Shows how far a cast is, from 0 to 1. Null leaves the bar as it is.</summary>
        public void Show(IMappingLayer layer, double? progress)
        {
            if (_disposed) return;

            TargetCastbarDynamicModel model;

            if (!layerProcessorModel.ContainsKey(layer.layerID))
            {
                model = new TargetCastbarDynamicModel();
                layerProcessorModel.Add(layer.layerID, model);
            }
            else
            {
                model = layerProcessorModel[layer.layerID];
            }

            // Target Castbar Layer Implementation
            var _colorPalette = RGBController.GetActivePalette();
            var _layergroups = RGBController.GetLiveLayerGroups();
            var ledArray = GetLedSortedArray(layer);
            var countKeys = ledArray.Count();

            // Check if layer has been updated or if layer is disabled or if currently in Preview mode    
            if (model.init && (layer.requestUpdate || !layer.Enabled))
            {
                DetachAndClearGroups(model._localgroups);

                if (!layer.Enabled)
                    return;
            }

            if (progress is { } currentVal)
            {
                var minVal = 0.0;
                var maxVal = 1.0;

                var full_col = ColorHelper.ColorToRGBColor(_colorPalette.TargetCastbar.Color);
                var empty_col = ColorHelper.ColorToRGBColor(_colorPalette.TargetCastbarEmpty.Color); // Bleed layer

                model.full_brush ??= new SolidColorBrush(full_col);
                model.full_brush.Color = full_col;

                model.empty_brush ??= new SolidColorBrush(layer.allowBleed ? Color.Transparent : empty_col);
                model.empty_brush.Color = layer.allowBleed ? Color.Transparent : empty_col;

                // Check if layer mode has changed
                if (model._currentMode != layer.layerModes)
                {
                    DetachAndClearGroups(model._localgroups);
                    model._currentMode = layer.layerModes;
                }

                if (layer.layerModes == Enums.LayerModes.Interpolate)
                {
                    // Interpolate implementation
                    var currentVal_Interpolate = Convert.ToInt32(LinearInterpolation.Interpolate(currentVal, minVal, maxVal, 0, countKeys));
                    currentVal_Interpolate = Math.Max(0, Math.Min(countKeys, currentVal_Interpolate));

                    // Process Lighting
                    if (currentVal_Interpolate != model._interpolateValue || layer.requestUpdate)
                    {
                        var ledGroups = new List<EffectLedGroup>();

                        for (int i = 0; i < countKeys; i++)
                        {
                            var ledGroup = new EffectLedGroup(surface, [ledArray[i]])
                            {
                                ZIndex = layer.zindex,
                            };

                            ledGroup.Detach();

                            ledGroup.Brush = i < currentVal_Interpolate ? model.full_brush : model.empty_brush;
                            ledGroups.Add(ledGroup);
                        }

                        DetachAndClearGroups(model._localgroups);
                        model._localgroups = ledGroups;
                        model._interpolateValue = currentVal_Interpolate;
                    }
                }
                else if (layer.layerModes == Enums.LayerModes.Fade)
                {
                    // Fade implementation
                    var currentVal_Fader = ColorHelper.GetInterpolatedColor(currentVal, minVal, maxVal, model.empty_brush.Color, model.full_brush.Color);

                    if (currentVal_Fader != model._faderValue || layer.requestUpdate)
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

                // Send layers to _layergroups Dictionary to be tracked outside this method
                var lg = model._localgroups.ToArray();

                if (_layergroups.ContainsKey(layer.layerID))
                {
                    _layergroups[layer.layerID] = lg;
                }
                else
                {
                    _layergroups[layer.layerID] = lg;
                }
            }

            // Apply lighting
            foreach (var layergroup in model._localgroups)
            {
                layergroup.Attach(surface);
            }

            model.init = true;
            layer.requestUpdate = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    foreach (var model in layerProcessorModel.Values)
                    {
                        DetachAndClearGroups(model._localgroups);
                    }
                    layerProcessorModel.Clear();
                }

                _disposed = true;
            }

            base.Dispose(disposing);
            _instance = null;
        }

        private void DetachAndClearGroups(List<EffectLedGroup> groups)
        {
            foreach (var group in groups)
            {
                group?.Detach();
            }
            groups.Clear();
        }

        private class TargetCastbarDynamicModel
        {
            public List<EffectLedGroup> _localgroups { get; set; } = new List<EffectLedGroup>();
            public SolidColorBrush empty_brush { get; set; }
            public SolidColorBrush full_brush { get; set; }
            public LayerModes _currentMode { get; set; }
            public int _interpolateValue { get; set; }
            public Color _faderValue { get; set; }
            public bool init { get; set; }
        }
    }
}
