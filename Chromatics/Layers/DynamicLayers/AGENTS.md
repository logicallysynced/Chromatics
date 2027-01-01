# Dynamic layers

Processors that paint the keys the user chose, mostly from live game data. Read the [layers guide](../AGENTS.md) first.

**Belongs here:** one processor for each `DynamicLayerType`.
**Does not belong here:** backgrounds ([BaseLayers](../BaseLayers/AGENTS.md)), whole-device effects ([EffectLayers](../EffectLayers/AGENTS.md)), the keyboard hook ([Core](../../Core/AGENTS.md)), hotbar modifier parsing ([Helpers](../../Helpers/AGENTS.md)).

## Files

- `BattleStance.cs`: one colour in combat and another out of it.
- `Black.cs`: holds the chosen keys black, to mask lower layers.
- `Castbar.cs`: your own cast progress.
- `EnmityTracker.cs`: your enmity on the target. Fade mode paints one tier colour instead of blending.
- `ExperienceTracker.cs`: current job's experience against the game's level table. The level cap of 100 is hard coded.
- `FocusTargetCastbar.cs`: focus target's cast progress.
- `FocusTargetHP.cs`: focus target's HP, coloured by combat and aggression state.
- `Highlight.cs`: the palette highlight colour.
- `HPTracker.cs`: your HP, with a critical colour below the threshold in settings.
- `JobClassesHighlight.cs`: colour by current job, using the highlight palette.
- `JobGaugeA.cs`: first gauge resource, one switch case per job.
- `JobGaugeB.cs`: second gauge resource, one switch case per job.
- `JobGaugeC.cs`: third gauge resource, for the jobs that have one.
- `JobGaugeResponse.cs`: a gauge value with its range and colours, for the three gauges.
- `Keybinds.cs`: hotbar action state on keyboard keys, following held Ctrl, Alt and Shift.
- `MPTracker.cs`: MP, or CP for crafters and GP for gatherers.
- `ReactiveWeatherHighlight.cs`: current weather colour on the chosen keys.
- `TargetCastbar.cs`: target's cast progress.
- `TargetHP.cs`: target's HP, coloured by combat and aggression state.

## Rules

- Bars use `GetLedSortedArray`, which follows the order in `layer.deviceLeds`. `GetLedArray` returns device order.
- Bars support `Interpolate` and `Fade`. Drop the old groups when `layer.layerModes` changes.
- Processors are shared by all layers of their type. Keep groups and brushes per `layerID`.
- Include `layer.requestUpdate` in every rebuild test. The old groups are gone, so an unchanged value would leave the keys unpainted.
- With `allowBleed`, empty cells are transparent. Without it, paint the empty colour.
- With no target, paint the empty bar. Returning early lets the background show through.
- A disabled layer detaches its groups instead of painting black.
- The game loop re-attaches every registered group each tick to keep it above the background. Register all of them.
- Add a new highlight-style type to the highlight check in `GameController`, or raid highlights skip it.
- A job change in a game patch can touch the `ReturnJobGauge` switch in all three gauge files.
- Weather colours are found by field name, `Weather<Name>Highlight` in `PaletteColorModel`.

## Adding one

Follow the steps in the [layers guide](../AGENTS.md).
