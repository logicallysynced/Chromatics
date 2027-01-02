#nullable enable annotations

using Chromatics.Core;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System;

namespace Chromatics.Extensions.RGB.NET;

/// <summary>
/// An effect that steps once per surface update, before any group draws. That
/// order lets dynamic layers show over effects.
/// </summary>
public abstract class SurfaceDecorator(RGBSurface surface, bool updateIfDisabled = false) : Decorator
{
    // Longer means the PC was asleep. Shorter gaps count in full, or effects with
    // a BPM would fall behind the music.
    private const double LongestStep = 5;

    private bool _hasReported;

    protected RGBSurface Surface { get; } = surface;

    public override void OnAttached(IDecoratable decoratable)
    {
        if (DecoratedObjects.IsEmpty) Surface.Updating += OnUpdating;
        base.OnAttached(decoratable);
    }

    public override void OnDetached(IDecoratable decoratable)
    {
        base.OnDetached(decoratable);
        if (DecoratedObjects.IsEmpty) Surface.Updating -= OnUpdating;
    }

    private void OnUpdating(object? sender, SurfaceUpdateEventArgs args)
    {
        if (!IsEnabled && !updateIfDisabled) return;
        try { Update(Math.Min(args.Time.Delta.TotalSeconds, LongestStep)); }
        catch (Exception ex) { Report(ex); }
    }

    /// <summary>Writes the first failure to the log. An effect that fails often does so on every frame.</summary>
    protected void Report(Exception ex)
    {
        // One that is being taken away can fail on what is already gone.
        if (_hasReported || DecoratedObjects.IsEmpty) return;

        _hasReported = true;
        Logger.WriteVerbose($"[Effects] {GetType().Name} failed: {ex}");
    }

    /// <summary>
    /// For fades. A light that jumps far past full brightness stays lit until it
    /// has come all the way down again.
    /// </summary>
    protected static double FadeTime(double deltaTime) => Math.Min(deltaTime, 0.25);

    /// <param name="deltaTime">Seconds since the last update.</param>
    protected abstract void Update(double deltaTime);
}
