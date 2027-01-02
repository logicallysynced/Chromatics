#nullable enable

using Chromatics.Core;
using Chromatics.Models;

namespace Chromatics.Layers
{
    public sealed class HPTrackerProcessor : BarProcessor
    {
        protected override BarValue? Read(GameFrame game, PaletteColorModel palette)
        {
            if (game.Player is not { } player) return null;

            double max = player.HPMax > 0 ? player.HPMax : player.HPCurrent + 1;
            bool critical = player.HPCurrent * 100.0 / max < AppSettings.GetSettings().criticalHpPercentage;
            return new BarValue(player.HPCurrent, max, ColorOf(critical ? palette.HpCritical : palette.HpFull), ColorOf(palette.HpEmpty), BarRounding.DownToOne);
        }
    }
}
