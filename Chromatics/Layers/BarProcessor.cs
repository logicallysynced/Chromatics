#nullable enable

using Chromatics.Core;
using Chromatics.Interfaces;
using Chromatics.Models;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Layers
{
    /// <summary>A layer that shows one value of the game as a bar.</summary>
    public abstract class BarProcessor : LayerProcessor
    {
        private readonly Dictionary<int, KeyBar> _bars = [];

        /// <summary>The value to show. Null leaves the bar as it is, and <see cref="BarValue.Nothing"/> clears it.</summary>
        protected abstract BarValue? Read(GameFrame game, PaletteColorModel palette);

        public sealed override void Process(IMappingLayer layer, GameFrame game)
        {
            if (layer.requestUpdate || !layer.Enabled) CleanupLayer(layer.layerID);
            if (!layer.Enabled || surface is not { } live) return;
            if (Read(game, RGBController.GetActivePalette()) is not { } value) return;

            if (!_bars.TryGetValue(layer.layerID, out var bar)) _bars[layer.layerID] = bar = new KeyBar();

            if (ReferenceEquals(value, BarValue.Nothing)) bar.Clear();
            else bar.Show(live, GetLedSortedArray(layer), layer.layerModes, layer.zindex, layer.allowBleed, value);

            RGBController.GetLiveLayerGroups()[layer.layerID] = bar.Groups;
            layer.requestUpdate = false;
        }

        public override void CleanupLayer(int layerID)
        {
            if (_bars.Remove(layerID, out var bar)) bar.Clear();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                foreach (var id in _bars.Keys.ToList()) CleanupLayer(id);

            base.Dispose(disposing);
        }
    }
}
