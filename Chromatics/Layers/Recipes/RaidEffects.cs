#nullable enable

using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using System.Collections.Generic;

namespace Chromatics.Layers
{
    public static partial class EffectCatalog
    {
        public const string ArcadiaZone = "Arcadia";
        public const uint ArcadiaPhase1Bgm = 20241;
        public const uint ArcadiaPhase2Bgm = 20242;

        public static RaidEffect ArcadiaIntro { get; } = new("Arcadia P1, before the flash", [ArcadiaZone],
            _ => new(Rgb.Of(0, 0, 0), [Rgb.Of(255, 255, 255)]),
            new(c => new BPMStarfieldDecorator(c.Group, 6, 360, 2000, c.Highlights, c.Surface, 1, false, c.Base)))
        {
            FollowsMusic = true,
            KeyColor = p => p.RaidEffectM12KeyHighlight,
        };

        public static RaidEffect ArcadiaAfterFlash { get; } = new("Arcadia P1, after the flash", [ArcadiaZone],
            _ => new(Rgb.Of(1, 40, 5), [Rgb.Of(255, 220, 180), Rgb.Of(0, 255, 43)]),
            new(c => new BPMThunderstrikeEffect(c.Group, 360, 4, 0.6, c.Highlights, c.Surface, c.Base)))
        {
            BgmId = ArcadiaPhase1Bgm,
            FollowsMusic = true,
            KeyColor = p => p.RaidEffectM12KeyHighlight,
        };

        public static IReadOnlyList<RaidEffect> Raid { get; } =
        [
            new("Summit of Everkeep (Zoraal Ja)", ["Summit of Everkeep"],
                p => EffectColors.From(p.RaidEffectEverkeepBase, p.RaidEffectEverkeepHighlight1, p.RaidEffectEverkeepHighlight2, p.RaidEffectEverkeepHighlight3),
                new(c => new BPMFastStarfieldDecorator(c.Group, c.Leds / 6, 198, 80, c.Highlights, c.Surface, 2, false, c.Base)))
                { KeyColor = p => p.RaidEffectEverkeepKeyHighlight },

            new("Interphos (Queen Eternal)", ["Interphos"],
                p => EffectColors.From(p.RaidEffectInterphosBase, p.RaidEffectInterphosHighlight1, p.RaidEffectInterphosHighlight2, p.RaidEffectInterphosHighlight3),
                new(c => GradientMotion.PerSecond(c.Surface, 180, true), Wheel(conical: true)))
                { KeyColor = p => p.RaidEffectInterphosKeyHighlight },

            new("Scratching Ring (Black Cat)", ["Scratching Ring"],
                p => EffectColors.From(p.RaidEffectM1Base, p.RaidEffectM1Highlight1, p.RaidEffectM1Highlight2, p.RaidEffectM1Highlight3),
                new(c => GradientMotion.PerBeat(c.Surface, 31, true), Wheel(conical: true)))
                { KeyColor = p => p.RaidEffectM1KeyHighlight },

            new("Lovely Lovering (Honey B. Lovely)", ["Lovely Lovering"],
                p => EffectColors.From(p.RaidEffectM2Base, p.RaidEffectM2Highlight1, p.RaidEffectM2Highlight2),
                new(c => new ArenaLightShowDecorator(c.Group, 20, 3, 1, c.Highlights, c.Surface, false, c.Base)))
                { KeyColor = p => p.RaidEffectM2KeyHighlight },

            new("Blasting Ring (Brute Bomber)", ["Blasting Ring"],
                p => EffectColors.From(p.RaidEffectM3Base, p.RaidEffectM3Highlight1, p.RaidEffectM3Highlight2, p.RaidEffectM3Highlight3),
                new(c => GradientMotion.PerBeat(c.Surface, 27, true), Wheel(conical: false)))
                { KeyColor = p => p.RaidEffectM3KeyHighlight },

            new("The Thundering (Wicked Thunder)", ["The Thundering"],
                p => EffectColors.From(p.RaidEffectM4Base, p.RaidEffectM4Highlight1, p.RaidEffectM4Highlight2, p.RaidEffectM4Highlight3, p.RaidEffectM4Highlight4),
                new(c => new BPMPWMDecorator(c.Group, 162, 1, c.Highlights, 0.1, 4, c.Surface, false, c.Base)))
                { KeyColor = p => p.RaidEffectM4KeyHighlight },

            new("Sphere of Naught (Cloud of Darkness)", ["Sphere of Naught"],
                p => EffectColors.From(p.RaidEffectCoDBase, p.RaidEffectCoDHighlight1, p.RaidEffectCoDHighlight2, p.RaidEffectCoDHighlight3),
                new(c => new ArenaLightShowDecorator(c.Group, 20, 3, 1, c.Highlights, c.Surface, false, c.Base)))
                { KeyColor = p => p.RaidEffectCoDKeyHighlight },

            new("Groovy Ring (Dancing Green)", ["Groovy Ring"],
                p => EffectColors.From(p.RaidEffectM5Base, p.RaidEffectM5Highlight1, p.RaidEffectM5Highlight2, p.RaidEffectM5Highlight3),
                new(c => new BPMRippleDecorator(c.Group, 60, 2, 5, c.Highlights, c.Surface, c.Base)))
                { KeyColor = p => p.RaidEffectM5KeyHighlight },

            new("Rebel Ring (Sugar Riot)", ["Rebel Ring"],
                p => EffectColors.From(p.RaidEffectM6Base, p.RaidEffectM6Highlight1, p.RaidEffectM6Highlight2, p.RaidEffectM6Highlight3, p.RaidEffectM6Highlight4),
                new(c => new BPMChaseDecorator(c.Group, 160, 5, c.Highlights, c.Surface, c.Base)))
                { KeyColor = p => p.RaidEffectM6KeyHighlight },

            new("Demolition Site (Brute Abombinator)", ["Demolition Site"],
                p => EffectColors.From(p.RaidEffectM7Base, p.RaidEffectM7Highlight1, p.RaidEffectM7Highlight2, p.RaidEffectM7Highlight3),
                new(c => new BPMRippleDecorator(c.Group, 178, 2, 2, c.Highlights, c.Surface, c.Base)))
                { KeyColor = p => p.RaidEffectM7KeyHighlight },

            new("Hunter's Ring (Howling Blade)", ["Hunter's Ring", "Hunting Ground"],
                p => EffectColors.From(p.RaidEffectM8Base, p.RaidEffectM8Highlight1, p.RaidEffectM8Highlight2, p.RaidEffectM8Highlight3),
                new(c => new BPMStarfieldDecorator(c.Group, c.Leds / 6, 272, 500, c.Highlights, c.Surface, 2, false, c.Base)))
                { FollowsMusic = true, KeyColor = p => p.RaidEffectM8KeyHighlight },

            new("Hunter's Ring, second music (Howling Blade)", ["Hunter's Ring", "Hunting Ground"],
                p => EffectColors.From(p.RaidEffectM8SBase, p.RaidEffectM8SHighlight1, p.RaidEffectM8SHighlight2, p.RaidEffectM8SHighlight3),
                new(c => new BPMCircularPulseEffect(c.Group, 164, 4, 12, 2, c.Highlights, c.Surface, c.Base)))
                { BgmId = 20150, FollowsMusic = true, KeyColor = p => p.RaidEffectM8SKeyHighlight },

            new("Ring Noir (M9)", ["Ring Noir"],
                p => EffectColors.From(p.RaidEffectM9Base, p.RaidEffectM9KeyHighlight1, p.RaidEffectM9KeyHighlight2),
                new(c => new BPMHeartbeatEffect(c.Group, 47, 2, c.Highlights, c.Surface, c.Base)))
                { KeyColor = p => p.RaidEffectM9KeyHighlight },

            new("The X-Ring (M10)", ["The X-Ring"],
                p => EffectColors.From(p.RaidEffectM10Base, p.RaidEffectM10KeyHighlight1, p.RaidEffectM10KeyHighlight2),
                new(c => new BPMCircularPulseEffect(c.Group, 180, 4, 6, 2, c.Highlights, c.Surface, c.Base)))
                { KeyColor = p => p.RaidEffectM10KeyHighlight },

            new("The Crown (M11)", ["The Crown"],
                p => EffectColors.From(p.RaidEffectM11Base, p.RaidEffectM11KeyHighlight1, p.RaidEffectM11KeyHighlight2, p.RaidEffectM11KeyHighlight3, p.RaidEffectM11KeyHighlight4),
                new(c => new BPMSpinnerEffect(c.Group, 135, 4, 180, c.Highlights, c.Surface, c.Base)))
                { KeyColor = p => p.RaidEffectM11KeyHighlight },

            ArcadiaIntro,
            ArcadiaAfterFlash,

            new("Arcadia P2", [ArcadiaZone],
                _ => new(Rgb.Of(0, 0, 0), [Rgb.Of(255, 0, 4), Rgb.Of(93, 0, 255), Rgb.Of(255, 117, 0), Rgb.Of(249, 255, 0)]),
                new(c => new BPMCircularPulseEffect(c.Group, 165, 4, 12, 1, c.Highlights, c.Surface, c.Base)))
                { BgmId = ArcadiaPhase2Bgm, FollowsMusic = true, KeyColor = p => p.RaidEffectM12SKeyHighlight },

            new("Hell on Rails", ["Hell on Rails"],
                p => EffectColors.From(p.RaidEffectHoRBase, p.RaidEffectHoRHighlight1, p.RaidEffectHoRHighlight2),
                new(c => new BPMMatrixEffect(c.Group, 110, 2, 0.5, 8, c.Highlights, c.Surface, MatrixEffect.MatrixDirection.Left, c.Base)))
                { KeyColor = p => p.RaidEffectHoRKeyHighlight },

            new("The Ageless Necropolis / The Lightless Abyss", ["The Ageless Necropolis", "The Lightless Abyss"],
                p => EffectColors.From(p.RaidEffectNecronBase, p.RaidEffectNecronHighlight1, p.RaidEffectNecronHighlight2, p.RaidEffectNecronHighlight3, p.RaidEffectNecronHighlight4),
                new(c => new BPMLaserEffect(c.Group, 160, 8, 3.5, c.Highlights, c.Surface, LaserEffect.LaserDirection.RandomDiagonal, c.Base)))
                { KeyColor = p => p.RaidEffectNecronKeyHighlight },

            new("Recollection", ["Recollection"],
                p => EffectColors.From(p.RaidEffectRecollectionBase, p.RaidEffectRecollectionHighlight1, p.RaidEffectRecollectionHighlight2, p.RaidEffectRecollectionHighlight3),
                new(c => GradientMotion.PerBeat(c.Surface, 27, EffectRandom.CoinFlip()), new(Conical: true, (0f, 1), (0.33f, 2), (0.66f, 3))))
                { KeyColor = p => p.RaidEffectRecollectionKeyHighlight },

            new("The Unmaking", ["The Unmaking"],
                p => EffectColors.From(p.RaidEffectTheUnmakingBase, p.RaidEffectTheUnmakingHighlight1, p.RaidEffectTheUnmakingHighlight2, p.RaidEffectTheUnmakingHighlight3),
                new(c => new BPMThunderstrikeEffect(c.Group, 175, 4, 0.5, c.Highlights, c.Surface, c.Base)))
                { KeyColor = p => p.RaidEffectTheUnmakingKeyHighlight },

            new("Akh Afah Amphitheatre (Shiva)", ["Akh Afah Amphitheatre"],
                p => EffectColors.From(p.RaidEffectM8Base, p.RaidEffectM8Highlight1, p.RaidEffectM8Highlight2, p.RaidEffectM8Highlight3),
                new(c => new BPMStarfieldDecorator(c.Group, c.Leds / 6, 272, 500, c.Highlights, c.Surface, 2, false, c.Base)))
                { FollowsMusic = true },

            new("Akh Afah Amphitheatre, second music (Shiva)", ["Akh Afah Amphitheatre"],
                p => EffectColors.From(p.RaidEffectM8SBase, p.RaidEffectM8SHighlight1, p.RaidEffectM8SHighlight2, p.RaidEffectM8SHighlight3),
                new(c => new BPMCircularPulseEffect(c.Group, 164, 4, 12, 2, c.Highlights, c.Surface, c.Base)))
                { BgmId = 231, FollowsMusic = true },
        ];
    }
}
