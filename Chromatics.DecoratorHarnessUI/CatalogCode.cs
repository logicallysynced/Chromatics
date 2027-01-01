using Chromatics.Layers;
using RGB.NET.Core;

namespace Chromatics.DecoratorHarnessUI;

public enum CodeMode { Raid, RaidPhase, Weather }

/// <summary>Writes an effect as an entry for the app's effect catalog.</summary>
public static class CatalogCode
{
    public static string Write(CodeMode mode, string name, string[] places, EffectColors colors, RecipeEditor recipe)
    {
        var place = places.Length > 0 ? places : [mode == CodeMode.Weather ? "Weather name in English" : "Zone name in English"];
        var list = string.Join(", ", place.Select(Quote));
        var isOn = mode == CodeMode.Weather ? " _ => true," : "";
        var highlights = string.Join(", ", colors.Highlights.Select(Print));

        var notes = mode switch
        {
            CodeMode.Weather => "// For WeatherEffects.cs. Give it a setting in EffectTypesModel in place of \"_ => true\".",
            CodeMode.RaidPhase => "// For RaidEffects.cs. Set BgmId to the music of this phase, and add one entry without it.",
            _ => "// For RaidEffects.cs.",
        };
        var extras = mode == CodeMode.RaidPhase ? "\n    { BgmId = 0, FollowsMusic = true }" : "";

        return $"""
            {notes}
            // Move the colours to PaletteColorModel so users can change them.
            new({Quote(name)}, [{list}],{isOn}
                _ => new({Print(colors.Base)}, [{highlights}]),
                new({recipe.PrintRecipe(colors.Highlights.Length)})){extras},
            """;
    }

    private static string Quote(string text) => $"\"{text.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";

    private static string Print(Color color)
    {
        var bytes = color.ToAvalonia();
        return $"Rgb.Of({bytes.R}, {bytes.G}, {bytes.B})";
    }
}
