#nullable enable

using Chromatics.Core;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Core;
using RGB.NET.Rendering;

namespace Chromatics.Layers
{
    /// <summary>Plays a ripple when the player finishes a cast.</summary>
    public sealed class CastingSuccessProcessor : DeviceEffectProcessor<CastingSuccessProcessor.State>
    {
        // The game is read five times a second, so the end of a cast is never seen.
        // A cast that stops this close to its end counts as finished.
        private const double FinishedPart = 0.85, FinishedSeconds = 0.4;

        public static CastingSuccessProcessor Instance { get; } = new();

        private CastingSuccessProcessor() { }

        public sealed class State : DeviceEffectState
        {
            internal bool NearlyDone;
            internal RippleBrushDecorator? Ripple;
        }

        protected override int ZIndex => EffectZIndex.CastingSuccess;

        protected override bool IsOn(EffectTypesModel settings) => settings.effect_castingsuccess;

        protected override void Update(IMappingLayer layer, State state, EffectLedGroup group, GameFrame game, EffectTypesModel settings)
        {
            if (game.Player is { } player)
            {
                if (player.IsCasting1)
                {
                    state.NearlyDone = player.CastingPercentage >= FinishedPart
                        || (player.CastingTime > 0 && player.CastingTime - player.CastingProgress <= FinishedSeconds);
                }
                else if (state.NearlyDone)
                {
                    state.NearlyDone = false;
                    Stop(state, group);

                    var brush = new SolidColorBrush(Color.Transparent);
                    state.Ripple = new RippleBrushDecorator(group, surface, LedId.Keyboard_J, 12.0, 2.0, ColorOf(RGBController.GetActivePalette().CastingSuccess)) { IsEnabled = true };
                    brush.AddDecorator(state.Ripple);
                    group.Brush = brush;
                }
            }

            if (state.Ripple is { IsFinished: true }) Stop(state, group);
        }

        protected override void Stop(State state, EffectLedGroup group)
        {
            base.Stop(state, group);
            state.Ripple = null;
        }
    }
}
