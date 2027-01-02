#nullable enable

using Chromatics.Core;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Interfaces;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Layers
{
    /// <summary>
    /// Gives the keys of a highlight layer the key colour of the running raid effect.
    /// The groups are its own, so changing a layer's type leaves them alone.
    /// </summary>
    public sealed class RaidEffectHighlightProcessor : LayerProcessor
    {
        // Above every layer the user can place, and below the red flash of a raid.
        private const int RaidHighlightZIndex = 600;

        private static RaidEffectHighlightProcessor? _instance;
        private readonly Dictionary<int, EffectLedGroup> _overlays = [];

        private RaidEffectHighlightProcessor() { }

        public static RaidEffectHighlightProcessor Instance => _instance ??= new RaidEffectHighlightProcessor();

        public override void Process(IMappingLayer layer, GameFrame game)
        {
            var scene = RaidEffectProcessor.Instance.Scene;

            // The flash covers these keys anyway.
            if (scene.Kind == RaidSceneKind.RedFlash) return;

            if (!layer.Enabled || !RGBController.GetEffectsSettings().effect_raideffects || !MappingLayers.IsDeviceEffectsEnabled(layer.deviceGuid)
                || scene.Effect?.KeyColor is not { } keyColor)
            {
                CleanupLayer(layer.layerID);
                return;
            }

            var leds = GetLedArray(layer);
            if (!_overlays.TryGetValue(layer.layerID, out var overlay))
                _overlays[layer.layerID] = overlay = new EffectLedGroup(null, leds) { ZIndex = RaidHighlightZIndex };
            else if (!overlay.SequenceEqual(leds))
                overlay.SetLeds(leds);

            var color = ColorOf(keyColor(RGBController.GetActivePalette()));
            if (overlay.Brush is not SolidColorBrush brush || brush.Color != color) overlay.Brush = new SolidColorBrush(color);
            Attach(overlay);
        }

        public override void CleanupLayer(int layerID)
        {
            if (_overlays.Remove(layerID, out var overlay)) overlay.Detach();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                foreach (var id in _overlays.Keys.ToList()) CleanupLayer(id);

            base.Dispose(disposing);
            _instance = null;
        }
    }
}
