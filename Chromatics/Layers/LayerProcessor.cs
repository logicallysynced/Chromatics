using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Helpers;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Layers
{
    public abstract class LayerProcessor : IDisposable
    {
        internal RGBSurface surface = RGBController.GetLiveSurfaces();

        internal Led[] GetLedArray(IMappingLayer layer) => LedsOf(layer, layer.deviceLeds.Values);

        /// <summary>The layer's keys in the order the user picked them.</summary>
        internal Led[] GetLedSortedArray(IMappingLayer layer)
        {
            var device = GetDevice(layer);
            if (device == null) return [];

            var leds = device.Leds.ToLookup(led => led.Id);
            return [.. layer.deviceLeds.OrderBy(key => key.Key).Select(key => leds[key.Value].FirstOrDefault()).Where(led => led != null).Distinct()];
        }

        internal Led[] GetLedBaseArray(IMappingLayer layer, Layer baseLayer) => LedsOf(layer, baseLayer.deviceLeds.Values);

        private static Led[] LedsOf(IMappingLayer layer, IEnumerable<LedId> keys)
        {
            var device = GetDevice(layer);
            if (device == null) return [];

            var wanted = keys.ToHashSet();
            return [.. device.Leds.Where(led => wanted.Contains(led.Id))];
        }

        protected static Color ColorOf(ColorMapping mapping) => ColorHelper.ColorToRGBColor(mapping.Color);

        internal static IRGBDevice GetDevice(IMappingLayer layer) => RGBController.GetLiveDevice(layer.deviceGuid);

        /// <summary>The one group of a layer that paints all its keys alike. A new one is see-through and not on the surface yet.</summary>
        protected EffectLedGroup GroupOf(IMappingLayer layer, out bool isNew)
        {
            var groups = RGBController.GetLiveLayerGroups();
            var group = groups.TryGetValue(layer.layerID, out var own) ? own.FirstOrDefault() : null;

            isNew = group == null;
            if (isNew)
            {
                group = new EffectLedGroup(null, GetLedArray(layer)) { Brush = new SolidColorBrush(Color.Transparent) };
                groups[layer.layerID] = [group];
            }

            if (group.ZIndex != layer.zindex)
            {
                // The surface sorts its groups when they are attached.
                group.Detach();
                group.ZIndex = layer.zindex;
            }

            return group;
        }

        protected void Attach(EffectLedGroup group)
        {
            // The app clears the field from another thread while it closes.
            if (surface is { } live && group.Surface == null) group.Attach(live);
        }

        /// <summary>
        /// Gives an effect a group of its own beside the other effects of the layer.
        /// True when it is a new one, because the game loop took the last one away.
        /// </summary>
        protected bool EnsureOwnGroup(IMappingLayer layer, int zIndex, ref EffectLedGroup group)
        {
            if (group != null && RGBController.GetLiveLayerGroups().TryGetValue(layer.layerID, out var registered) && registered.Contains(group))
                return false;

            var brush = group?.Brush;
            if (group != null)
            {
                group.RemoveAllDecorators();
                group.Detach();
                RGBController.RemoveRunningEffect(group);
            }

            group = new EffectLedGroup(null, GetLedArray(layer)) { ZIndex = zIndex, Brush = brush ?? new SolidColorBrush(Color.Transparent) };
            RGBController.RegisterLiveLayerGroup(layer.layerID, group);
            return true;
        }

        /// <summary>Shows the game on the layer. What the game cannot tell right now is null, and the layer then keeps what it shows.</summary>
        public abstract void Process(IMappingLayer layer, GameFrame game);

        /// <summary>Forgets a layer and takes what it painted off the device.</summary>
        public virtual void CleanupLayer(int layerID) { }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing) surface = null;
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }
    }

    public sealed class NoneProcessor : LayerProcessor
    {
        public override void Process(IMappingLayer layer, GameFrame game) => layer.requestUpdate = false;
    }

    /// <summary>The effects that every effect layer runs, one after another.</summary>
    public static class EffectLayerProcessorFactory
    {
        private static readonly Dictionary<EffectLayerType, LayerProcessor> layerProcessors = new()
        {
            { EffectLayerType.DutyFinderBell, DutyFinderBellProcessor.Instance },
            { EffectLayerType.DamageFlash, DamageFlashProcessor.Instance },
            { EffectLayerType.GoldSaucerVegas, GoldSaucerVegasProcessor.Instance },
            { EffectLayerType.CutsceneAnimation, CutsceneAnimationProcessor.Instance },
            { EffectLayerType.CastingSuccess, CastingSuccessProcessor.Instance },
            { EffectLayerType.StatusInflicted, StatusInflictedProcessor.Instance },
        };

        public static IReadOnlyDictionary<EffectLayerType, LayerProcessor> GetProcessors() => layerProcessors;
    }
}
