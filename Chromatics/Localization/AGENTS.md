# Localization

Translation lookup for the UI and the keyboard layout tables. Parent guide: [Chromatics](../AGENTS.md).

**Belongs here:** the translation service, the AXAML markup extension and per-layout key data.
**Does not belong here:** translated text, which lives in `Chromatics/locale`, and remapping of saved layers ([Layers](../Layers/AGENTS.md)).

## Files

- `KeyLocalization.cs`: virtual keyboard key lists and row and column grids for QWERTY, QWERTZ and AZERTY.
- `LocalizationService.cs`: loads the chosen locale JSON and looks up text. A missing key returns the key itself.
- `TrExtension.cs`: the `{loc:Tr}` AXAML extension, which updates text when the language changes.

## Adding text

Locale files are `en`, `de`, `es`, `fr`, `ja`, `ko` and `zh_CN`. Everything in `Chromatics/locale` ships with the app, so keep notes out of it.

1. Add the English text to `en.json` as both the key and the value.
2. Use it from AXAML with `{loc:Tr Key='...'}`, writing an apostrophe as `&apos;`. Use `LocalizationService.Instance["..."]` from code.
3. Add the key to every other locale file. The maintainer has a script for this that lives outside the repo.
4. Remove the old key from all files when you change or delete text.

`LocaleCompletenessTests` fails when a locale misses an English key. Edit the JSON as text, because rewriting a whole file buries the real change.

## Text that is not translated yet

- Confirmation dialogs built in code-behind, such as delete, reset and continue in the Mapping tab
- File picker titles for import, export and log saving
- Version, progress and failure text in `UpdateDialog`
- File picker titles in the Mapping, Palette and Settings tabs, and the palette import error
- The tray menu in `App.axaml`, because native menus do not accept the binding

## Rules

- `SetLanguage` raises `PropertyChanged` for live bindings, so call it on the UI thread.
- Text read once in code does not follow a language change. A view model that caches it must watch `Version`.

## Keyboard layouts

Key sizes are those of a full-size keyboard. One key unit is 35: a width of 30 plus 5 of padding, so a key of 1.5 units is 47.5 wide. Change all three lists together. `GetIsoKeys` turns a list into the ISO shape.

Saved layers store LED ids, so changing the layout has to remap them. QWERTY is the pivot, and the QWERTZ and AZERTY tables swap keys in pairs. Applying one twice must return the original key.

- The remap table is `_layoutSwapsFromQwerty` in `Layers/MappingLayers.cs`. Keep it in step with the grid swaps here.
- Keep the derived grids lazy. `QWERTY_Grid` is declared after them, so an eager initialiser would read null.
- `GetLocalizedKeys` returns the shared list. Do not change it or its keys.

Hotbar key names come from the game in the client's language. `HotbarModifierParser` in [Helpers](../Helpers/AGENTS.md) has to know each language's words for Ctrl, Alt and Shift.
