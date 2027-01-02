#nullable enable

using Chromatics.Core;
using Chromatics.Helpers;
using Chromatics.Models;

namespace Chromatics.Layers
{
    /// <summary>The player's MP, or CP for a crafter and GP for a gatherer.</summary>
    public sealed class MPTrackerProcessor : BarProcessor
    {
        protected override BarValue? Read(GameFrame game, PaletteColorModel palette)
        {
            if (game.Player is not { } player) return null;

            if (GameHelper.IsCrafter(player.Job))
                return new BarValue(player.CPCurrent, player.CPMax, ColorOf(palette.CpFull), ColorOf(palette.CpEmpty), BarRounding.DownToOne);
            if (GameHelper.IsGatherer(player.Job))
                return new BarValue(player.GPCurrent, player.GPMax, ColorOf(palette.GpFull), ColorOf(palette.GpEmpty), BarRounding.DownToOne);
            return new BarValue(player.MPCurrent, player.MPMax, ColorOf(palette.MpFull), ColorOf(palette.MpEmpty), BarRounding.DownToOne);
        }
    }
}
