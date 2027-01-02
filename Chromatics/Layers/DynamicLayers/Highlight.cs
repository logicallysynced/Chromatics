#nullable enable

using Chromatics.Core;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Core;

namespace Chromatics.Layers
{
    public sealed class HighlightProcessor : SolidColorProcessor
    {
        protected override Color? ColorFor(IMappingLayer layer, GameFrame game, PaletteColorModel palette) =>
            ColorOf(palette.HighlightColor);
    }
}
