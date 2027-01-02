#nullable enable

using Chromatics.Core;
using Chromatics.Models;
using Sharlayan.Core;
using Sharlayan.Core.Enums;

namespace Chromatics.Layers
{
    public sealed class ExperienceTrackerProcessor : BarProcessor
    {
        private const int LevelCap = 100;

        protected override BarValue? Read(GameFrame game, PaletteColorModel palette)
        {
            if (game.Player is not { } player || game.PlayerInfo is not { } info) return null;

            // A duty can lower the level of the player, but not the level of the job.
            var (level, experience) = Progress(info, player.Job);
            if (level == 0) level = player.Level;

            int needed = 1;
            if (level >= LevelCap) experience = 0;
            else if (game.ExpTable is not { } table || !table.TryGetValue(level, out needed)) return null;

            return new BarValue(experience, needed, ColorOf(palette.ExpFull), ColorOf(palette.ExpEmpty), BarRounding.Down);
        }

        // A class and the job it turns into share one level.
        private static (int Level, int Experience) Progress(PlayerInfo info, Actor.Job job) => job switch
        {
            Actor.Job.GLD or Actor.Job.PLD => (info.GLD, info.GLD_CurrentEXP),
            Actor.Job.PGL or Actor.Job.MNK => (info.PGL, info.PGL_CurrentEXP),
            Actor.Job.MRD or Actor.Job.WAR => (info.MRD, info.MRD_CurrentEXP),
            Actor.Job.LNC or Actor.Job.DRG => (info.LNC, info.LNC_CurrentEXP),
            Actor.Job.ARC or Actor.Job.BRD => (info.ARC, info.ARC_CurrentEXP),
            Actor.Job.CNJ or Actor.Job.WHM => (info.CNJ, info.CNJ_CurrentEXP),
            Actor.Job.THM or Actor.Job.BLM => (info.THM, info.THM_CurrentEXP),
            Actor.Job.CPT => (info.CPT, info.CPT_CurrentEXP),
            Actor.Job.BSM => (info.BSM, info.BSM_CurrentEXP),
            Actor.Job.ARM => (info.ARM, info.ARM_CurrentEXP),
            Actor.Job.GSM => (info.GSM, info.GSM_CurrentEXP),
            Actor.Job.LTW => (info.LTW, info.LTW_CurrentEXP),
            Actor.Job.WVR => (info.WVR, info.WVR_CurrentEXP),
            Actor.Job.ALC => (info.ALC, info.ALC_CurrentEXP),
            Actor.Job.CUL => (info.CUL, info.CUL_CurrentEXP),
            Actor.Job.MIN => (info.MIN, info.MIN_CurrentEXP),
            Actor.Job.BTN => (info.BTN, info.BTN_CurrentEXP),
            Actor.Job.FSH => (info.FSH, info.FSH_CurrentEXP),
            Actor.Job.ACN or Actor.Job.SMN or Actor.Job.SCH => (info.ACN, info.ACN_CurrentEXP),
            Actor.Job.ROG or Actor.Job.NIN => (info.ROG, info.ROG_CurrentEXP),
            Actor.Job.MCH => (info.MCH, info.MCH_CurrentEXP),
            Actor.Job.DRK => (info.DRK, info.DRK_CurrentEXP),
            Actor.Job.AST => (info.AST, info.AST_CurrentEXP),
            Actor.Job.SAM => (info.SAM, info.SAM_CurrentEXP),
            Actor.Job.RDM => (info.RDM, info.RDM_CurrentEXP),
            Actor.Job.BLU => (info.BLU, info.BLU_CurrentEXP),
            Actor.Job.GNB => (info.GNB, info.GNB_CurrentEXP),
            Actor.Job.DNC => (info.DNC, info.DNC_CurrentEXP),
            Actor.Job.RPR => (info.RPR, info.RPR_CurrentEXP),
            Actor.Job.SGE => (info.SGE, info.SGE_CurrentEXP),
            Actor.Job.VPR => (info.VPR, info.VPR_CurrentEXP),
            Actor.Job.PCT => (info.PCT, info.PCT_CurrentEXP),
            Actor.Job.BST => (info.BST, info.BST_CurrentEXP),
            _ => (0, 0),
        };
    }
}
