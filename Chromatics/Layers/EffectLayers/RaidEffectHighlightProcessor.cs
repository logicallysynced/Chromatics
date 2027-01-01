using Chromatics.Extensions.RGB.NET;
using Chromatics.Core;
using Chromatics.Helpers;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Color = RGB.NET.Core.Color;

namespace Chromatics.Layers
{
    // Standalone raid highlight overlay. Runs once per active dynamic
    // highlight layer (Highlight, JobClassesHighlight, ReactiveWeatherHighlight)
    // and paints the user's selected LEDs with the raid highlight colour
    // for the current zone. ZIndex sits above normal dynamic layers so it
    // visibly overrides whichever highlight type the user picked.
    //
    // Like RaidEffectProcessor, overlays live in a private dictionary and
    // are not subject to GameController's requestUpdate / type-switch
    // cleanup of RGBController.GetLiveLayerGroups().
    public sealed class RaidEffectHighlightProcessor : LayerProcessor
    {
        private static RaidEffectHighlightProcessor _instance;
        private readonly Dictionary<int, EffectLedGroup> _overlays = new();
        private bool _disposed;

        // Above normal dynamic layers (typically 1-10) and above
        // RaidEffectProcessor's base overlay (500) so the highlight's
        // colour wins on the keys it claims.
        private const int RaidHighlightZIndex = 600;

        private RaidEffectHighlightProcessor() { }

        public static RaidEffectHighlightProcessor Instance => _instance ??= new RaidEffectHighlightProcessor();

        public override void Process(IMappingLayer layer)
        {
            if (_disposed) return;

            var effectSettings = RGBController.GetEffectsSettings();

            if (!layer.Enabled || !effectSettings.effect_raideffects || !MappingLayers.IsDeviceEffectsEnabled(layer.deviceGuid))
            {
                DetachOverlay(layer.layerID);
                return;
            }

            var handler = GameController.GetGameData();
            if (handler?.Reader == null || !handler.Reader.CanGetActors())
            {
                DetachOverlay(layer.layerID);
                return;
            }

            var player = handler.Reader.GetCurrentPlayer();
            if (player.Entity == null)
            {
                DetachOverlay(layer.layerID);
                return;
            }

            var zone = GameHelper.GetZoneNameById(player.Entity.MapTerritory);
            var gameState = handler.Reader.GetGameState();
            uint currentBgmId = gameState.CurrentBgmId;

            // Only RaidEffectProcessor writes this state. It can run after this
            // processor in the same tick.
            if (RaidEffectState.dutyComplete || string.IsNullOrEmpty(zone) || zone == "???")
            {
                DetachOverlay(layer.layerID);
                return;
            }

            var palette = RGBController.GetActivePalette();
            if (EffectCatalog.RaidFor(zone, currentBgmId)?.KeyColor is not { } keyColor)
            {
                DetachOverlay(layer.layerID);
                return;
            }

            var ledArray = GetLedArray(layer);
            var overlay = GetOrCreateOverlay(layer.layerID, ledArray);
            overlay.Brush = new SolidColorBrush(ColorHelper.ColorToRGBColor(keyColor(palette).Color));
            overlay.Attach(surface);
        }

        public override void CleanupLayer(int layerID) => DetachOverlay(layerID);

        private EffectLedGroup GetOrCreateOverlay(int layerID, Led[] ledArray)
        {
            if (_overlays.TryGetValue(layerID, out var existing))
            {
                if (!existing.SequenceEqual(ledArray))
                {
                    existing.SetLeds(ledArray);
                }
                return existing;
            }

            var group = new EffectLedGroup(surface, ledArray) { ZIndex = RaidHighlightZIndex };
            group.Detach();
            _overlays[layerID] = group;
            return group;
        }

        private void DetachOverlay(int layerID)
        {
            if (!_overlays.TryGetValue(layerID, out var overlay)) return;
            overlay.Brush = new SolidColorBrush(Color.Transparent);
            overlay.Detach();
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    foreach (var overlay in _overlays.Values)
                    {
                        overlay.Detach();
                    }
                    _overlays.Clear();
                }
                _disposed = true;
            }

            base.Dispose(disposing);
            _instance = null;
        }
    }
}
