#nullable enable

using Chromatics.Models;
using Sharlayan.Core;
using Sharlayan.Core.Enums;
using Sharlayan.Core.JobResources;
using Sharlayan.Core.JobResources.Enums;
using System;

namespace Chromatics.Layers
{
    public sealed class JobGaugeAProcessor : JobGaugeProcessor
    {
        protected override BarValue? ReadGauge(ActorItem player, JobResourcesContainer gauges, PaletteColorModel palette)
        {
            switch (player.Job)
            {
                case Actor.Job.MNK or Actor.Job.PGL:
                    return Gauge(gauges.Monk.Chakra, 5, palette.JobMNKChakra, palette.JobMNKNegative);

                case Actor.Job.WAR:
                    int beast = gauges.Warrior.BeastGauge;
                    return Gauge(beast, 100, beast >= 100 ? palette.JobWARBeastGaugeMax : palette.JobWARBeastGauge, palette.JobWARNegative);

                case Actor.Job.DRG:
                    return Gauge(gauges.Dragoon.Timer, 20, palette.JobDRGBloodDragon, palette.JobDRGNegative);

                case Actor.Job.BRD:
                    return Gauge(gauges.Bard.Timer, 45, SongColor(gauges.Bard, palette), palette.JobBRDNegative);

                case Actor.Job.PLD:
                    return Gauge(gauges.Paladin.OathGauge, 100, HasStatus(player, "Iron Will") ? palette.JobPLDIronWill : palette.JobPLDOathGauge, palette.JobPLDNegative);

                case Actor.Job.WHM:
                    return Gauge(gauges.WhiteMage.Timer, 20, palette.JobWHMFlowerCharge, palette.JobWHMNegative);

                case Actor.Job.BLM or Actor.Job.THM:
                    var mage = gauges.BlackMage;
                    var element = mage.ParadoxActive ? palette.JobBLMParadox
                        : mage.AstralStacks > 0 ? palette.JobBLMAstralFire
                        : mage.UmbralStacks > 0 ? palette.JobBLMUmbralIce
                        : palette.JobBLMNegative;
                    return Gauge(mage.Timer, 30, element, palette.JobBLMNegative);

                case Actor.Job.SMN or Actor.Job.ACN:
                    // The low two bits name the primal. The rest counts what is left of it.
                    var primal = (gauges.Summoner.Attunement & 3) switch
                    {
                        1 => palette.JobSMNIfrit,
                        2 => palette.JobSMNTitan,
                        3 => palette.JobSMNGaruda,
                        _ => palette.JobSMNNegative,
                    };
                    return Gauge(gauges.Summoner.AttunementTimer, 30, primal, palette.JobSMNNegative);

                case Actor.Job.SCH:
                    var fairy = HasStatus(player, "Summon Seraph") ? palette.JobSCHSeraph
                        : gauges.Scholar.DismissedFairy ? palette.JobSCHDismissedFairy
                        : palette.JobSCHFaerieGauge;
                    return Gauge(gauges.Scholar.FaerieGauge, 100, fairy, palette.JobSCHNegative);

                case Actor.Job.NIN:
                    return Gauge(gauges.Ninja.Kazematoi, 5, palette.JobNINHuton, palette.JobNINNegative);

                case Actor.Job.MCH:
                    bool overheated = gauges.Machinist.TimerActive && gauges.Machinist.OverheatTimer > TimeSpan.Zero;
                    return Gauge(gauges.Machinist.Heat, 100, overheated ? palette.JobMCHOverheat : palette.JobMCHHeatGauge, palette.JobMCHNegative);

                case Actor.Job.DRK:
                    return Gauge(gauges.DarkKnight.BlackBlood, 100, HasStatus(player, "Grit") ? palette.JobDRKGrit : palette.JobDRKBloodGauge, palette.JobDRKNegative);

                case Actor.Job.AST:
                    return CardGauge(gauges.Astrologian.CurrentArcana, palette);

                case Actor.Job.SAM:
                    return Gauge(gauges.Samurai.Kenki, 100, palette.JobSAMKenki, palette.JobSAMNegative);

                case Actor.Job.RDM:
                    return Gauge(gauges.RedMage.WhiteMana, 100, palette.JobRDMWhiteMana, palette.JobRDMNegative);

                case Actor.Job.GNB:
                    return Switch(true, HasStatus(player, "Royal Guard") ? palette.JobGNBRoyalGuard : palette.JobGNBNegative, palette.JobGNBNegative);

                case Actor.Job.DNC:
                    return Gauge(gauges.Dancer.FourFoldFeathers, 4, palette.JobDNCFeathers, palette.JobDNCNegative);

                case Actor.Job.RPR:
                    return Gauge(gauges.Reaper.Soul, 100, palette.JobRPRSouls, palette.JobRPRNegative);

                case Actor.Job.SGE:
                    // The timer stops while all three stacks are there.
                    return gauges.Sage.Addersgall >= 3
                        ? Switch(true, palette.JobSGEAddersgallStacks, palette.JobSGENegative)
                        : Gauge(gauges.Sage.AddersgallTimer, 20, palette.JobSGEAddersgallRecharge, palette.JobSGENegative);

                case Actor.Job.VPR:
                    return Gauge(gauges.Viper.RattlingCoilStacks, 3, palette.JobVPRVipersight, palette.JobVPRNegative);

                case Actor.Job.PCT:
                    return Gauge(gauges.Pictomancer.PalleteGauge, 100, palette.JobPCTPalette, palette.JobPCTNegative);

                case Actor.Job.BST:
                    return Gauge(gauges.Beastmaster.TPGauge, 100, palette.JobBSTTacticalPoints, palette.JobBSTNegative);

                default:
                    return null;
            }
        }

        private static ColorMapping SongColor(BardResources bard, PaletteColorModel palette) => bard.ActiveSong switch
        {
            SongFlags.WanderersMinuet => bard.Repertoire >= 3 ? palette.JobBRDRepertoire : palette.JobBRDMinuet,
            SongFlags.MagesBallad => palette.JobBRDBallad,
            SongFlags.ArmysPaeon => palette.JobBRDArmys,
            _ => palette.JobBRDNegative,
        };

        /// <summary>A card on all keys, in its own colour.</summary>
        internal static BarValue CardGauge(AstrologianCard card, PaletteColorModel palette)
        {
            var color = card switch
            {
                AstrologianCard.Balance => palette.JobASTBalance,
                AstrologianCard.Bole => palette.JobASTBole,
                AstrologianCard.Arrow => palette.JobASTArrow,
                AstrologianCard.Spear => palette.JobASTSpear,
                AstrologianCard.Ewer => palette.JobASTEwer,
                AstrologianCard.Spire => palette.JobASTSpire,
                AstrologianCard.Lord => palette.JobASTLord,
                AstrologianCard.Lady => palette.JobASTLady,
                _ => palette.JobASTNegative,
            };
            return Switch(true, color, palette.JobASTNegative);
        }
    }
}
