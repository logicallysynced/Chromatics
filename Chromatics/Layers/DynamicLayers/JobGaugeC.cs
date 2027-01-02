#nullable enable

using Chromatics.Models;
using Sharlayan.Core;
using Sharlayan.Core.Enums;
using Sharlayan.Core.JobResources.Enums;
using System;
using System.Linq;

namespace Chromatics.Layers
{
    public sealed class JobGaugeCProcessor : JobGaugeProcessor
    {
        protected override BarValue? ReadGauge(ActorItem player, JobResourcesContainer gauges, PaletteColorModel palette)
        {
            switch (player.Job)
            {
                case Actor.Job.MNK:
                    bool lunar = gauges.Monk.Nadi.HasFlag(NadiFlags.Lunar), solar = gauges.Monk.Nadi.HasFlag(NadiFlags.Solar);
                    return Gauge((lunar ? 1 : 0) + (solar ? 1 : 0), 2, solar ? palette.JobMNKNadiSolar : palette.JobMNKNadiLunar, palette.JobMNKNegative);

                case Actor.Job.DRG:
                    return Gauge(gauges.Dragoon.FirstmindsFocusCount, 2, palette.JobDRGFirstminds, palette.JobDRGNegative);

                case Actor.Job.DRK:
                    return Gauge(gauges.DarkKnight.ShadowTimer, 22, palette.JobDRKLivingShadow, palette.JobDRKNegative);

                case Actor.Job.GNB:
                    // Steps 1 and 2 belong to Gnashing Fang, 3 and 4 to Reign of Beasts.
                    int step = gauges.GunBreaker.ComboStep switch { 1 or 3 => 1, 2 or 4 => 2, _ => 0 };
                    return Gauge(step, 2, palette.JobGNBBloodfestTimer, palette.JobGNBNegative);

                case Actor.Job.AST:
                    var cards = gauges.Astrologian;
                    bool holdsCards = cards.CurrentArcana != AstrologianCard.None || cards.DrawnCards.Any(card => card != AstrologianCard.None);
                    return Switch(holdsCards, cards.DrawType == AstrologianDraw.Umbral ? palette.JobASTUmbralDraw : palette.JobASTAstralDraw, palette.JobASTNegative);

                case Actor.Job.RDM:
                    return Gauge(gauges.RedMage.ManaStacks, 3, palette.JobRDMManaStacks, palette.JobRDMNegative);

                case Actor.Job.SAM:
                    return Switch(gauges.Samurai.Kaeshi != KaeshiAction.None, palette.JobSAMKaeshiReady, palette.JobSAMNegative);

                case Actor.Job.VPR:
                    return gauges.Viper.Timer <= TimeSpan.Zero && gauges.Viper.SerpentCombo != SerpentCombo.None
                        ? Switch(true, palette.JobVPRSerpentCombo, palette.JobVPRNegative)
                        : Gauge(gauges.Viper.Timer, 30, palette.JobVPRReawakened, palette.JobVPRNegative);

                case Actor.Job.PLD:
                    return Gauge(gauges.Paladin.ConfiteorComboStep, 3, palette.JobPLDConfiteorStep, palette.JobPLDNegative);

                case Actor.Job.BST:
                    return Gauge(gauges.Beastmaster.NaturalInstinct, 3, palette.JobBSTInstinct, palette.JobBSTNegative);

                default:
                    return null;
            }
        }
    }
}
