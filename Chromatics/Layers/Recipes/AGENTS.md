# Effect recipes

The list of raid and weather effects. The app plays effects from it, and the [decorator harness](../../../Chromatics.DecoratorHarnessUI/AGENTS.md) shows the same list. Read the [layers guide](../AGENTS.md) first.

**Belongs here:** which effect plays for a fight or weather, its settings, and where its colours come from.
**Does not belong here:** when an effect starts ([EffectLayers](../EffectLayers/AGENTS.md)), the animations ([Decorators](../../Extensions/RGB.NET/Decorators/AGENTS.md)), palette entries ([Models](../../Models/AGENTS.md)).

## Files

- `EffectCatalog.cs`: the shape of a raid and a weather entry, the lookups, and gradients that several entries share.
- `EffectRecipe.cs`: builds an effect and puts it on a group.
- `RaidEffects.cs`: every fight.
- `WeatherEffects.cs`: every weather animation.

## Rules

- Effects are tuned by ear to the music of each fight. Do not change one without the maintainer's word. `Chromatics.Tests/Layers/EffectCatalog.txt` holds every setting and colour, and a test compares it with the catalog.
- `Build` is an expression, so the harness can list its settings and print the code. Write every argument, also optional ones, and no named arguments. The compiler insists on it.
- `c.Leds / 6` in an expression follows the device. A plain number is the same on every device.
- Effects that move a gradient need a `GradientShape`. Colour 0 is the base and 1 is the first highlight.

## Adding a fight

1. Add the colours to `PaletteColorModel`, with one for highlighted keys.
2. Add an entry to `RaidEffects.cs`, using the English zone name from `GameHelper.GetZoneNameById`.
3. If the effect changes with the music, set `FollowsMusic` on every entry of the zone. Set `BgmId` on all but the one for any other music.
4. Put any start or transition delay for the zone in `RaidEffectState`.
5. Add it to `EffectCatalog.txt`. The failing test shows the text.

## Adding a weather

1. Add the colours to `PaletteColorModel` and the switch to `EffectTypesModel` and the Effects tab.
2. Add an entry to `WeatherEffects.cs`. Set `Zone` if it belongs to one zone.
3. Add it to `EffectCatalog.txt`, as for a fight.
