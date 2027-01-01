using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Localization;
using RGB.NET.Core;

namespace Chromatics.Tests.Effects;

/// <summary>One way of playing an effect: what it plays on and which options it gets.</summary>
internal sealed record EffectVariant(string Name)
{
    /// <summary>Null plays on a light strip.</summary>
    public KeyboardLocalization? Keyboard { get; init; }

    public int StripLights { get; init; } = 20;

    /// <summary>Turns every switch on and picks the last choice of every list.</summary>
    public bool LastOptions { get; init; }

    /// <summary>Uses the directions and slow tempo the app's own effects use.</summary>
    public bool AppOptions { get; init; }

    /// <summary>
    /// Half-transparent colours, the effect's default background, and the effect
    /// taken away near the end.
    /// </summary>
    public bool SeeThrough { get; init; }

    public int Bpm => AppOptions ? 27 : 128;

    public RGBDeviceType DeviceType => Keyboard is null ? RGBDeviceType.LedStripe : RGBDeviceType.Keyboard;

    public Color Colour(int r, int g, int b) =>
        SeeThrough ? Rgb.Of(0.5f, r / 255f, g / 255f, b / 255f) : Rgb.Of(r, g, b);

    public IEnumerable<(LedId Id, int Row, int Column)> Keys() => Keyboard is { } layout
        ? KeyLocalization.GetActiveGrid(layout)
            .OrderBy(k => k.Value[0]).ThenBy(k => k.Value[1])
            .Select(k => (k.Key, k.Value[0], k.Value[1]))
            .Concat([(LedId.Keyboard_Custom1, 7, 0), (LedId.Keyboard_Custom2, 7, 1)])   // on no grid
        : Enumerable.Range(0, StripLights).Select(i => (LedId.LedStripe1 + i, 0, i));
}
