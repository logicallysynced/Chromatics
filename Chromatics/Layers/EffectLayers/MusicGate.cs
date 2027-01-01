using System;
using System.Collections.Generic;

namespace Chromatics.Layers
{
    // Decides when the music of a fight has started. The game gives the id of a
    // track a little before it is heard, and much earlier when a cutscene plays.
    // Each zone and track is timed once, until Reset.
    public sealed class MusicGate
    {
        // From the first sight of the track until it is heard, without a cutscene.
        private const double SettleSeconds = 1.25;

        // A loading screen also counts as a cutscene for a moment.
        private const double RealCutsceneSeconds = 4;

        private readonly Dictionary<(string Zone, uint BgmId), DateTime> _readyAt = new();
        private readonly Dictionary<(string Zone, uint BgmId), DateTime> _cutsceneStart = new();
        private readonly HashSet<(string Zone, uint BgmId)> _hadCutscene = new();
        private readonly HashSet<(string Zone, uint BgmId)> _startedAfterCutscene = new();

        public bool IsReady(string zone, uint bgmId, DateTime now)
        {
            if (!_readyAt.TryGetValue((zone, bgmId), out var readyAt))
                _readyAt[(zone, bgmId)] = readyAt = now.AddSeconds(SettleSeconds);
            return now >= readyAt;
        }

        // For fights that open with a cutscene. The music starts when the cutscene
        // ends, or inside it if the game plays the track there.
        public bool IsReady(string zone, uint bgmId, DateTime now, bool inCutscene, uint cutsceneBgmId, bool trustCutscene = false)
        {
            var key = (zone, bgmId);

            if (inCutscene)
            {
                _readyAt.Remove(key);
                if (!_cutsceneStart.TryGetValue(key, out var start)) _cutsceneStart[key] = start = now;
                if (trustCutscene || (now - start).TotalSeconds >= RealCutsceneSeconds) _hadCutscene.Add(key);
                return _hadCutscene.Contains(key) && cutsceneBgmId == bgmId;
            }

            // Only the first cutscene hands over to the music. After a later one the
            // track has to settle again.
            if (!_hadCutscene.Contains(key)) _cutsceneStart.Remove(key);
            else if (_startedAfterCutscene.Add(key)) _readyAt[key] = now;
            return IsReady(zone, bgmId, now);
        }

        public bool HadCutscene(string zone, uint bgmId) => _hadCutscene.Contains((zone, bgmId));

        public void Reset()
        {
            _readyAt.Clear();
            _cutsceneStart.Clear();
            _hadCutscene.Clear();
            _startedAfterCutscene.Clear();
        }
    }
}
