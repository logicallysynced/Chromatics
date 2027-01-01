using Chromatics.Core;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Helpers;
using Chromatics.Interfaces;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Layers
{
    public class HighlightProcessor : LayerProcessor
    {
        private static HighlightProcessor _instance;
        private bool _disposed = false;
        private readonly Dictionary<int, SolidColorBrush> _brushCache = new Dictionary<int, SolidColorBrush>();

        // Private constructor to prevent direct instantiation
        private HighlightProcessor() { }

        // Singleton instance access
        public static HighlightProcessor Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new HighlightProcessor();
                }
                return _instance;
            }
        }

        public override void Process(IMappingLayer layer)
        {
            if (_disposed) return;

            var _colorPalette = RGBController.GetActivePalette();
            var highlight_col = ColorHelper.ColorToRGBColor(_colorPalette.HighlightColor.Color);
            var _layergroups = RGBController.GetLiveLayerGroups();

            var ledArray = GetLedArray(layer);
            EffectLedGroup updatedLayerGroup;

            if (_layergroups.ContainsKey(layer.layerID))
            {
                updatedLayerGroup = _layergroups[layer.layerID].FirstOrDefault();

                if (layer.requestUpdate)
                {
                    updatedLayerGroup.RemoveLeds(updatedLayerGroup);
                    updatedLayerGroup.AddLeds(ledArray);
                }
            }
            else
            {
                updatedLayerGroup = new EffectLedGroup(surface, ledArray)
                {
                    ZIndex = layer.zindex,
                };

                var lg = new EffectLedGroup[] { updatedLayerGroup };
                _layergroups[layer.layerID] = lg;
                updatedLayerGroup.Detach();
            }

            if (!layer.Enabled)
            {
                updatedLayerGroup.Detach();
                return;
            }

            foreach (var led in updatedLayerGroup)
            {
                if (led.Color != highlight_col)
                {
                    led.Paint(highlight_col);
                }
            }

            if (!_brushCache.TryGetValue(layer.layerID, out var brush))
            {
                brush = new SolidColorBrush(highlight_col);
                _brushCache[layer.layerID] = brush;
            }
            else
            {
                brush.Color = highlight_col;
            }
            updatedLayerGroup.Brush = brush;
            updatedLayerGroup.Attach(surface);
            _init = true;
            layer.requestUpdate = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _brushCache.Clear();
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
    }
}
