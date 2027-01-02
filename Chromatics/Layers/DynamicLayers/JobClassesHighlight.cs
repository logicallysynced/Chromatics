#nullable enable

using Chromatics.Core;
using Chromatics.Helpers;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Core;

namespace Chromatics.Layers
{
    public sealed class JobClassesHighlightProcessor : SolidColorProcessor
    {
        protected override Color? ColorFor(IMappingLayer layer, GameFrame game, PaletteColorModel palette) =>
            game.Player is { } player ? GameHelper.GetJobClassColor(player.Job, palette, true) : null;
    }
}
