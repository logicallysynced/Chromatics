using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Layers
{
    /// <summary>Makes the processor of a layer type when a layer first needs it, and keeps it until the player logs out.</summary>
    public class LayerProcessorFactory
    {
        private static LayerProcessorFactory _instance;
        private readonly Dictionary<BaseLayerType, LayerProcessor> _baseProcessors = new();
        private readonly Dictionary<DynamicLayerType, LayerProcessor> _dynamicProcessors = new();
        private readonly HashSet<Enum> _unknownTypes = new();

        private LayerProcessorFactory() { }

        public static LayerProcessorFactory Instance => _instance ??= new LayerProcessorFactory();

        public LayerProcessor GetProcessor(BaseLayerType type)
        {
            if (!_baseProcessors.TryGetValue(type, out var processor))
                _baseProcessors[type] = processor = CreateBaseProcessor(type);
            return processor;
        }

        public LayerProcessor GetProcessor(DynamicLayerType type)
        {
            if (!_dynamicProcessors.TryGetValue(type, out var processor))
                _dynamicProcessors[type] = processor = CreateDynamicProcessor(type);
            return processor;
        }

        private LayerProcessor CreateBaseProcessor(BaseLayerType type) => type switch
        {
            BaseLayerType.Static => new StaticProcessor(),
            BaseLayerType.ReactiveWeather => new ReactiveWeatherProcessor(),
            BaseLayerType.BattleStance => new BaseBattleStanceProcessor(),
            BaseLayerType.JobClasses => new JobClassesProcessor(),
            BaseLayerType.ScreenCapture => ScreenCaptureProcessor.Instance,
            BaseLayerType.AudioVisualizer => AudioVisualizerBaseProcessor.Instance,
            BaseLayerType.Black => new BlackBaseProcessor(),
            _ => Unknown(type),
        };

        private LayerProcessor CreateDynamicProcessor(DynamicLayerType type) => type switch
        {
            DynamicLayerType.None => new NoneProcessor(),
            DynamicLayerType.Highlight => new HighlightProcessor(),
            DynamicLayerType.Keybinds => KeybindsProcessor.Instance,
            DynamicLayerType.EnmityTracker => new EnmityTrackerProcessor(),
            DynamicLayerType.TargetHP => new TargetHPProcessor(),
            DynamicLayerType.TargetCastbar => new TargetCastbarProcessor(),
            DynamicLayerType.HPTracker => new HPTrackerProcessor(),
            DynamicLayerType.MPTracker => new MPTrackerProcessor(),
            DynamicLayerType.JobGaugeA => new JobGaugeAProcessor(),
            DynamicLayerType.JobGaugeB => new JobGaugeBProcessor(),
            DynamicLayerType.JobGaugeC => new JobGaugeCProcessor(),
            DynamicLayerType.ExperienceTracker => new ExperienceTrackerProcessor(),
            DynamicLayerType.BattleStance => new DynamicBattleStanceProcessor(),
            DynamicLayerType.Castbar => new CastbarProcessor(),
            DynamicLayerType.JobClassesHighlight => new JobClassesHighlightProcessor(),
            DynamicLayerType.ReactiveWeatherHighlight => new ReactiveWeatherHighlightProcessor(),
            DynamicLayerType.FocusTargetHP => new FocusTargetHPProcessor(),
            DynamicLayerType.FocusTargetCastbar => new FocusTargetCastbarProcessor(),
            DynamicLayerType.Black => new BlackProcessor(),
            _ => Unknown(type),
        };

        // One damaged layer must not stop the others.
        private LayerProcessor Unknown(Enum type)
        {
            if (_unknownTypes.Add(type))
                Logger.WriteConsole(LoggerTypes.Error, $"A layer has a type this version does not know ({type.GetType().Name} {type}), so it stays dark.", forwardToSentry: false);
            return new NoneProcessor();
        }

        public IEnumerable<LayerProcessor> GetActiveBaseProcessors() => _baseProcessors.Values;

        public IEnumerable<LayerProcessor> GetActiveDynamicProcessors() => _dynamicProcessors.Values;

        // These run beside the processor of the layer's own type, and are never made again.
        private static IEnumerable<LayerProcessor> OverlayProcessors =>
            EffectLayerProcessorFactory.GetProcessors().Values.Append(RaidEffectProcessor.Instance).Append(RaidEffectHighlightProcessor.Instance);

        private Dictionary<int, IMappingLayer> _lastLayers = new();

        /// <summary>
        /// Takes the lights of deleted layers off the devices. Call once per tick with
        /// the layers that exist. An import puts other layers under the same ids.
        /// </summary>
        public void ForgetDeletedLayers(IEnumerable<IMappingLayer> layers)
        {
            // A damaged file can hold an id twice.
            var current = new Dictionary<int, IMappingLayer>();
            foreach (var layer in layers) current.TryAdd(layer.layerID, layer);

            foreach (var (id, last) in _lastLayers)
            {
                if (current.TryGetValue(id, out var now) && ReferenceEquals(now, last)) continue;
                RGBController.RemoveLayerGroup(id);
                foreach (var processor in _baseProcessors.Values.Concat(_dynamicProcessors.Values).Concat(OverlayProcessors))
                    processor.CleanupLayer(id);
            }

            foreach (var (id, layer) in current)
                if (!_lastLayers.TryGetValue(id, out var last) || !ReferenceEquals(layer, last)) layer.requestUpdate = true;

            _lastLayers = current;
        }

        /// <summary>Takes every layer off the devices. The next tick starts all of them over.</summary>
        public void DisposeAll()
        {
            foreach (var processor in OverlayProcessors)
                foreach (var id in _lastLayers.Keys) processor.CleanupLayer(id);
            _lastLayers = new();

            RGBController.ResetLayerGroups();

            foreach (var processor in _baseProcessors.Values.Concat(_dynamicProcessors.Values)) processor.Dispose();
            _baseProcessors.Clear();
            _dynamicProcessors.Clear();
        }
    }
}
