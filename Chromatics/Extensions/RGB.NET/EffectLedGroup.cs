#nullable enable annotations

using RGB.NET.Core;
using RGB.NET.Rendering;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Chromatics.Extensions.RGB.NET;

/// <summary>
/// A group effects can attach to. Version 4's own groups take no decorators and
/// cannot be enumerated.
/// </summary>
public sealed class EffectLedGroup : LedGroup, IDecoratable, IEnumerable<Led>
{
    private ImmutableArray<IGroupDecorator> _decorators = [];
    private ImmutableArray<Led> _leds = [];

    public EffectLedGroup(RGBSurface? surface, IEnumerable<Led> leds)
    {
        SetLeds(leds);
        if (surface != null) Attach(surface);
    }

    public override ImmutableArray<Led> Leds => _leds;

    public ImmutableArray<IGroupDecorator> Decorators => _decorators;

    /// <summary>Repeated LEDs count once, or see-through brushes would paint them twice.</summary>
    public void SetLeds(IEnumerable<Led> leds) => _leds = [.. leds.Distinct()];

    public void AddDecorator(IGroupDecorator decorator)
    {
        if (ImmutableInterlocked.Update(ref _decorators, d => d.Contains(decorator) ? d : d.Add(decorator)))
            decorator.OnAttached(this);
    }

    public bool RemoveDecorator(IDecorator decorator)
    {
        if (decorator is not IGroupDecorator typed
            || !ImmutableInterlocked.Update(ref _decorators, d => d.Remove(typed))) return false;

        typed.OnDetached(this);
        return true;
    }

    public void RemoveAllDecorators()
    {
        foreach (var decorator in _decorators) RemoveDecorator(decorator);
    }

    // Effects go through the lights several times a frame, and this one needs no memory.
    public ImmutableArray<Led>.Enumerator GetEnumerator() => _leds.GetEnumerator();

    IEnumerator<Led> IEnumerable<Led>.GetEnumerator() => ((IEnumerable<Led>)_leds).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable)_leds).GetEnumerator();
}
