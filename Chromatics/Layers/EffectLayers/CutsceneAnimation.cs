#nullable enable

using Chromatics.Core;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Rendering;
using System;

namespace Chromatics.Layers
{
    /// <summary>Moves a gradient over the device during a cutscene outside a duty.</summary>
    public sealed class CutsceneAnimationProcessor : DeviceEffectProcessor<CutsceneAnimationProcessor.State>
    {
        public static CutsceneAnimationProcessor Instance { get; } = new();

        private CutsceneAnimationProcessor() { }

        public sealed class State : DeviceEffectState
        {
            internal LinearGradient? Gradient;
        }

        protected override int ZIndex => EffectZIndex.Cutscene;

        protected override bool IsOn(EffectTypesModel settings) => settings.effect_cutscenes;

        protected override void Update(IMappingLayer layer, State state, EffectLedGroup group, GameFrame game, EffectTypesModel settings)
        {
            // A raid effect owns the device until it ends, and the cutscene after a
            // won raid belongs to the raid too.
            bool raid = RaidEffectState.raidEffectsRunning || RaidEffectState.delayedStartUntil != DateTime.MinValue
                || game.CurrentBgmId == RaidEffectState.VictoryBgmId;

            if (!raid && game.Player == null) return;

            // The game also reports a cutscene while the player teleports.
            bool plays = !raid && game.WatchingCutscene && !game.IsTeleporting && !game.InInstance;
            if (plays == (state.Gradient != null)) return;

            if (plays) Start(state, group);
            else Stop(state, group);
        }

        private void Start(State state, EffectLedGroup group)
        {
            var palette = RGBController.GetActivePalette();
            var background = ColorOf(palette.CutsceneBase);
            state.Gradient = new LinearGradient(
                new GradientStop(0f, background),
                new GradientStop(0.20f, ColorOf(palette.CutsceneHighlight1)),
                new GradientStop(0.35f, background),
                new GradientStop(0.50f, ColorOf(palette.CutsceneHighlight2)),
                new GradientStop(0.65f, background),
                new GradientStop(0.80f, ColorOf(palette.CutsceneHighlight3)),
                new GradientStop(1.00f, background))
            {
                WrapGradient = true,
            };
            state.Gradient.AddDecorator(GradientMotion.PerSecond(surface, 80));
            group.Brush = GradientBrush.Linear(state.Gradient);
            RGBController.AddRunningEffect(group);
        }

        protected override void Stop(State state, EffectLedGroup group)
        {
            // The motion listens to the surface until it is taken off the gradient.
            state.Gradient?.RemoveAllDecorators();
            state.Gradient = null;
            RGBController.RemoveRunningEffect(group);
            base.Stop(state, group);
        }
    }
}
