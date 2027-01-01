#nullable enable

using System;

namespace Chromatics.Layers
{
    /// <summary>What the game says this tick, as far as raid effects care.</summary>
    public readonly record struct RaidMoment(
        string Zone, bool InInstance, uint BgmId, bool InCutscene, uint CutsceneBgmId, DateTime Now);

    public enum RaidSceneKind { None, Black, RedFlash, Effect }

    /// <summary>What every background shows this tick. Two equal scenes are one run of an effect.</summary>
    public readonly record struct RaidScene(RaidSceneKind Kind, RaidEffect? Effect = null, uint BgmId = 0, string? Zone = null);

    /// <summary>
    /// Picks the raid scene for the moment. Ask once each tick and show every device
    /// the answer, because asking moves the fight on.
    /// </summary>
    public sealed class RaidDirector
    {
        // Seconds from the start of Arcadia's first track to its red flash. The
        // track starts later in the recording when it follows a cutscene.
        private const double ArcadiaFlashSeconds = 11;
        private const double ArcadiaFlashAfterCutsceneSeconds = 9.5;
        private const double ArcadiaFlashLengthSeconds = 0.4;

        private static readonly RaidScene Nothing = new(RaidSceneKind.None);
        private static readonly RaidScene Black = new(RaidSceneKind.Black);
        private static readonly RaidScene RedFlash = new(RaidSceneKind.RedFlash);

        private readonly MusicGate _gate = new();
        private DateTime? _arcadiaStart;
        private DateTime? _arcadiaFlashEnd;
        private double _arcadiaFlashAt;
        private RaidScene _last;

        /// <param name="trustCutscene">Skips the wait that tells a cutscene from a loading screen.</param>
        public RaidScene Direct(RaidMoment moment, bool trustCutscene = false) => _last = Choose(moment, trustCutscene);

        private RaidScene Choose(RaidMoment moment, bool trustCutscene)
        {
            RaidEffectState.UpdateState(moment.InInstance, moment.BgmId, moment.Zone);

            if (moment.Zone != EffectCatalog.ArcadiaZone) ResetArcadia();

            if (RaidEffectState.dutyComplete || string.IsNullOrEmpty(moment.Zone) || moment.Zone == "???")
            {
                ResetArcadia();
                return Nothing;
            }

            // The zone name outlives the instance by a moment on the way out.
            if (!moment.InInstance)
            {
                _gate.Reset();
                ResetArcadia();
                return Nothing;
            }

            if (IsHolding(moment)) return Black;

            if (EffectCatalog.RaidFor(moment.Zone, moment.BgmId) is not { } effect) return Nothing;
            if (moment.Zone == EffectCatalog.ArcadiaZone) return DirectArcadia(moment, effect, trustCutscene);
            if (effect.FollowsMusic && !_gate.IsReady(moment.Zone, moment.BgmId, moment.Now)) return Black;
            return Play(effect, moment);
        }

        private static RaidScene Play(RaidEffect effect, RaidMoment moment)
        {
            RaidEffectState.raidEffectsRunning = true;
            if (!effect.FollowsMusic) return new(RaidSceneKind.Effect, effect, Zone: moment.Zone);

            RaidEffectState.currentRaidBgmId = moment.BgmId;
            return new(RaidSceneKind.Effect, effect, moment.BgmId, moment.Zone);
        }

        // Every instance stays black until its music starts, and so does a fight
        // whose music stops between phases. Effects then start on the beat.
        private static bool IsHolding(RaidMoment moment)
        {
            bool hasMusic = moment.BgmId != 0 && moment.BgmId != RaidEffectState.SilenceBgmId;

            if (RaidEffectState.delayedStartUntil == DateTime.MinValue && !hasMusic)
            {
                if (!RaidEffectState.raidEffectsRunning)
                {
                    RaidEffectState.delayedStartUntil = DateTime.MaxValue;
                    RaidEffectState.pendingDelaySec = RaidEffectState.GetInstanceStartDelay(moment.Zone);
                }
                else if (RaidEffectState.lastSeenBgmId != 0)
                {
                    RaidEffectState.delayedStartUntil = DateTime.MaxValue;
                    RaidEffectState.pendingDelaySec = RaidEffectState.GetInstanceTransitionDelay(moment.Zone);
                    RaidEffectState.raidEffectsRunning = false;
                }
            }

            if (RaidEffectState.delayedStartUntil == DateTime.MaxValue && hasMusic)
                RaidEffectState.delayedStartUntil = moment.Now.AddSeconds(RaidEffectState.pendingDelaySec);

            if (moment.Now < RaidEffectState.delayedStartUntil) return true;

            RaidEffectState.delayedStartUntil = DateTime.MinValue;
            RaidEffectState.pendingDelaySec = 0;
            return false;
        }

        // Phase 1 has an intro, a red flash on a cue in the music, and a second effect.
        private RaidScene DirectArcadia(RaidMoment moment, RaidEffect effect, bool trustCutscene)
        {
            if (moment.BgmId == EffectCatalog.ArcadiaPhase2Bgm)
            {
                ResetArcadia();
                return Play(effect, moment);
            }

            // Other music plays before the pull, and the intro must start with the right track.
            if (moment.BgmId != EffectCatalog.ArcadiaPhase1Bgm) return Black;

            bool isPlaying = _last.Kind == RaidSceneKind.RedFlash || (_last.Kind == RaidSceneKind.Effect && _last.Zone == moment.Zone && _last.BgmId == moment.BgmId);
            if (!isPlaying && !_gate.IsReady(moment.Zone, moment.BgmId, moment.Now, moment.InCutscene, moment.CutsceneBgmId, trustCutscene))
                return Black;

            if (_arcadiaStart is not { } start)
            {
                _arcadiaStart = start = moment.Now;
                _arcadiaFlashAt = _gate.HadCutscene(moment.Zone, moment.BgmId) && !moment.InCutscene
                    ? ArcadiaFlashAfterCutsceneSeconds
                    : ArcadiaFlashSeconds;
            }

            double elapsed = (moment.Now - start).TotalSeconds;
            if (elapsed < _arcadiaFlashAt) return Play(EffectCatalog.ArcadiaIntro, moment);

            // A slow tick must not swallow the flash. Coming back from other music
            // after the cue has passed must not play it late.
            _arcadiaFlashEnd ??= _last.Effect == EffectCatalog.ArcadiaIntro
                ? moment.Now.AddSeconds(ArcadiaFlashLengthSeconds)
                : start.AddSeconds(_arcadiaFlashAt + ArcadiaFlashLengthSeconds);
            if (moment.Now < _arcadiaFlashEnd) return RedFlash;
            return Play(EffectCatalog.ArcadiaAfterFlash, moment);
        }

        private void ResetArcadia()
        {
            _arcadiaStart = null;
            _arcadiaFlashEnd = null;
        }
    }
}
