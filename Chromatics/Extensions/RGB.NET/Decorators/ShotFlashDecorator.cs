using RGB.NET.Core;
using RGB.NET.Rendering;
using System;

namespace Chromatics.Extensions.RGB.NET.Decorators;

/// <summary>
/// Flashes a brush with an attack, decay, sustain and release envelope. Unlike
/// version 4's own flash it replaces the brush's alpha, and leaves the brush
/// dark after the last repetition.
/// </summary>
public sealed class ShotFlashDecorator(RGBSurface surface) : SurfaceDecorator(surface), IBrushDecorator
{
    private enum Phase { Attack, Decay, Sustain, Release, Pause }

    private Phase _phase;
    private float _timeLeft;
    private int _repetitionCount;
    private float _alpha;

    // Lengths are in seconds, values are opacity from 0 to 1.
    public float Attack { get; set; } = 0.2f;
    public float Decay { get; set; }
    public float Sustain { get; set; } = 0.3f;
    public float Release { get; set; } = 0.2f;
    public float AttackValue { get; set; } = 1;
    public float SustainValue { get; set; } = 1;
    public float PauseValue { get; set; }

    /// <summary>Seconds between flashes.</summary>
    public float Interval { get; set; } = 1;

    /// <summary>Flashes before it stops. Zero never stops.</summary>
    public int Repetitions { get; set; }

    public void Apply(in BrushContext context, ReadOnlySpan<RenderTarget> targets, Span<Color> colors)
    {
        foreach (ref var color in colors)
            color = Color.FromScRgb(color.R, color.G, color.B, _alpha);
    }

    public override void OnAttached(IDecoratable decoratable)
    {
        base.OnAttached(decoratable);
        Enter(Phase.Attack, Attack);
        _repetitionCount = 0;
        _alpha = 0;
    }

    protected override void Update(double deltaTime)
    {
        _timeLeft -= (float)deltaTime;

        // Separate ifs, so a phase of length 0 is skipped within one frame.
        if (_phase == Phase.Attack)
        {
            if (_timeLeft > 0) _alpha = Blend(PauseValue, AttackValue, (Attack - _timeLeft) / Attack);
            else Enter(Phase.Decay, Decay);
        }

        if (_phase == Phase.Decay)
        {
            if (_timeLeft > 0) _alpha = Blend(SustainValue, AttackValue, _timeLeft / Decay);
            else Enter(Phase.Sustain, Sustain);
        }

        if (_phase == Phase.Sustain)
        {
            if (_timeLeft > 0) _alpha = SustainValue;
            else Enter(Phase.Release, Release);
        }

        if (_phase == Phase.Release)
        {
            if (_timeLeft > 0) _alpha = Blend(PauseValue, SustainValue, _timeLeft / Release);
            else Enter(Phase.Pause, Interval);
        }

        if (_phase != Phase.Pause) return;

        if (_timeLeft > 0)
        {
            _alpha = PauseValue;
            return;
        }

        if (++_repetitionCount >= Repetitions && Repetitions > 0)
        {
            foreach (var decorated in DecoratedObjects)
                if (decorated is Brush brush) brush.Opacity = 0;
            Detach();
            return;
        }

        Enter(Phase.Attack, Attack);
    }

    private void Enter(Phase phase, float length) => (_phase, _timeLeft) = (phase, length);

    private static float Blend(float from, float to, float amount) => from + (MathF.Min(1, amount) * (to - from));
}
