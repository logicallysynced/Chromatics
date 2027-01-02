#nullable enable

using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Core;
using RGB.NET.Rendering;

namespace Chromatics.Layers
{
    /// <summary>A layer that shows one colour on all its keys. A background that is switched off shows black.</summary>
    public abstract class SolidColorProcessor : LayerProcessor
    {
        protected static readonly Color Black = Rgb.Of(0, 0, 0);

        /// <summary>The colour to show, or null to keep the one it has.</summary>
        protected abstract Color? ColorFor(IMappingLayer layer, GameFrame game, PaletteColorModel palette);

        public sealed override void Process(IMappingLayer layer, GameFrame game)
        {
            bool isBackground = layer.rootLayerType == LayerType.BaseLayer;
            if (isBackground && RGBController.IsBaseLayerEffectRunning(layer.deviceGuid)) return;

            if (!layer.Enabled && !isBackground)
            {
                RGBController.RemoveLayerGroup(layer.layerID);
                return;
            }

            var group = GroupOf(layer, out _);
            if ((layer.Enabled ? ColorFor(layer, game, RGBController.GetActivePalette()) : Black) is { } color)
            {
                if (group.Brush is SolidColorBrush brush) brush.Color = color;
                else group.Brush = new SolidColorBrush(color);
                layer.requestUpdate = false;
            }

            Attach(group);
        }
    }
}
