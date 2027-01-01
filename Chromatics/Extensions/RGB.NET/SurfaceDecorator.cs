#nullable enable annotations

using RGB.NET.Core;
using RGB.NET.Rendering;

namespace Chromatics.Extensions.RGB.NET;

/// <summary>
/// An effect that steps once per surface update, before any group draws. That
/// order lets dynamic layers show over effects.
/// </summary>
public abstract class SurfaceDecorator(RGBSurface surface, bool updateIfDisabled = false) : Decorator
{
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
        if (IsEnabled || updateIfDisabled) Update(args.Time.Delta.TotalSeconds);
    }

    /// <param name="deltaTime">Seconds since the last update.</param>
    protected abstract void Update(double deltaTime);
}
