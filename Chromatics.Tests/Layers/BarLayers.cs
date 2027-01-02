using Chromatics.Enums;
using Sharlayan.Core;
using Sharlayan.Core.Enums;

namespace Chromatics.Tests.Layers;

/// <summary>The layers that show one value as a bar.</summary>
public enum Bar
{
    Hp, Mp, Cp, Gp, TargetHp, FocusTargetHp, Castbar, TargetCastbar, FocusTargetCastbar, Experience, Enmity,
}

/// <summary>Gives each bar layer a value through the game, and names the colours it should use.</summary>
internal static class BarLayers
{
    public const uint TargetId = 20, FocusId = 30;

    public static readonly Bar[] All = Enum.GetValues<Bar>();

    /// <summary>The bars whose value is a count with a maximum of its own, which the game can report as zero.</summary>
    public static readonly Bar[] Counted = [Bar.Hp, Bar.Mp, Bar.Cp, Bar.Gp, Bar.TargetHp, Bar.FocusTargetHp];

    public static DynamicLayerType TypeOf(Bar bar) => bar switch
    {
        Bar.Hp => DynamicLayerType.HPTracker,
        Bar.Mp or Bar.Cp or Bar.Gp => DynamicLayerType.MPTracker,
        Bar.TargetHp => DynamicLayerType.TargetHP,
        Bar.FocusTargetHp => DynamicLayerType.FocusTargetHP,
        Bar.Castbar => DynamicLayerType.Castbar,
        Bar.TargetCastbar => DynamicLayerType.TargetCastbar,
        Bar.FocusTargetCastbar => DynamicLayerType.FocusTargetCastbar,
        Bar.Experience => DynamicLayerType.ExperienceTracker,
        _ => DynamicLayerType.EnmityTracker,
    };

    /// <summary>The value that fills the bar, in the unit the game counts it in.</summary>
    public static int FullOf(Bar bar) => bar switch
    {
        Bar.Hp or Bar.TargetHp or Bar.FocusTargetHp => 100_000,
        Bar.Mp => 10_000,
        Bar.Cp or Bar.Gp => 600,
        Bar.Experience => 50_000,
        Bar.Enmity => 100,
        _ => 1000,
    };

    public static string EmptyOf(Bar bar) => bar switch
    {
        Bar.Hp => "HpEmpty",
        Bar.Mp => "MpEmpty",
        Bar.Cp => "CpEmpty",
        Bar.Gp => "GpEmpty",
        Bar.TargetHp => "TargetHpEmpty",
        Bar.FocusTargetHp => "FocusTargetHpEmpty",
        Bar.Castbar => "CastChargeEmpty",
        Bar.TargetCastbar => "TargetCastbarEmpty",
        Bar.FocusTargetCastbar => "FocusTargetCastbarEmpty",
        Bar.Experience => "ExpEmpty",
        _ => "NoEmnity",
    };

    /// <summary>The colour of the lit keys at this value. HP and enmity change colour with the value.</summary>
    public static string FullOf(Bar bar, long value, long max) => bar switch
    {
        Bar.Hp => max > 0 && value * 100.0 / max < 20 ? "HpCritical" : "HpFull",
        Bar.Mp => "MpFull",
        Bar.Cp => "CpFull",
        Bar.Gp => "GpFull",
        Bar.TargetHp => "TargetHpClaimed",
        Bar.FocusTargetHp => "FocusTargetHpClaimed",
        Bar.Castbar => "CastChargeFull",
        Bar.TargetCastbar => "TargetCastbar",
        Bar.FocusTargetCastbar => "FocusTargetCastbar",
        Bar.Experience => "ExpFull",
        _ => value >= 100 ? "EmnityRed" : value >= 80 ? "EmnityOrange" : value >= 50 ? "EmnityYellow" : "EmnityGreen",
    };

    /// <summary>Puts a value and its maximum into the game. Bars without a maximum of their own get the fraction.</summary>
    public static void Set(FakeGame game, Bar bar, int value, int max)
    {
        var me = game.Me;
        double part = max > 0 ? (double)value / max : 0;
        switch (bar)
        {
            case Bar.Hp:
                (me.HPCurrent, me.HPMax) = (value, max);
                break;
            case Bar.Mp:
                (me.Job, me.MPCurrent, me.MPMax) = (Actor.Job.WHM, value, max);
                break;
            case Bar.Cp:
                (me.Job, me.CPCurrent, me.CPMax) = (Actor.Job.CPT, (short)value, (short)max);
                break;
            case Bar.Gp:
                (me.Job, me.GPCurrent, me.GPMax) = (Actor.Job.MIN, (short)value, (short)max);
                break;
            case Bar.TargetHp:
                game.Targets!.CurrentTarget = FakeGame.Mob(TargetId, value, max);
                break;
            case Bar.FocusTargetHp:
                game.Targets!.FocusTarget = FakeGame.Mob(FocusId, value, max);
                break;
            case Bar.Castbar:
                game.Cast(part);
                break;
            case Bar.TargetCastbar:
                game.Targets!.CurrentTarget = FakeGame.Mob(TargetId, 50, 100, cast: part);
                break;
            case Bar.FocusTargetCastbar:
                game.Targets!.FocusTarget = FakeGame.Mob(FocusId, 50, 100, cast: part);
                break;
            case Bar.Experience:
                // Level 50 takes 50,000 in the table of the fake game.
                (me.Job, me.Level) = (Actor.Job.WAR, 50);
                game.Info.MRD_CurrentEXP = (int)Math.Round(part * 50_000);
                break;
            case Bar.Enmity:
                game.Targets!.CurrentTarget = FakeGame.Mob(TargetId, 50, 100);
                game.Targets.EnmityItems.Clear();
                game.Targets.EnmityItems.Add(new EnmityItem { ID = me.ID, Enmity = (uint)Math.Round(Math.Min(1, part) * 100) });
                break;
        }
    }
}
