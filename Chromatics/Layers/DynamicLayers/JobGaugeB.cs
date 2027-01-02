#nullable enable

using Chromatics.Models;
using Sharlayan.Core;
using Sharlayan.Core.Enums;
using Sharlayan.Core.JobResources;
using Sharlayan.Core.JobResources.Enums;
using System;
using System.Linq;

namespace Chromatics.Layers
{
    public sealed class JobGaugeBProcessor : JobGaugeProcessor
    {
        protected override BarValue? ReadGauge(ActorItem player, JobResourcesContainer gauges, PaletteColorModel palette)
        {
            switch (player.Job)
            {
                case Actor.Job.MNK or Actor.Job.PGL:
                    // One opo-opo, one raptor and two coeurl stacks at most.
                    return Gauge(gauges.Monk.OpoOpoStacks + gauges.Monk.RaptorStacks + gauges.Monk.CoeurlStacks, 4, palette.JobMNKBeastChakra, palette.JobMNKNegative);

                case Actor.Job.WAR:
                    return Switch(true, HasStatus(player, "Defiance") ? palette.JobWARDefiance : palette.JobWARNonDefiance, palette.JobWARNegative);

                case Actor.Job.DRG:
                    return Gauge(gauges.Dragoon.FirstmindsFocusCount, 2, palette.JobDRGFirstminds, palette.JobDRGNegative);

                case Actor.Job.BRD:
                    int voice = gauges.Bard.SoulVoice;
                    return Gauge(voice, 100, voice >= 80 ? palette.JobBRDSoulVoiceThreshold : palette.JobBRDSoulVoice, palette.JobBRDNegative);

                case Actor.Job.PLD:
                    return Gauge(gauges.Paladin.ConfiteorComboTimer, 30, palette.JobPLDConfiteorTimer, palette.JobPLDNegative);

                case Actor.Job.WHM:
                    return Gauge(gauges.WhiteMage.Lily, 3, gauges.WhiteMage.BloodLily >= 3 ? palette.JobWHMBloodLily : palette.JobWHMFlowerPetal, palette.JobWHMNegative);

                case Actor.Job.BLM or Actor.Job.THM:
                    return Gauge(gauges.BlackMage.AstralSoulStacks, 6, palette.JobBLMAstralSoul, palette.JobBLMNegative);

                case Actor.Job.SMN or Actor.Job.ACN:
                    // The game counts the time of a primal here too, and gauge A shows that.
                    var left = gauges.Summoner.AttunementTimer > TimeSpan.Zero ? TimeSpan.Zero : gauges.Summoner.SummonTimer;
                    return Gauge(left, 15, SummonColor(player.Level, gauges.Summoner.Aether, palette), palette.JobSMNNegative);

                case Actor.Job.SCH:
                    return Gauge(gauges.Scholar.Aetherflow, 3, palette.JobSCHAetherflow, palette.JobSCHNegative);

                case Actor.Job.NIN:
                    return Gauge(gauges.Ninja.NinkiGauge, 100, palette.JobNINNinkiGauge, palette.JobNINNegative);

                case Actor.Job.MCH:
                    return Gauge(gauges.Machinist.Battery, 100, palette.JobMCHBatteryGauge, palette.JobMCHNegative);

                case Actor.Job.DRK:
                    return Gauge(gauges.DarkKnight.Timer, 60, palette.JobDRKDarkside, palette.JobDRKNegative);

                case Actor.Job.AST:
                    return JobGaugeAProcessor.CardGauge(gauges.Astrologian.DrawnCards.FirstOrDefault(), palette);

                case Actor.Job.SAM:
                    return Gauge(gauges.Samurai.Meditation, 3, palette.JobSAMMeditation, palette.JobSAMNegative);

                case Actor.Job.RDM:
                    return Gauge(gauges.RedMage.BlackMana, 100, palette.JobRDMBlackMana, palette.JobRDMNegative);

                case Actor.Job.GNB:
                    return Gauge(gauges.GunBreaker.Cartridge, 3, palette.JobGNBCartridge, palette.JobGNBNegative);

                case Actor.Job.DNC:
                    return Gauge(gauges.Dancer.Esprit, 100, palette.JobDNCEspirit, palette.JobDNCNegative);

                case Actor.Job.RPR:
                    return Gauge(gauges.Reaper.Shroud, 100, palette.JobRPRShrouds, palette.JobRPRNegative);

                case Actor.Job.SGE:
                    return Gauge(gauges.Sage.Addersting, 3, palette.JobSGEAdderstingStacks, palette.JobSGENegative);

                case Actor.Job.VPR:
                    return Gauge(gauges.Viper.SerpentOffering, 100, palette.JobVPRSerpentOffering, palette.JobVPRNegative);

                case Actor.Job.PCT:
                    var motif = MotifColor(gauges.Pictomancer.CanvasFlags, palette);
                    return Switch(motif != null, motif ?? palette.JobPCTNegative, palette.JobPCTNegative);

                case Actor.Job.BST:
                    return Gauge(gauges.Beastmaster.PetTPGauge, 100, palette.JobBSTPetTacticalPoints, palette.JobBSTNegative);

                default:
                    return null;
            }
        }

        private static ColorMapping SummonColor(int level, AetherFlags aether, PaletteColorModel palette) => level switch
        {
            < 58 => palette.JobSMNCarbuncleTimer,
            < 70 => palette.JobSMNDreadwyrmTimer,
            // These two bits name the next great summon. Sharlayan's own names for them are off.
            _ => ((int)aether & 12) == 4 ? palette.JobSMNPhoenixTimer : palette.JobSMNBahamutTimer,
        };

        // Several motifs can be painted at once.
        private static ColorMapping? MotifColor(CanvasFlags canvas, PaletteColorModel palette) =>
            canvas.HasFlag(CanvasFlags.Landscape) ? palette.JobPCTLandscape
            : canvas.HasFlag(CanvasFlags.Maw) ? palette.JobPCTMaw
            : canvas.HasFlag(CanvasFlags.Weapon) ? palette.JobPCTWeapon
            : canvas.HasFlag(CanvasFlags.Claw) ? palette.JobPCTClaw
            : canvas.HasFlag(CanvasFlags.Wing) ? palette.JobPCTWing
            : null;
    }
}
