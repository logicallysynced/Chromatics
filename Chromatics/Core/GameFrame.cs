#nullable enable

using Chromatics.Layers;
using Sharlayan;
using Sharlayan.Core;
using Sharlayan.Core.Enums;
using Sharlayan.Models.ReadResults;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Core
{
    /// <summary>
    /// What the layers can ask about the game in one tick. Everything here is null
    /// or false while the game cannot be read, and a layer then keeps what it shows.
    /// </summary>
    public class GameFrame
    {
        public static readonly GameFrame Unreadable = new();

        protected GameFrame() { }

        /// <summary>Null while the game has no player, as on the title screen or during a zone change.</summary>
        public virtual ActorItem? Player => null;

        /// <summary>The game has no player now and this is the last one it had. The zone is then the old one.</summary>
        public virtual bool IsPlayerStale => false;

        public virtual PlayerInfo? PlayerInfo => null;
        public virtual TargetInfo? Targets => null;
        public virtual JobResourcesContainer? Gauges => null;

        /// <summary>The English name of the zone.</summary>
        public virtual string? Zone => null;

        /// <summary>The English name of the weather.</summary>
        public virtual string? Weather => null;

        public virtual bool IsLoggedIn => false;
        public virtual bool InInstance => false;
        public virtual bool WatchingCutscene => false;
        public virtual bool IsTeleporting => false;
        public virtual bool? BellPopped => null;
        public virtual uint CurrentBgmId => 0;

        /// <summary>The music of the first scene in the game's list, which is there before the music starts.</summary>
        public virtual uint FirstSceneBgmId => 0;

        /// <summary>What is on the hotbars, without the cross hotbars.</summary>
        public virtual IEnumerable<ActionItem>? Actions => null;

        /// <summary>The experience each level takes.</summary>
        public virtual IReadOnlyDictionary<int, int>? ExpTable => null;

        public virtual KeybindsProcessor.Modifiers PushedModifiers => KeybindsProcessor.Modifiers.None;
    }

    /// <summary>Reads each part of the game's memory the first time a layer asks for it, and once per tick.</summary>
    internal sealed class LiveFrame : GameFrame
    {
        private static readonly ConcurrentDictionary<uint, string> _zoneNames = new();
        private static Dictionary<int, int>? _expTable;

        // Sharlayan hands out the last player again for ten reads, which is two seconds
        // now that the layers share one read. One tick of that is a hiccup.
        private static ActorItem? _lastEntity;
        private static int _repeats;

        private readonly Reader _reader;
        private readonly Lazy<CurrentPlayerResult?> _player;
        private readonly Lazy<GameStateResult?> _state;
        private readonly Lazy<TargetInfo?> _targets;
        private readonly Lazy<JobResourcesContainer?> _gauges;
        private readonly Lazy<List<ActionItem>?> _actions;

        public LiveFrame(Reader reader)
        {
            _reader = reader;
            _player = new(() =>
            {
                var result = reader.CanGetActors() ? reader.GetCurrentPlayer() : null;
                _repeats = result?.Entity is { } entity && ReferenceEquals(entity, _lastEntity) ? _repeats + 1 : 0;
                _lastEntity = result?.Entity;
                return result;
            });
            _state = new(() =>
            {
                // Sharlayan works out whether someone is logged in while it reads the player.
                _ = _player.Value;
                return reader.CanGetGameState() ? reader.GetGameState() : null;
            });
            _targets = new(() => reader.CanGetTargetInfo() ? reader.GetTargetInfo().TargetInfo : null);
            _gauges = new(() => reader.CanGetJobResources() ? reader.GetJobResources().JobResourcesContainer : null);
            _actions = new(() => reader.CanGetActions()
                ? [.. reader.GetActions().ActionContainers.Where(c => !IsCrossHotbar(c.ContainerType)).SelectMany(c => c.ActionItems)]
                : null);
        }

        // Sharlayan hands out a player full of zeros for a moment while a zone loads.
        public override ActorItem? Player =>
            _player.Value?.Entity is { } player && !(player.ID == 0 && player.Job == Actor.Job.Unknown && player.HPMax == 0) ? player : null;

        public override bool IsPlayerStale => Player != null && _repeats > 1;

        public override PlayerInfo? PlayerInfo => _player.Value?.PlayerInfo;
        public override TargetInfo? Targets => _targets.Value;
        public override JobResourcesContainer? Gauges => _gauges.Value;
        public override string? Zone => Player is { } player ? ZoneName(player.MapTerritory) : null;
        public override string? Weather => _state.Value?.CurrentWeatherName;
        public override bool IsLoggedIn => _state.Value?.IsLoggedIn ?? false;
        public override bool InInstance => _state.Value?.InInstance ?? false;
        public override bool WatchingCutscene => _state.Value?.WatchingCutscene ?? false;
        public override bool IsTeleporting => _state.Value?.IsTeleporting ?? false;
        public override bool? BellPopped => _state.Value?.DutyFinderBellPopped;
        public override uint CurrentBgmId => _state.Value?.CurrentBgmId ?? 0u;
        public override uint FirstSceneBgmId => _state.Value?.BgmScenes is { Count: > 0 } scenes ? scenes[0].PlayingBgmId : 0u;
        public override IEnumerable<ActionItem>? Actions => _actions.Value;
        public override KeybindsProcessor.Modifiers PushedModifiers => KeybindsProcessor.GetPushedModifiers();

        public override IReadOnlyDictionary<int, int>? ExpTable
        {
            get
            {
                if (_expTable == null && _reader.GetExpTable() is { Count: > 0 } table) _expTable = table;
                return _expTable;
            }
        }

        private string? ZoneName(uint territory)
        {
            if (_zoneNames.TryGetValue(territory, out var known)) return known;
            var name = _reader.GetZoneName(territory, "en");
            if (!string.IsNullOrEmpty(name)) _zoneNames[territory] = name;
            return name;
        }

        private static bool IsCrossHotbar(Sharlayan.Core.Enums.Action.Container container) => container
            is >= Sharlayan.Core.Enums.Action.Container.CROSS_HOTBAR_1 and <= Sharlayan.Core.Enums.Action.Container.CROSS_HOTBAR_8
            or Sharlayan.Core.Enums.Action.Container.CROSS_PETBAR;
    }
}
