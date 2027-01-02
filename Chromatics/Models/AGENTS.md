# Data models

Plain data classes, mostly the ones saved to the user's files. Parent guide: [Chromatics](../AGENTS.md).

**Belongs here:** settings, palette and effect toggles, and small data carriers shared across folders.
**Does not belong here:** load, save and migration code ([Helpers](../Helpers/AGENTS.md)), view state ([ViewModels](../ViewModels/AGENTS.md)), records owned by one device provider ([Devices](../Extensions/RGB.NET/Devices/AGENTS.md)).

## Files

- `EffectTypesModel.cs`: on and off switches and options for effects, saved to `effects.chromatics4`.
- `KeyboardKeyModel.cs`: `KeyboardKey`, the label, LED id and size of one key on the virtual keyboard.
- `LoggerModel.cs`: the event arguments for one console line.
- `PaletteColorModel.cs`: every user colour with its default, saved to `palette.chromatics4`. Also the legacy XML palette shape.
- `SettingsModel.cs`: every app setting with its default, saved to `settings.chromatics4`.

## Rules

- Member names are the JSON keys. Renaming one drops the user's saved value unless you map the old key.
- Give every new member an initialiser. Older files do not have it.
- To rename a palette field, add a private setter-only property with `JsonProperty` for the old name, as the Umbral Duststorms entries do.
- Palette entries are public fields of type `ColorMapping`. Code finds them by reflecting over fields, so a property is not picked up.
- A palette change that must persist bumps `CurrentVersion`.
- Status effect display names match the in-game status names. Do not reword them.
- Weather field names are built from the game's weather names. Spell and pluralise them the same way.
