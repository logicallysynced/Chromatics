using Chromatics.Core;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Color = RGB.NET.Core.Color;

namespace Chromatics.Extensions.RGB.NET.Decorators
{
    public class AudioVisualizerEffect : SurfaceDecorator, IGroupDecorator
    {
        private const int ColumnsPerPeak = 2;
        // Windows sends no packets at all while nothing is playing.
        private const int SilenceAfterMs = 200;
        // Where the loudest sound of a band ends up, as a part of the full height.
        private const double Loudest = 0.85;

        private readonly EffectLedGroup ledGroup;
        private readonly Color[] colors;
        private readonly Color baseColor;
        private readonly Dictionary<LedId, int[]> _grid;
        private readonly int _maxRow;
        private readonly AudioLoopback _audio;
        private readonly Peak[] _peaks;
        private readonly Dictionary<int, Peak> _peakOfColumn = [];
        private readonly Lock _peakLock = new();
        private IDisposable _listening;
        private long _lastSpectrumAt;

        private sealed class Peak
        {
            public double CurrentHeight { get; set; }
            public double TargetHeight { get; set; }
            public float Loudest { get; set; }
        }

        public AudioVisualizerEffect(EffectLedGroup _ledGroup, Color[] colors, RGBSurface surface, Color baseColor = default(Color), AudioLoopback audio = null) : base(surface, updateIfDisabled: false)
        {
            this.ledGroup = _ledGroup;
            this.colors = colors;
            this.baseColor = baseColor == default(Color) ? Rgb.Of(0, 0, 0) : baseColor;
            _audio = audio ?? AudioLoopback.Default;

            (_grid, _maxRow, _) = DeviceGridHelper.GetGrid(_ledGroup);

            var columns = _grid.Values.Select(p => p[1]).Distinct().Order().ToList();
            _peaks = [.. columns.Chunk(ColumnsPerPeak).Select(_ => new Peak())];
            for (int i = 0; i < columns.Count; i++) _peakOfColumn[columns[i]] = _peaks[i / ColumnsPerPeak];
        }

        public override void OnAttached(IDecoratable decoratable)
        {
            ledGroup.Detach();
            _listening = _audio.Listen(OnSpectrum);
            base.OnAttached(decoratable);
        }

        public override void OnDetached(IDecoratable decoratable)
        {
            base.OnDetached(decoratable);
            _listening?.Dispose();
            _listening = null;
        }

        protected override void Update(double deltaTime)
        {
            lock (_peakLock)
            {
                bool silent = Environment.TickCount64 - _lastSpectrumAt > SilenceAfterMs;
                foreach (var peak in _peaks)
                {
                    if (silent) peak.TargetHeight = 0;
                    double speed = peak.TargetHeight > peak.CurrentHeight ? 10.0 : 5.0;
                    peak.CurrentHeight += (peak.TargetHeight - peak.CurrentHeight) * Math.Min(1.0, deltaTime * speed);
                }
            }

            foreach (var led in ledGroup)
            {
                led.Paint(_grid.TryGetValue(led.Id, out var position) ? ColorAt(position[0], _peakOfColumn[position[1]].CurrentHeight) : baseColor);
            }
        }

        private Color ColorAt(int row, double height)
        {
            if (height <= 0.1) return baseColor;

            // With one row there is no height to see, so the colour shows how loud it is.
            if (_maxRow == 0) return colors[Math.Clamp((int)(height / Loudest * colors.Length), 0, colors.Length - 1)];

            int top = _maxRow - (int)Math.Round(height);
            if (row < top) return baseColor;
            return colors[Math.Clamp((int)((double)(row - top) / _maxRow * (colors.Length - 1)), 0, colors.Length - 1)];
        }

        private void OnSpectrum(float[] magnitudes)
        {
            // Logarithmic bin distribution with per-band normalization.
            // Each band uses average magnitude (not max) and its own running
            // peak tracker so quiet high-frequency bands still fill the display.
            double logMax = Math.Log(magnitudes.Length);
            int fullHeight = Math.Max(1, _maxRow);

            lock (_peakLock)
            {
                _lastSpectrumAt = Environment.TickCount64;
                for (int p = 0; p < _peaks.Length; p++)
                {
                    int startBin = Math.Clamp((int)Math.Exp(logMax * p / _peaks.Length), 1, magnitudes.Length - 1);
                    int endBin = Math.Max(startBin + 1, Math.Min((int)Math.Exp(logMax * (p + 1) / _peaks.Length), magnitudes.Length));

                    float bandSum = 0;
                    float bandMax = 0;
                    for (int b = startBin; b < endBin; b++)
                    {
                        bandSum += magnitudes[b];
                        bandMax = Math.Max(bandMax, magnitudes[b]);
                    }

                    float level = bandSum / (endBin - startBin) * 0.5f + bandMax * 0.5f;

                    var peak = _peaks[p];
                    peak.Loudest = level > peak.Loudest ? level : peak.Loudest * 0.97f;
                    float normalized = peak.Loudest > 0.001f ? level / peak.Loudest : 0;
                    peak.TargetHeight = Math.Min(Math.Pow(normalized, 0.9) * fullHeight * Loudest, fullHeight);
                }
            }
        }
    }
}
