#nullable enable

using Chromatics.Core;
using Chromatics.Models;

namespace Chromatics.Layers
{
    public sealed class CastbarProcessor : BarProcessor
    {
        protected override BarValue? Read(GameFrame game, PaletteColorModel palette) => game.Player is { } player
            ? new BarValue(player.CastingPercentage, 1, ColorOf(palette.CastChargeFull), ColorOf(palette.CastChargeEmpty), BarRounding.Nearest)
            : null;
    }
}
