#nullable enable

using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Chromatics.Layers
{
    /// <summary>Plays a ripple when the player gets a harmful status, in the colour the palette has for it.</summary>
    public sealed class StatusInflictedProcessor : DeviceEffectProcessor<StatusInflictedProcessor.State>
    {
        private const long CooldownMs = 5000;

        // By the name the game gives the status, in English.
        private static readonly Dictionary<string, FieldInfo> _paletteFields = PaletteFields();

        public static StatusInflictedProcessor Instance { get; } = new();

        private StatusInflictedProcessor() { }

        public sealed class State : DeviceEffectState
        {
            /// <summary>Null until the first look, so what the player already has plays nothing.</summary>
            internal HashSet<short>? Known;
            internal long? LastPlayed;
            internal RippleBrushDecorator? Ripple;
        }

        private static Dictionary<string, FieldInfo> PaletteFields()
        {
            var defaults = new PaletteColorModel();
            var fields = new Dictionary<string, FieldInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var field in typeof(PaletteColorModel).GetFields(BindingFlags.Public | BindingFlags.Instance))
                if (field.GetValue(defaults) is ColorMapping { Type: Palette.PaletteTypes.StatusEffects } mapping)
                    fields[mapping.Name] = field;
            return fields;
        }

        protected override int ZIndex => EffectZIndex.StatusInflicted;

        protected override bool IsOn(EffectTypesModel settings) => settings.effect_statusinflicted;

        protected override void Update(IMappingLayer layer, State state, EffectLedGroup group, GameFrame game, EffectTypesModel settings)
        {
            if (game.Player is { } player)
            {
                var statuses = player.StatusItems.Where(s => s is { StatusID: > 0 }).ToList();

                // Several at once play one ripple, for the last in the list.
                var inflicted = state.Known is { } known ? statuses.LastOrDefault(s => s.IsDetrimental && !known.Contains(s.StatusID)) : null;
                state.Known = [.. statuses.Select(s => s.StatusID)];

                long now = Environment.TickCount64;
                if (inflicted != null && !(now - state.LastPlayed < CooldownMs))
                {
                    state.LastPlayed = now;
                    Stop(state, group);

                    var name = string.IsNullOrEmpty(inflicted.StatusNameEnglish) ? inflicted.StatusName : inflicted.StatusNameEnglish;
                    var color = !string.IsNullOrEmpty(name) && _paletteFields.TryGetValue(name, out var field)
                        ? ColorOf((ColorMapping)field.GetValue(RGBController.GetActivePalette())!)
                        : Rgb.Of(220, 20, 60);

                    var brush = new SolidColorBrush(Color.Transparent);
                    state.Ripple = new RippleBrushDecorator(group, surface, null, 9.0, 2.5, color) { IsEnabled = true };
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
