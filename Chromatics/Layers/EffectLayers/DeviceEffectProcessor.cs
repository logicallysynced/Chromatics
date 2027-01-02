#nullable enable

using Chromatics.Core;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Layers
{
    /// <summary>What an effect remembers about one layer.</summary>
    public class DeviceEffectState
    {
        internal EffectLedGroup? Group;
    }

    /// <summary>
    /// An effect over a whole device, at its own place in <see cref="EffectZIndex"/>.
    /// Its group is see-through while nothing plays, and the user can switch it off
    /// for everything or for one device.
    /// </summary>
    public abstract class DeviceEffectProcessor<TState> : LayerProcessor where TState : DeviceEffectState, new()
    {
        private readonly Dictionary<int, TState> _states = [];

        protected abstract int ZIndex { get; }

        protected abstract bool IsOn(EffectTypesModel settings);

        /// <summary>Starts or ends the animation for what the game does now.</summary>
        protected abstract void Update(IMappingLayer layer, TState state, EffectLedGroup group, GameFrame game, EffectTypesModel settings);

        /// <summary>The layer got new keys or colours while the effect may be playing.</summary>
        protected virtual void OnNewGroup(TState state, EffectLedGroup group) => Stop(state, group);

        public sealed override void Process(IMappingLayer layer, GameFrame game)
        {
            var settings = RGBController.GetEffectsSettings();
            if (!layer.Enabled || !IsOn(settings) || !MappingLayers.IsDeviceEffectsEnabled(layer.deviceGuid))
            {
                CleanupLayer(layer.layerID);
                return;
            }

            if (!_states.TryGetValue(layer.layerID, out var state)) _states[layer.layerID] = state = new TState();

            if (EnsureOwnGroup(layer, ZIndex, ref state.Group)) OnNewGroup(state, state.Group!);
            Update(layer, state, state.Group!, game, settings);

            // A flash that is over takes its decorator off and leaves its colour behind.
            if (state.Group!.Brush is SolidColorBrush { Decorators.Length: 0 } brush && brush.Color != Color.Transparent)
                state.Group.Brush = new SolidColorBrush(Color.Transparent);

            Attach(state.Group);
        }

        /// <summary>Ends what plays and leaves the group see-through.</summary>
        protected virtual void Stop(TState state, EffectLedGroup group)
        {
            (group.Brush as SolidColorBrush)?.RemoveAllDecorators();
            group.Brush = new SolidColorBrush(Color.Transparent);
        }

        public override void CleanupLayer(int layerID)
        {
            if (!_states.Remove(layerID, out var state) || state.Group is not { } group) return;
            Stop(state, group);
            group.Detach();
            RGBController.UnregisterLiveLayerGroup(layerID, group);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                foreach (var id in _states.Keys.ToList()) CleanupLayer(id);

            base.Dispose(disposing);
        }
    }
}
