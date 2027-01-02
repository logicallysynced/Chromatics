#nullable enable

using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Helpers;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System;
using System.Linq;

namespace Chromatics.Layers
{
    /// <summary>Which way a bar goes when its value falls between two keys.</summary>
    public enum BarRounding
    {
        Down,

        /// <summary>Down, but one key stays lit until the value is zero.</summary>
        DownToOne,

        Nearest,
        Up,
    }

    /// <summary>A value to show as a bar, and its colours.</summary>
    public sealed record BarValue(double Current, double Max, Color Full, Color Empty, BarRounding Rounding)
    {
        /// <summary>Shows no bar at all, for a job without this gauge.</summary>
        public static readonly BarValue Nothing = new(0, 1, Color.Transparent, Color.Transparent, BarRounding.Down);

        /// <summary>In Fade mode the keys switch between the two colours instead of blending them.</summary>
        public bool IsSwitch { get; init; }

        private double Part => Current <= 0 ? 0 : Max <= 0 ? Current / (Current + 1) : Math.Min(1, Current / Max);

        public int LitKeys(int keys)
        {
            // Dividing last keeps 3 of 10 on 10 keys at exactly 3.
            double exact = Current <= 0 || Max <= 0 ? Part * keys : Math.Min(keys, Current * keys / Max);
            double lit = Rounding switch
            {
                BarRounding.Up => Math.Ceiling(exact),
                BarRounding.Nearest => Math.Round(exact),
                BarRounding.DownToOne when exact > 0 => Math.Max(1, Math.Floor(exact)),
                _ => Math.Floor(exact),
            };
            return (int)Math.Clamp(lit, 0, keys);
        }

        public Color Blend(Color empty) =>
            IsSwitch ? Current > 0 ? Full : empty : ColorHelper.GetInterpolatedColor(Part, 0.0, 1.0, empty, Full);
    }

    /// <summary>
    /// Paints one value on a row of keys. The groups and their brushes stay the same
    /// while the value changes, so a bar never flickers.
    /// </summary>
    internal sealed class KeyBar
    {
        private readonly SolidColorBrush _full = new(Color.Transparent);
        private readonly SolidColorBrush _empty = new(Color.Transparent);
        private readonly SolidColorBrush _blend = new(Color.Transparent);
        private Led[] _keys = [];
        private LayerModes _mode;
        private int _zIndex;

        /// <summary>One group per key in Interpolate mode, and a single one in Fade mode.</summary>
        public EffectLedGroup[] Groups { get; private set; } = [];

        public void Show(RGBSurface surface, Led[] keys, LayerModes mode, int zIndex, bool allowBleed, BarValue value)
        {
            if (mode != _mode || zIndex != _zIndex || !keys.SequenceEqual(_keys) || (Groups.Length == 0 && keys.Length > 0))
            {
                Clear();
                (_keys, _mode, _zIndex) = (keys, mode, zIndex);
                Groups = mode switch
                {
                    LayerModes.Interpolate => [.. keys.Select(key => new EffectLedGroup(null, [key]) { ZIndex = zIndex })],
                    LayerModes.Fade => [new EffectLedGroup(null, keys) { ZIndex = zIndex, Brush = _blend }],
                    _ => [],
                };
            }

            var empty = allowBleed ? Color.Transparent : value.Empty;
            _full.Color = value.Full;
            _empty.Color = empty;
            if (mode == LayerModes.Fade) _blend.Color = value.Blend(empty);

            if (mode == LayerModes.Interpolate)
            {
                int lit = value.LitKeys(Groups.Length);
                for (int i = 0; i < Groups.Length; i++)
                {
                    var brush = i < lit ? _full : _empty;
                    if (Groups[i].Brush != brush) Groups[i].Brush = brush;
                }
            }

            foreach (var group in Groups)
                if (group.Surface == null) group.Attach(surface);
        }

        public void Clear()
        {
            foreach (var group in Groups) group.Detach();
            Groups = [];
        }
    }
}
