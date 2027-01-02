using System.Globalization;
using System.Linq.Expressions;
using Chromatics.Helpers;
using Chromatics.Layers;
using Chromatics.Models;
using RGB.NET.Core;

namespace Chromatics.Tests.Layers;

/// <summary>Writes out everything an effect of the catalog is made of.</summary>
internal static class CatalogText
{
    // Every entry has its own colour, so a colour tells which entry it came from.
    private static readonly PaletteColorModel _palette = new();
    private static readonly Dictionary<string, string> _fields = [];

    static CatalogText()
    {
        foreach (var field in typeof(PaletteColorModel).GetFields().Where(f => f.FieldType == typeof(ColorMapping)))
        {
            var mapping = (ColorMapping)field.GetValue(_palette)!;
            mapping.Color = System.Drawing.Color.FromArgb(_fields.Count >> 8, _fields.Count & 255, 99);
            _fields[Hex(ColorHelper.ColorToRGBColor(mapping.Color))] = field.Name;
        }
    }

    public static string Of(RaidEffect effect) => $"""
        {effect.Name}
          zones: {string.Join(" | ", effect.Zones)}
          music: {effect.BgmId?.ToString(CultureInfo.InvariantCulture) ?? "any"}{(effect.FollowsMusic ? ", starts again with each track" : "")}
          keys: {(effect.KeyColor is { } key ? NameOf(ColorHelper.ColorToRGBColor(key(_palette).Color)) : "none")}
          colours: {NamesOf(effect.Colors(_palette))}
        {Of(effect.Recipe)}
        """;

    public static string Of(WeatherEffect effect) => $"""
        {effect.Name}
          weathers: {string.Join(" | ", effect.Weathers)}
          zone: {effect.Zone ?? "any"}
          setting: {SettingOf(effect)}
          colours: {NamesOf(effect.Colors(_palette))}
        {Of(effect.Recipe)}
        """;

    public static string Of(EffectRecipe recipe)
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            var body = recipe.Build.Body;
            while (body is UnaryExpression { NodeType: ExpressionType.Convert } u) body = u.Operand;
            var gradient = recipe.Gradient is not { } shape ? "none"
                : $"{(shape.Conical ? "conical" : "linear")} {string.Join(" ", shape.Stops.Select(s => $"{s.Offset}={s.Color}"))}";
            return $"  effect: {body}\n  gradient: {gradient}";
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    public static string Hex(Color color) => $"#{color.R8:X2}{color.G8:X2}{color.B8:X2}";

    public static string SettingOf(WeatherEffect effect) =>
        string.Join(" | ", typeof(EffectTypesModel).GetProperties().Where(p => p.PropertyType == typeof(bool)).Where(p =>
        {
            var settings = new EffectTypesModel();
            p.SetValue(settings, false);
            return !effect.IsOn(settings);
        }).Select(p => p.Name));

    private static string NameOf(Color color) => _fields.GetValueOrDefault(Hex(color), Hex(color));

    private static string NamesOf(EffectColors colors) => string.Join(" | ", colors.Highlights.Prepend(colors.Base).Select(NameOf));
}
