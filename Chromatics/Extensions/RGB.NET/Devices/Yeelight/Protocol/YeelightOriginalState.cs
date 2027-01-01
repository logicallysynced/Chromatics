using System;
using System.Globalization;

namespace Chromatics.Extensions.RGB.NET.Devices.Yeelight.Protocol
{
    /// <summary>What a bulb showed before Chromatics.</summary>
    /// <param name="Background">The second light. Null for a bulb that has one light.</param>
    public sealed record YeelightOriginalState(YeelightLightState Main, YeelightLightState Background)
    {
        private const int PropertiesPerLight = 7;

        /// <summary>What to ask the bulb for. <see cref="Parse"/> takes the answers in this order.</summary>
        public static readonly string[] Properties =
        [
            "power", "color_mode", "rgb", "ct", "hue", "sat", "bright",
            "bg_power", "bg_lmode", "bg_rgb", "bg_ct", "bg_hue", "bg_sat", "bg_bright",
        ];

        /// <summary>Null if the bulb did not answer, or does not know its own state.</summary>
        public static YeelightOriginalState Parse(string[] values, bool hasBackground)
        {
            if (values == null || values.Length != Properties.Length) return null;
            if (ParseLight(values.AsSpan(0, PropertiesPerLight)) is not { } main) return null;

            return new YeelightOriginalState(main, hasBackground ? ParseLight(values.AsSpan(PropertiesPerLight)) : null);
        }

        private static YeelightLightState ParseLight(ReadOnlySpan<string> values)
        {
            if (values[0] is not ("on" or "off")) return null;

            return new YeelightLightState(
                values[0] == "on",
                (YeelightColorMode)Number(values[1], (int)YeelightColorMode.Rgb),
                Number(values[2], 0xFFFFFF),
                Number(values[3], 4000),
                Number(values[4], 0),
                Number(values[5], 0),
                Number(values[6], 100));
        }

        private static int Number(string value, int fallback) =>
            int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : fallback;
    }

    /// <summary>The state of one light element.</summary>
    public sealed record YeelightLightState(bool IsOn, YeelightColorMode Mode, int Rgb, int Kelvin, int Hue, int Saturation, int Brightness);

    /// <summary>How a light makes its colour. The numbers are the ones the bulb sends.</summary>
    public enum YeelightColorMode
    {
        Rgb = 1,
        Temperature = 2,
        Hsv = 3,
    }
}
