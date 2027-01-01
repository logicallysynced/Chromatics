using Chromatics.Core;
using Chromatics.Extensions.RGB.NET.Decorators;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Helpers;
using Chromatics.Interfaces;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Layers
{
    public class DutyFinderBellProcessor : LayerProcessor
    {
        private static DutyFinderBellProcessor _instance;
        private static Dictionary<int, DutyFinderBellEffectModel> layerProcessorModel = new Dictionary<int, DutyFinderBellEffectModel>();
        private bool _disposed = false;

        // Private constructor to prevent direct instantiation
        private DutyFinderBellProcessor() { }

        // Singleton instance access
        public static DutyFinderBellProcessor Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new DutyFinderBellProcessor();
                }
                return _instance;
            }
        }

        public override void Process(IMappingLayer layer)
        {
            //Do not apply if layer/effect is disabled
            var effectSettings = RGBController.GetEffectsSettings();

            DutyFinderBellEffectModel model;

            if (!layerProcessorModel.ContainsKey(layer.layerID))
            {
                model = new DutyFinderBellEffectModel();
                layerProcessorModel.Add(layer.layerID, model);
            }
            else
            {
                model = layerProcessorModel[layer.layerID];
            }

            //Duty Finder Bell Effect Layer Implementation
            var _colorPalette = RGBController.GetActivePalette();
            var _layergroups = RGBController.GetLiveLayerGroups();

            // Own group, pinned at the bell's slot in the effect z-order so a
            // simultaneous damage flash composites above it instead of
            // stealing the brush. Rebuilt whenever the generic cleanup in
            // GameController evicted it from the live registry (requestUpdate,
            // type switch, layer reset) so LED reassignments are picked up.
            EffectLedGroup layergroup = model.layergroup;
            bool registered = layergroup != null
                && _layergroups.TryGetValue(layer.layerID, out var registeredGroups)
                && Array.IndexOf(registeredGroups, layergroup) >= 0;
            if (!registered)
            {
                layergroup?.RemoveAllDecorators();
                layergroup?.Detach();
                layergroup = new EffectLedGroup(surface, GetLedArray(layer))
                {
                    ZIndex = EffectZIndex.DutyFinderBell,
                    Brush = model.layergroup?.Brush,
                };
                layergroup.Detach();
                model.layergroup = layergroup;
                RGBController.RegisterLiveLayerGroup(layer.layerID, layergroup);
            }

            if (!layer.Enabled || !effectSettings.effect_dfbell || !MappingLayers.IsDeviceEffectsEnabled(layer.deviceGuid))
            {
                if (model.activeBrush != null && model.activeBrush.Decorators.Length > 0)
                {
                    model.activeBrush.RemoveAllDecorators();
                    layergroup.Brush = new SolidColorBrush(Color.Transparent);
                    model.wasPopped = false;
                    model.activeBrush = null;
                }

                model.wasPopped = false;
                model.wasDisabled = true;
                return;
            }

            var highlight_col = ColorHelper.ColorToRGBColor(_colorPalette.DutyFinderBell.Color);
            var highlight_brush = new SolidColorBrush(highlight_col);

            var flash = new ShotFlashDecorator(surface)
            {
                IsEnabled = true,
                Order = 100,
                Attack = 0.2f,
                Release = 0.2f,
                Sustain = 0.3f,
                Repetitions = 0
            };

            //Process data from FFXIV
            var _memoryHandler = GameController.GetGameData();

            if (_memoryHandler?.Reader != null)
            {
                // Single snapshot per tick — DutyFinderBellPopped is `ContentsFinderQueueState == 3`.
                var gameState = _memoryHandler.Reader.GetGameState();
                bool isPopped = gameState.DutyFinderBellPopped;

                if (isPopped != model.wasPopped && !model.wasDisabled)
                {
                    if (isPopped)
                    {
                        highlight_brush.AddDecorator(flash);

                        layergroup.Brush = highlight_brush;
                        model.activeBrush = highlight_brush;
                        model.wasPopped = true;
                    }
                    else
                    {
                        if (model.activeBrush != null && model.activeBrush.Decorators.Length > 0)
                        {
                            model.activeBrush.RemoveAllDecorators();
                            model.wasPopped = false;
                        }
                    }

                    model.wasPopped = isPopped;
                }

                model.wasDisabled = false;
            }

            //Apply lighting
            if (model.activeBrush != null && model.activeBrush.Decorators.Length == 0)
            {
                layergroup.Brush = new SolidColorBrush(Color.Transparent);
                model.activeBrush = null;
            }

            if (layergroup.Decorators.Length == 0)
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
                    // Dispose managed resources
                    foreach (var model in layerProcessorModel.Values)
                    {
                        if (model.activeBrush != null)
                        {
                            model.activeBrush.RemoveAllDecorators();
                        }
                    }
                    layerProcessorModel.Clear();
                }

                _disposed = true;
            }

            // Call base class implementation if there's one
            base.Dispose(disposing);
            _instance = null;
        }

        private class DutyFinderBellEffectModel
        {
            public bool wasPopped { get; set; }
            public bool wasDisabled { get; set; }
            public SolidColorBrush activeBrush { get; set; }
            public EffectLedGroup layergroup { get; set; }
            public bool init { get; set; }
        }
    }
}
