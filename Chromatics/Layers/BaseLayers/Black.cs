using Chromatics.Extensions.RGB.NET;
using Chromatics.Core;
using Chromatics.Interfaces;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Layers
{
    // Base layer that holds every key at black. StaticProcessor with the
    // palette read removed: black is the point of the layer, so the colour
    // never varies and the disabled state paints the same thing.
    public class BlackBaseProcessor : LayerProcessor
    {
        private static BlackBaseProcessor _instance;
        private bool _disposed = false;

        private static readonly Color BlackColor = Rgb.Of(0, 0, 0);
        // The colour never changes, so one brush serves every tick and
        // every layer - the per-tick allocation the Static template does
        // is churn for nothing here.
        private static readonly SolidColorBrush BlackBrush = new SolidColorBrush(BlackColor);

        private BlackBaseProcessor() { }

        public static BlackBaseProcessor Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new BlackBaseProcessor();
                }
                return _instance;
            }
        }

        public override void Process(IMappingLayer layer)
        {
            if (_disposed) return;

            if (RGBController.IsBaseLayerEffectRunning(layer.deviceGuid)) return;

            var _layergroups = RGBController.GetLiveLayerGroups();
            var ledArray = GetLedArray(layer);

            EffectLedGroup layergroup;
            if (_layergroups.ContainsKey(layer.layerID))
            {
                layergroup = _layergroups[layer.layerID].FirstOrDefault();
                layergroup.ZIndex = layer.zindex;
            }
            else
            {
                layergroup = new EffectLedGroup(surface, ledArray)
                {
                    ZIndex = layer.zindex,
                };

                var lg = new EffectLedGroup[] { layergroup };
                _layergroups[layer.layerID] = lg;
            }

            foreach (var led in layergroup)
            {
                if (led.Color != BlackColor)
                {
                    led.Paint(BlackColor);
                }
            }

            layergroup.Brush = BlackBrush;
            _init = true;
            layer.requestUpdate = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    var _layergroups = RGBController.GetLiveLayerGroups();
                    foreach (var layergroup in _layergroups.Values.SelectMany(lg => lg))
                    {
                        layergroup?.Detach();
                    }
                    _layergroups.Clear();
                }

                _disposed = true;
            }

            base.Dispose(disposing);
            _instance = null;
        }
    }
}
