#nullable enable

using Chromatics.Core;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Rendering;
using Sharlayan.Core.Enums;
using System;

namespace Chromatics.Layers
{
    /// <summary>Flashes when the player loses HP.</summary>
    public sealed class DamageFlashProcessor : DeviceEffectProcessor<DamageFlashProcessor.State>
    {
        // Auto-attacks take up to about 1.5% of a tank's HP. The game does not say
        // what caused the damage, so small hits are left out.
        private const float SmallestHit = 0.015f;

        public static DamageFlashProcessor Instance { get; } = new();

        private DamageFlashProcessor() { }

        public sealed class State : DeviceEffectState
        {
            internal (int Hp, int Max, Actor.Job Job)? Last;
        }

        protected override int ZIndex => EffectZIndex.DamageFlash;

        protected override bool IsOn(EffectTypesModel settings) => settings.effect_damageflash;

        // A flash keeps going when a layer is edited.
        protected override void OnNewGroup(State state, EffectLedGroup group) { }

        protected override void Update(IMappingLayer layer, State state, EffectLedGroup group, GameFrame game, EffectTypesModel settings)
        {
            if (game.Player is not { } player) return;

            var now = (player.HPCurrent, player.HPMax, player.Job);
            var last = state.Last;
            state.Last = now;

            // A change of job, gear or level moves the maximum, and HP with it.
            if (last is not var (hp, max, job) || max != player.HPMax || job != player.Job) return;

            float damage = (float)(hp - player.HPCurrent) / Math.Max(1, max);
            if (damage < SmallestHit) return;

            var brush = new SolidColorBrush(ColorOf(RGBController.GetActivePalette().DamageFlashAnimation));
            if (settings.effect_damageflash_scaledamage)
                brush.Opacity = Math.Clamp(Math.Max((float)settings.effect_damageflash_min_flash, damage), 0f, 1f);

            brush.AddDecorator(new ShotFlashDecorator(surface)
            {
                IsEnabled = true,
                Order = 100,
                Attack = 0.15f,
                Release = 0.15f,
                Sustain = 0.1f,
                Repetitions = 1,
            });
            group.Brush = brush;
        }
    }
}
