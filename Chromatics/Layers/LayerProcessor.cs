using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Helpers;
using Chromatics.Interfaces;
using Chromatics.Layers.DynamicLayers;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Chromatics.Layers
{
    public abstract class LayerProcessor : IDisposable
    {
        internal bool _init;
        internal RGBSurface surface = RGBController.GetLiveSurfaces();
        private bool _disposed;

        // Declare _layergroups dictionary to store the layer groups
        protected Dictionary<int, EffectLedGroup[]> _layergroups = new Dictionary<int, EffectLedGroup[]>();

        internal Led[] GetLedArray(IMappingLayer layer)
        {
            var device = GetDevice(layer);

            if (device == null)
            {
                return Array.Empty<Led>();
            }

            var ledSet = new HashSet<LedId>(layer.deviceLeds.Values);
            return device.Leds.Where(led => ledSet.Contains(led.Id)).ToArray();
        }

        internal Led[] GetLedSortedArray(IMappingLayer layer)
        {
            var device = GetDevice(layer);

            if (device == null)
            {
                return Array.Empty<Led>();
            }

            return (from led in device.Leds.Select((led, index) => new { Index = index, Led = led })
                    join id in layer.deviceLeds.Values.Select((id, index) => new { Index = index, Id = id })
                    on led.Led.Id equals id.Id
                    orderby id.Index
                    select led.Led).ToArray();
        }

        internal Led[] GetLedBaseArray(IMappingLayer layer, Layer baseLayer)
        {
            var device = GetDevice(layer);

            if (device == null)
            {
                return Array.Empty<Led>();
            }

            var ledSet = new HashSet<LedId>(baseLayer.deviceLeds.Values);
            return device.Leds.Where(led => ledSet.Contains(led.Id)).ToArray();
        }

        internal IRGBDevice GetDevice(IMappingLayer layer)
        {
            return RGBController.GetLiveDevices().FirstOrDefault(d => d.Key == layer.deviceGuid).Value;
        }

        public abstract void Process(IMappingLayer layer);

        public virtual void CleanupLayer(int layerID) { }

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    // Dispose managed resources
                    surface = null;
                    _layergroups.Clear();
                }
                _disposed = true;
            }
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }
    }


    public class NoneProcessor : LayerProcessor
    {
        private static NoneProcessor _instance;

        private NoneProcessor() { }

        public static NoneProcessor Instance => _instance ??= new NoneProcessor();

        // Leaves requestUpdate set. It is the first effect processor to run, and
        // the others have not seen the request yet.
        public override void Process(IMappingLayer layer) { }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            _instance = null;
        }
    }

    // The matching BaseLayerProcessorFactory and DynamicLayerProcessorFactory
    // maps were deleted: nothing called them, and their static initialisers
    // eagerly built every processor singleton while the entries drifted out
    // of date (missing AudioVisualizer, JobGaugeC, the focus-target layers).
    // GameController dispatches base + dynamic layers through
    // LayerProcessorFactory.GetProcessor instead. EffectLayerProcessorFactory
    // stays - GameController iterates its map for effect-layer dispatch.
    public static class EffectLayerProcessorFactory
    {
        private static readonly Dictionary<EffectLayerType, LayerProcessor> layerProcessors = new Dictionary<EffectLayerType, LayerProcessor>
        {
            { EffectLayerType.None, NoneProcessor.Instance },
            { EffectLayerType.DutyFinderBell, DutyFinderBellProcessor.Instance },
            { EffectLayerType.DamageFlash, DamageFlashProcessor.Instance },
            { EffectLayerType.GoldSaucerVegas, GoldSaucerVegasProcessor.Instance },
            { EffectLayerType.CutsceneAnimation, CutsceneAnimationProcessor.Instance },
            { EffectLayerType.CastingSuccess, CastingSuccessProcessor.Instance },
            { EffectLayerType.StatusInflicted, StatusInflictedProcessor.Instance }
        };

        public static Dictionary<EffectLayerType, LayerProcessor> GetProcessors()
        {
            return layerProcessors;
        }
    }


}
