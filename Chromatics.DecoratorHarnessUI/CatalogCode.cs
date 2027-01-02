using Chromatics.Layers;
using Chromatics.Models;
using RGB.NET.Core;

namespace Chromatics.DecoratorHarnessUI;

public enum CodeMode { Raid, RaidPhase, Weather }

/// <summary>Writes an effect as an entry for the app's effect catalog.</summary>
public static class CatalogCode
{
    public static string Write(CodeMode mode, HarnessEffect effect, RecipeEditor recipe)
    {
        bool isWeather = mode == CodeMode.Weather;
        string[] places = (isWeather ? effect.Weather?.Weathers : effect.Raid?.Zones)
            ?? [isWeather ? "Weather name in English" : "Zone name in English"];
        var list = string.Join(", ", places.Select(Quote));
        var setting = effect.Weather is { } weather ? SettingOf(weather) : null;
        var isOn = !isWeather ? "" : setting is null ? " _ => true," : $" s => s.{setting},";
        var highlights = string.Join(", ", effect.Colors.Highlights.Select(Print));

        var notes = mode switch
        {
            CodeMode.Weather when setting is null => "// For WeatherEffects.cs. Give it a setting in EffectTypesModel in place of \"_ => true\".",
            CodeMode.Weather => "// For WeatherEffects.cs.",
            CodeMode.RaidPhase => "// For RaidEffects.cs. Set BgmId to the music of this phase, and add one entry without it.",
            _ => "// For RaidEffects.cs.",
        };
        var extras = string.Join(", ", isWeather ? WeatherExtras(effect.Weather) : RaidExtras(effect.Raid, mode == CodeMode.RaidPhase));
        if (extras.Length > 0) extras = $"\n    {{ {extras} }}";

        return $"""
            {notes}
            // Move the colours to PaletteColorModel so users can change them.
            new({Quote(effect.Name)}, [{list}],{isOn}
                _ => new({Print(effect.Colors.Base)}, [{highlights}]),
                new({recipe.PrintRecipe(effect.Colors.Highlights.Length)})){extras},
            """;
    }

    private static IEnumerable<string> RaidExtras(RaidEffect? raid, bool isPhase)
    {
        if (raid?.BgmId is { } bgm) yield return $"BgmId = {bgm}";
        else if (isPhase) yield return "BgmId = 0";
        if (isPhase || raid is { FollowsMusic: true }) yield return "FollowsMusic = true";
        if (raid?.KeyColor is { } keyColor) yield return $"KeyColor = p => p.{FieldOf(keyColor)}";
    }

    private static IEnumerable<string> WeatherExtras(WeatherEffect? weather)
    {
        if (weather?.Zone is { } zone) yield return $"Zone = {Quote(zone)}";
    }

    private static string FieldOf(Func<PaletteColorModel, ColorMapping> color)
    {
        var palette = new PaletteColorModel();
        var mapping = color(palette);
        return typeof(PaletteColorModel).GetFields().Single(f => ReferenceEquals(f.GetValue(palette), mapping)).Name;
    }

    // The setting that switches the animation off.
    private static string SettingOf(WeatherEffect weather) =>
        typeof(EffectTypesModel).GetProperties().Single(p =>
        {
            if (p.PropertyType != typeof(bool)) return false;
            var settings = new EffectTypesModel();
            p.SetValue(settings, false);
            return !weather.IsOn(settings);
        }).Name;

    private static string Quote(string text) => $"\"{text.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";

    private static string Print(Color color)
    {
        var bytes = color.ToAvalonia();
        return $"Rgb.Of({bytes.R}, {bytes.G}, {bytes.B})";
    }
}
