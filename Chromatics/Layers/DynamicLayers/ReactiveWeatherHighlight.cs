#nullable enable

using Chromatics.Core;
using Chromatics.Interfaces;
using Chromatics.Models;
using RGB.NET.Core;

namespace Chromatics.Layers
{
    /// <summary>The highlight colour of the weather.</summary>
    public sealed class ReactiveWeatherHighlightProcessor : SolidColorProcessor
    {
        protected override Color? ColorFor(IMappingLayer layer, GameFrame game, PaletteColorModel palette)
        {
            if (game.Zone is "???" || game.Weather is not { Length: > 0 } weather || weather == "CutScene")
                return layer.requestUpdate ? ColorOf(palette.WeatherUnknownHighlight) : null; // a new layer has no colour to keep

            switch (game.Zone, weather)
            {
                case ("Mare Lamentorum", _):
                    var settings = RGBController.GetEffectsSettings();
                    bool animated = settings.effect_reactiveweather && MappingLayers.IsDeviceEffectsEnabled(layer.deviceGuid)
                        && (settings.weather_marelametorum_animation || settings.weather_marelametorum_umbralwind_animation);
                    return ColorOf(animated ? palette.WeatherMoonDustBase : palette.WeatherMoonDustHighlight);
                case ("Ultima Thule", "Fair Skies" or "Umbral Wind"):
                    return ColorOf(palette.WeatherUltimaThuleAnimationHighlight);
                case ("Ultima Thule", "Astromagnetic Storms"):
                    return ColorOf(palette.WeatherAstromagneticStormHighlight);
                default:
                    return ColorOf(ReactiveWeatherProcessor.PaletteEntry(weather, "Highlight", palette) ?? palette.WeatherUnknownHighlight);
            }
        }
    }
}
