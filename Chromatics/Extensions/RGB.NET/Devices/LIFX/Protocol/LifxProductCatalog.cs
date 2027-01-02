using System.Collections.Frozen;
using System.Collections.Generic;

namespace Chromatics.Extensions.RGB.NET.Devices.LIFX.Protocol
{
    // Capability map keyed by LIFX product id (returned in StateVersion).
    // Source: https://github.com/LIFX/products/blob/master/products.json — every
    // product currently published. Keep in sync when LIFX adds new SKUs.
    //
    // Unknown products fall back to a "single colour bulb" entry via
    // GetOrDefault, which is the safe default — the bulb still works as a
    // single LED via SetColor.
    internal static class LifxProductCatalog
    {
        public readonly struct ProductInfo
        {
            public ProductInfo(string name, bool isMultizone = false, int matrixWidth = 0, int matrixHeight = 0)
            {
                Name = name;
                IsMultizone = isMultizone;
                MatrixWidth = matrixWidth;
                MatrixHeight = matrixHeight;
            }

            public string Name { get; }
            public bool IsMultizone { get; }
            public bool IsMatrix => MatrixWidth > 0;
            public int MatrixWidth { get; }
            public int MatrixHeight { get; }
        }

        // Helpers to keep the table compact.
        private static ProductInfo Bulb(string name) => new(name);
        private static ProductInfo Multizone(string name) => new(name, isMultizone: true);
        private static ProductInfo Matrix(string name, int w, int h) => new(name, matrixWidth: w, matrixHeight: h);
        private static ProductInfo NonLight(string name) => new(name);

        private static readonly FrozenDictionary<uint, ProductInfo> _byId =
            new Dictionary<uint, ProductInfo>
            {
                // ── Original colour A19 / BR30 / specialty bulbs ──────────────
                [1]   = Bulb("LIFX Original 1000"),
                [3]   = Bulb("LIFX Color 650"),
                [10]  = Bulb("LIFX White 800 (Low Voltage)"),
                [11]  = Bulb("LIFX White 800 (High Voltage)"),
                [15]  = Bulb("LIFX Color 1000"),
                [18]  = Bulb("LIFX White 900 BR30 (Low Voltage)"),
                [19]  = Bulb("LIFX White 900 BR30 (High Voltage)"),
                [20]  = Bulb("LIFX Color 1000 BR30"),
                [22]  = Bulb("LIFX Color 1000"),
                [27]  = Bulb("LIFX A19"),
                [28]  = Bulb("LIFX BR30"),
                [29]  = Bulb("LIFX A19 Night Vision"),
                [30]  = Bulb("LIFX BR30 Night Vision"),
                [36]  = Bulb("LIFX Downlight"),
                [37]  = Bulb("LIFX Downlight"),
                [39]  = Bulb("LIFX Downlight White to Warm"),
                [40]  = Bulb("LIFX Downlight"),
                [43]  = Bulb("LIFX A19"),
                [44]  = Bulb("LIFX BR30"),
                [45]  = Bulb("LIFX A19 Night Vision"),
                [46]  = Bulb("LIFX BR30 Night Vision"),
                [49]  = Bulb("LIFX Mini Color"),
                [50]  = Bulb("LIFX Mini White to Warm"),
                [51]  = Bulb("LIFX Mini White"),
                [52]  = Bulb("LIFX GU10"),
                [53]  = Bulb("LIFX GU10"),
                [59]  = Bulb("LIFX Mini Color"),
                [60]  = Bulb("LIFX Mini White to Warm"),
                [61]  = Bulb("LIFX Mini White"),
                [62]  = Bulb("LIFX A19"),
                [63]  = Bulb("LIFX BR30"),
                [64]  = Bulb("LIFX A19 Night Vision"),
                [65]  = Bulb("LIFX BR30 Night Vision"),
                [66]  = Bulb("LIFX Mini White"),
                [81]  = Bulb("LIFX Candle White to Warm"),
                [82]  = Bulb("LIFX Filament Clear"),
                [85]  = Bulb("LIFX Filament Amber"),
                [87]  = Bulb("LIFX Mini White"),
                [88]  = Bulb("LIFX Mini White"),
                [90]  = Bulb("LIFX Clean"),
                [91]  = Bulb("LIFX Color"),
                [92]  = Bulb("LIFX Color"),
                [93]  = Bulb("LIFX A19 US"),
                [94]  = Bulb("LIFX BR30"),
                [96]  = Bulb("LIFX Candle White to Warm"),
                [97]  = Bulb("LIFX A19"),
                [98]  = Bulb("LIFX BR30"),
                [99]  = Bulb("LIFX Clean"),
                [100] = Bulb("LIFX Filament Clear"),
                [101] = Bulb("LIFX Filament Amber"),
                [109] = Bulb("LIFX A19 Night Vision"),
                [110] = Bulb("LIFX BR30 Night Vision"),
                [111] = Bulb("LIFX A19 Night Vision"),
                [112] = Bulb("LIFX BR30 Night Vision Intl"),
                [113] = Bulb("LIFX Mini WW US"),
                [114] = Bulb("LIFX Mini WW Intl"),
                [121] = Bulb("LIFX Downlight Intl"),
                [122] = Bulb("LIFX Downlight US"),
                [123] = Bulb("LIFX Color US"),
                [124] = Bulb("LIFX Colour Intl"),
                [125] = Bulb("LIFX White to Warm US"),
                [126] = Bulb("LIFX White to Warm Intl"),
                [127] = Bulb("LIFX White US"),
                [128] = Bulb("LIFX White Intl"),
                [129] = Bulb("LIFX Color US"),
                [130] = Bulb("LIFX Colour Intl"),
                [131] = Bulb("LIFX White To Warm US"),
                [132] = Bulb("LIFX White To Warm Intl"),
                [133] = Bulb("LIFX White US"),
                [134] = Bulb("LIFX White Intl"),
                [135] = Bulb("LIFX GU10 Color US"),
                [136] = Bulb("LIFX GU10 Colour Intl"),
                [163] = Bulb("LIFX A19 US"),
                [164] = Bulb("LIFX BR30 US"),
                [165] = Bulb("LIFX A19 Intl"),
                [166] = Bulb("LIFX BR30 Intl"),
                [167] = Bulb("LIFX Downlight"),
                [168] = Bulb("LIFX Downlight"),
                [169] = Bulb("LIFX A21 1600lm US"),
                [170] = Bulb("LIFX A21 1600lm Intl"),
                [175] = Bulb("LIFX PAR38 US"),
                [178] = Bulb("LIFX Downlight US"),
                [179] = Bulb("LIFX Downlight US"),
                [180] = Bulb("LIFX Downlight US"),
                [181] = Bulb("LIFX Color US"),
                [182] = Bulb("LIFX Colour Intl"),
                [187] = Bulb("LIFX Candle Color US"),
                [188] = Bulb("LIFX Candle Colour Intl"),
                [223] = Bulb("LIFX Downlight US"),
                [224] = Bulb("LIFX Downlight Intl"),
                [225] = Bulb("LIFX PAR38 INTL"),

                // ── Multizone strips ──────────────────────────────────────────
                // Products 31, 32 and 38 take every zone in one message since
                // firmware 2.77 of 2018, although products.json lists that as an
                // upgrade. The older message overflows them with sparse effects.
                [31]  = Multizone("LIFX Z"),
                [32]  = Multizone("LIFX Z"),
                [38]  = Multizone("LIFX Beam"),
                [117] = Multizone("LIFX Z US"),
                [118] = Multizone("LIFX Z Intl"),
                [119] = Multizone("LIFX Beam US"),
                [120] = Multizone("LIFX Beam Intl"),
                [141] = Multizone("LIFX Neon US"),
                [142] = Multizone("LIFX Neon Intl"),
                [143] = Multizone("LIFX String US"),
                [144] = Multizone("LIFX String Intl"),
                [161] = Multizone("LIFX Outdoor Neon US"),
                [162] = Multizone("LIFX Outdoor Neon Intl"),
                [203] = Multizone("LIFX String US"),
                [204] = Multizone("LIFX String Intl"),
                [205] = Multizone("LIFX Indoor Neon US"),
                [206] = Multizone("LIFX Indoor Neon Intl"),
                [213] = Multizone("LIFX Permanent Outdoor US"),
                [214] = Multizone("LIFX Permanent Outdoor Intl"),

                // ── Matrix devices (Tile chain, Candle, Path/Spot, Ceiling, Tube, Luna) ──
                [55]  = Matrix("LIFX Tile",                w: 8, h: 8),
                [57]  = Matrix("LIFX Candle",              w: 5, h: 6),
                [68]  = Matrix("LIFX Candle",              w: 5, h: 6),
                [137] = Matrix("LIFX Candle Color US",     w: 5, h: 6),
                [138] = Matrix("LIFX Candle Colour Intl",  w: 5, h: 6),
                [171] = Matrix("LIFX Round Spot US",       w: 1, h: 1),
                [173] = Matrix("LIFX Round Path US",       w: 1, h: 1),
                [174] = Matrix("LIFX Square Path US",      w: 1, h: 1),
                [176] = Matrix("LIFX Ceiling US",          w: 8, h: 8),
                [177] = Matrix("LIFX Ceiling Intl",        w: 8, h: 8),
                [185] = Matrix("LIFX Candle Color US",     w: 5, h: 6),
                [186] = Matrix("LIFX Candle Colour Intl",  w: 5, h: 6),
                [201] = Matrix("LIFX Ceiling 13x26\" US",  w: 8, h: 8),
                [202] = Matrix("LIFX Ceiling 13x26\" Intl",w: 8, h: 8),
                [215] = Matrix("LIFX Candle Color US",     w: 5, h: 6),
                [216] = Matrix("LIFX Candle Colour Intl",  w: 5, h: 6),
                [217] = Matrix("LIFX Tube US",             w: 8, h: 1),
                [218] = Matrix("LIFX Tube Intl",           w: 8, h: 1),
                [219] = Matrix("LIFX Luna US",             w: 8, h: 8),
                [220] = Matrix("LIFX Luna Intl",           w: 8, h: 8),
                [221] = Matrix("LIFX Round Spot Intl",     w: 1, h: 1),
                [222] = Matrix("LIFX Round Path Intl",     w: 1, h: 1),

                // ── Non-light products (relay switches; Chromatics doesn't drive these) ──
                [70]  = NonLight("LIFX Switch"),
                [71]  = NonLight("LIFX Switch"),
                [89]  = NonLight("LIFX Switch"),
                [115] = NonLight("LIFX Switch"),
                [116] = NonLight("LIFX Switch"),
            }.ToFrozenDictionary();

        /// <summary>Whether to ask the light for its zones. One we do not know may be a new strip.</summary>
        public static bool CanHaveZones(uint productId) => !_byId.TryGetValue(productId, out var info) || info.IsMultizone;

        public static ProductInfo GetOrDefault(uint productId) =>
            _byId.TryGetValue(productId, out var info) ? info : new ProductInfo($"LIFX (product {productId})");
    }
}
