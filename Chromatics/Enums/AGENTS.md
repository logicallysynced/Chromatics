# Shared enums

Enums used across the app, with the display metadata attached to their values. Parent guide: [Chromatics](../AGENTS.md).

**Belongs here:** enums that more than one folder uses or that are saved to user files.
**Does not belong here:** enums private to one device provider ([Devices](../Extensions/RGB.NET/Devices/AGENTS.md)) and attribute classes ([Extensions](../Extensions/AGENTS.md)).

## Files

- `DeviceLocalizationTypes.cs`: `KeyboardLocalization`, the supported keyboard layouts, and `KeyboardShape`, US or ISO.
- `LayerTypes.cs`: root layer kinds, the base, dynamic and effect layer types, and layer modes.
- `LoggerTypes.cs`: console message categories, each with its colour.
- `PaletteTypes.cs`: palette categories, nested in `Palette`, and the `TypeCount` the category list loops to.
- `SystemTypes.cs`: `Theme` and `Language` settings.

## Rules

- Saved files hold these numbers. Add new values at the end and never renumber.
- A layer file stores `layerTypeindex`, which is the dropdown position and is cast straight to the enum. Position and value must match.
- A new `DynamicLayerType` also goes at the end of `_dynamicLayerOrder` in `ViewModels/Mapping/LayerItemViewModel.cs`.
- A new base or dynamic type needs a processor registered in [Layers](../Layers/AGENTS.md).
- A new layer type needs a schema bump. See [Helpers](../Helpers/AGENTS.md).
- `LayerDisplay` names and descriptions are translation keys. Add them to every locale file.
- Every `LoggerTypes` value needs a `DefaultValue` colour. `Logger` reads it without a fallback.
- A new palette category raises `TypeCount`.
- A new `Language` needs its file name in `LocalizationService`.
