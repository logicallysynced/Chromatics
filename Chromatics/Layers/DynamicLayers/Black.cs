#nullable enable

using Chromatics.Core;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Core;

namespace Chromatics.Layers
{
    /// <summary>Keeps keys dark, over whatever the layers under it show.</summary>
    public sealed class BlackProcessor : SolidColorProcessor
    {
        protected override Color? ColorFor(IMappingLayer layer, GameFrame game, PaletteColorModel palette) =>
            Black;
    }
}
