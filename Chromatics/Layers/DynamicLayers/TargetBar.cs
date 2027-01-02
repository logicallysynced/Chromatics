#nullable enable

using Chromatics.Core;
using Chromatics.Models;
using Sharlayan.Core;
using Sharlayan.Core.Enums;

namespace Chromatics.Layers
{
    /// <summary>What the bars of the target and the focus target have in common.</summary>
    public abstract class TargetBar : BarProcessor
    {
        /// <summary>The target's HP. Without a target, or with one that has no HP such as a chest, the bar is empty.</summary>
        protected static BarValue Hp(ActorItem? target, ColorMapping claimed, ColorMapping friendly, ColorMapping idle, ColorMapping empty)
        {
            if (target?.Type is not (Actor.Type.PC or Actor.Type.Monster or Actor.Type.NPC)) target = null;

            var full = target is { InCombat: true } ? target.IsAggressive ? claimed : friendly : idle;
            return new BarValue(target?.HPCurrent ?? 0, target?.HPMax ?? 1, ColorOf(full), ColorOf(empty), BarRounding.DownToOne);
        }

        /// <summary>How far the target's cast is. Only players and monsters cast.</summary>
        protected static BarValue Cast(ActorItem? target, ColorMapping full, ColorMapping empty)
        {
            double progress = target?.Type is Actor.Type.PC or Actor.Type.Monster ? target.CastingPercentage : 0;
            return new BarValue(progress, 1, ColorOf(full), ColorOf(empty), BarRounding.Nearest);
        }
    }

    public sealed class TargetHPProcessor : TargetBar
    {
        protected override BarValue? Read(GameFrame game, PaletteColorModel palette) => game.Targets is { } targets
            ? Hp(targets.CurrentTarget, palette.TargetHpClaimed, palette.TargetHpFriendly, palette.TargetHpIdle, palette.TargetHpEmpty)
            : null;
    }

    public sealed class FocusTargetHPProcessor : TargetBar
    {
        protected override BarValue? Read(GameFrame game, PaletteColorModel palette) => game.Targets is { } targets
            ? Hp(targets.FocusTarget, palette.FocusTargetHpClaimed, palette.FocusTargetHpFriendly, palette.FocusTargetHpIdle, palette.FocusTargetHpEmpty)
            : null;
    }

    public sealed class TargetCastbarProcessor : TargetBar
    {
        protected override BarValue? Read(GameFrame game, PaletteColorModel palette) =>
            game.Targets is { } targets ? Cast(targets.CurrentTarget, palette.TargetCastbar, palette.TargetCastbarEmpty) : null;
    }

    public sealed class FocusTargetCastbarProcessor : TargetBar
    {
        protected override BarValue? Read(GameFrame game, PaletteColorModel palette) =>
            game.Targets is { } targets ? Cast(targets.FocusTarget, palette.FocusTargetCastbar, palette.FocusTargetCastbarEmpty) : null;
    }
}
