namespace Chromatics.Extensions.RGB.NET;

/// <summary>Speeds for version 4's gradient mover, in the units effects use.</summary>
public static class GradientMotion
{
    /// <summary>Moves a gradient through one full cycle on every beat.</summary>
    public static MoveGradientDecorator PerBeat(int bpm, bool forward = true) => new((forward ? 6f : -6f) * bpm);
}
