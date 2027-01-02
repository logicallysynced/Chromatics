#nullable enable

using Chromatics.Core;
using Chromatics.Models;
using System.Linq;

namespace Chromatics.Layers
{
    public sealed class EnmityTrackerProcessor : BarProcessor
    {
        protected override BarValue? Read(GameFrame game, PaletteColorModel palette)
        {
            if (game.Targets is not { } targets || game.Player is not { } player) return null;

            uint enmity = 0;
            if (targets.CurrentTarget is { ID: not 0 } target)
            {
                // The player's own list knows a new target at once. The target's list
                // takes a second or two, and still holds the last target until then.
                enmity = game.PlayerInfo?.EnmityItems?.FirstOrDefault(item => item.ID == target.ID)?.Enmity
                    ?? targets.EnmityItems?.FirstOrDefault(item => item.ID == player.ID)?.Enmity
                    ?? 0;
            }

            var color = enmity switch
            {
                >= 100 => palette.EmnityRed,
                >= 80 => palette.EmnityOrange,
                >= 50 => palette.EmnityYellow,
                _ => palette.EmnityGreen,
            };
            return new BarValue(enmity, 100, ColorOf(color), ColorOf(palette.NoEmnity), BarRounding.Down) { IsSwitch = true };
        }
    }
}
