# Dynamic layers

Processors that paint the keys the user chose, mostly from live game data. Read the [layers guide](../AGENTS.md) first.

**Belongs here:** one processor for each `DynamicLayerType`.
**Does not belong here:** backgrounds ([BaseLayers](../BaseLayers/AGENTS.md)), whole-device effects ([EffectLayers](../EffectLayers/AGENTS.md)), the keyboard hook ([Core](../../Core/AGENTS.md)), hotbar modifier parsing ([Helpers](../../Helpers/AGENTS.md)).

## Files

- `BattleStance.cs`: one colour in combat and another out of it.
- `Black.cs`: holds the chosen keys black, to mask lower layers.
- `Castbar.cs`: your own cast progress.
- `EnmityTracker.cs`: your enmity on the target. Each tier has its own colour.
- `ExperienceTracker.cs`: current job's experience against the game's level table. The level cap of 100 is hard coded.
- `Highlight.cs`: the palette highlight colour.
- `HPTracker.cs`: your HP, with a critical colour below the threshold in settings.
- `JobClassesHighlight.cs`: colour by current job, using the highlight palette.
- `JobGauge.cs`: base class of the three gauge layers, with the rounding they share.
- `JobGaugeA.cs`: first gauge resource, one switch case per job.
- `JobGaugeB.cs`: second gauge resource, one switch case per job.
- `JobGaugeC.cs`: third gauge resource, for the jobs that have one.
- `Keybinds.cs`: hotbar action state on keyboard keys, following held Ctrl, Alt and Shift.
- `MPTracker.cs`: MP, or CP for crafters and GP for gatherers.
- `ReactiveWeatherHighlight.cs`: current weather colour on the chosen keys.
- `TargetBar.cs`: HP and cast progress of the target and the focus target. HP is coloured by combat and aggression state.

## Rules

- A bar derives from `BarProcessor` and returns a `BarValue`. Return null when the game could not tell, and `BarValue.Nothing` when there is nothing to show, such as a job without the gauge.
- With no target, return an empty value. Null would leave the last target on the keys.
- `BarRounding` decides what a value between two keys lights. Gauges round up so the last stack shows, and HP keeps one key until zero.
- Bars support `Interpolate` and `Fade`, and paint nothing in mode None.
- Keys light in the order of the numbers in `layer.deviceLeds`, which the Mappings tab shows. `GetLedArray` returns device order.
- With `allowBleed`, empty cells are transparent. Without it, they get the empty colour.
- Processors are shared by all layers of their type. Keep groups and brushes per `layerID`.
- A disabled layer detaches its groups instead of painting black.
- Add a new highlight-style type to the highlight check in `GameController`, or raid highlights skip it.
- A game patch can change a job's gauge. Update the switch in the gauge files, the help text in `LayerItemViewModel` and the table in `JobGaugeLayerTests`.
- `Keybinds.cs` knows commands by the kind and row of the hotbar slot, because names depend on the language. The game can move the kind numbers in a patch.
- Weather colours are found by field name, `Weather<Name>Highlight` in `PaletteColorModel`.

## Adding one

Follow the steps in the [layers guide](../AGENTS.md).
