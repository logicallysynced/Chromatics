#nullable enable

using Chromatics.Core;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Rendering;

namespace Chromatics.Layers
{
    /// <summary>Flashes while a duty waits for the player.</summary>
    public sealed class DutyFinderBellProcessor : DeviceEffectProcessor<DutyFinderBellProcessor.State>
    {
        public static DutyFinderBellProcessor Instance { get; } = new();

        private DutyFinderBellProcessor() { }

        public sealed class State : DeviceEffectState
        {
            internal bool Rings;
        }

        protected override int ZIndex => EffectZIndex.DutyFinderBell;

        protected override bool IsOn(EffectTypesModel settings) => settings.effect_dfbell;

        // The bell keeps going when a layer is edited.
        protected override void OnNewGroup(State state, EffectLedGroup group) { }

        protected override void Update(IMappingLayer layer, State state, EffectLedGroup group, GameFrame game, EffectTypesModel settings)
        {
            if (game.BellPopped is not { } popped || popped == state.Rings) return;
            state.Rings = popped;

            if (!popped)
            {
                Stop(state, group);
                return;
            }

            var brush = new SolidColorBrush(ColorOf(RGBController.GetActivePalette().DutyFinderBell));
            brush.AddDecorator(new ShotFlashDecorator(surface)
            {
                IsEnabled = true,
                Order = 100,
                Attack = 0.2f,
                Release = 0.2f,
                Sustain = 0.3f,
                Repetitions = 0,
            });
            group.Brush = brush;
        }
    }
}
