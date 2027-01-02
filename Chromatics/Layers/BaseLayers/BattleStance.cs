#nullable enable

using Chromatics.Core;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Core;

namespace Chromatics.Layers
{
    public sealed class BaseBattleStanceProcessor : SolidColorProcessor
    {
        protected override Color? ColorFor(IMappingLayer layer, GameFrame game, PaletteColorModel palette) =>
            game.Player is { } player ? ColorOf(player.InCombat ? palette.BattleEngaged : palette.BattleNotEngaged) : null;
    }
}
