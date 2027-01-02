#nullable enable

using Chromatics.Core;
using Chromatics.Helpers;
using Chromatics.Interfaces;
using System;
using System.Threading.Tasks;

namespace Chromatics.Layers
{
    // Reads the game and shows raid effects over the background of each device. It
    // runs after the base processor, whichever one the user picked.
    public sealed class RaidEffectProcessor : LayerProcessor
    {
        // Development only. Plays the Arcadia opening from the cutscene viewer in
        // Private Mansion - Mist. Keep it false.
        private const bool CutsceneViewerTestMode = false;

        private static RaidEffectProcessor? _instance;
        private readonly RaidDirector _director = new();
        private readonly RaidOverlays _overlays;
        private RaidScene _scene;
        private bool _disposed;

        /// <summary>What every device shows this tick.</summary>
        public RaidScene Scene => _scene;

        private RaidEffectProcessor()
        {
            _overlays = new RaidOverlays(surface);

            // An effect has to start with the music, not after a compile.
            Task.Run(() => { foreach (var effect in EffectCatalog.Raid) effect.Recipe.Prepare(); });
        }

        public static RaidEffectProcessor Instance => _instance ??= new RaidEffectProcessor();

        /// <summary>Picks the scene for every device. Call once per tick, before the layers.</summary>
        public void Update(GameFrame game)
        {
            // The zone is the one before the loading screen, but the music is already the next.
            if (game.IsPlayerStale) return;

            _scene = default;
            if (game.Player == null) return;

            var zone = game.Zone ?? "";
            bool inViewer = CutsceneViewerTestMode && game.WatchingCutscene && zone == "Private Mansion - Mist";

            // Also while the setting is off, so the fight moves on.
            _scene = _director.Direct(
                new RaidMoment(
                    zone, game.InInstance || inViewer, game.CurrentBgmId, game.WatchingCutscene,
                    game.FirstSceneBgmId, DateTime.UtcNow),
                CutsceneViewerTestMode);
        }

        public override void Process(IMappingLayer layer, GameFrame game) => Show(layer, _scene);

        /// <summary>Shows a scene on one layer, unless the user has effects off.</summary>
        public void Show(IMappingLayer layer, RaidScene scene)
        {
            if (_disposed) return;

            if (scene.Kind == RaidSceneKind.None || !layer.Enabled
                || !RGBController.GetEffectsSettings().effect_raideffects || !MappingLayers.IsDeviceEffectsEnabled(layer.deviceGuid))
            {
                _overlays.Hide(layer.layerID);
                return;
            }

            _overlays.Show(layer.layerID, layer.zindex, GetLedArray(layer), scene);
        }

        public override void CleanupLayer(int layerID) => _overlays.Hide(layerID);

        protected override void Dispose(bool disposing)
        {
            if (!_disposed && disposing) _overlays.Dispose();

            _disposed = true;
            base.Dispose(disposing);
            _instance = null;
        }
    }
}
