# Localization

Translation lookup for the UI and the keyboard layout tables. Parent guide: [Chromatics](../AGENTS.md).

**Belongs here:** the translation service, the AXAML markup extension and per-layout key data.
**Does not belong here:** translated text, which lives in `Chromatics/locale`, and remapping of saved layers ([Layers](../Layers/AGENTS.md)).

## Files

- `KeyLocalization.cs`: virtual keyboard key lists for QWERTY, QWERTZ and AZERTY, and the row and column grid they share.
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
- Theme, layer mode, palette entry and palette category names, and layer names in the Copy layers window
- The log collection dialogs and the crash window
- The tray menu in `App.axaml`, because native menus do not accept the binding

## Rules

- `SetLanguage` raises `PropertyChanged` for live bindings, so call it on the UI thread.
- Text read once in code does not follow a language change. A view model that caches it must watch `Version`.

## Keyboard layouts

Key sizes are those of a full-size keyboard. One key unit is 35: a width of 30 plus 5 of padding, so a key of 1.5 units is 47.5 wide. Change all three lists together. `GetIsoKeys` turns a list into the ISO shape. The grid has no place for the two extra ISO keys, and the last seven keys of QWERTY differ from the other two lists.

A `LedId` names a place on a US keyboard, not the printed letter. The key left of W's place is `Keyboard_Q` on every layout, and an AZERTY list labels it "A". So all layouts share `QWERTY_Grid`, and a key keeps its light when the layout changes.

- `MovedKeyName` gives the letter printed on a key that differs from QWERTY. Keep it in step with the lists.
- Highlight and Keybinds layers follow letters, so a layout change offers to remap them. The table is `_layoutSwapsFromQwerty` in `Layers/MappingLayers.cs`. It swaps keys in pairs, and applying it twice must return the original key.
- `GetLocalizedKeys` returns the shared list. Do not change it or its keys.

Hotbar key names come from the game in the client's language. `HotbarModifierParser` in [Helpers](../Helpers/AGENTS.md) has to know each language's words for Ctrl, Alt and Shift.
