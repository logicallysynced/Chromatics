#nullable enable

using Chromatics.Core;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Core;

namespace Chromatics.Layers
{
    public sealed class DynamicBattleStanceProcessor : SolidColorProcessor
    {
        protected override Color? ColorFor(IMappingLayer layer, GameFrame game, PaletteColorModel palette) => game.Player switch
        {
            null => null,
            { InCombat: true } => ColorOf(palette.BattleEngaged),
            _ => layer.allowBleed ? Color.Transparent : ColorOf(palette.BattleNotEngaged),
        };
    }
}
