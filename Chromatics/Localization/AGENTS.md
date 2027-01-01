# Localization

Locale files live in `Chromatics/locale`: `en`, `de`, `es`, `fr`, `ja`, `ko` and `zh_CN`. Everything in that folder ships with the app, so keep notes out of it.

## Adding text

1. Add the English text to `en.json` as both the key and the value.
2. Use it from AXAML with `{loc:Tr Key='...'}`, writing an apostrophe as `&apos;`. Use `LocalizationService.Instance["..."]` from code.
3. Add the key to every other locale file. The maintainer has a script for this that lives outside the repo.
4. Remove the old key from all files when you change or delete text.

`LocaleCompletenessTests` fails when a locale misses an English key. Edit the JSON as text, because rewriting a whole file buries the real change.

## Text that is not translated yet

- Confirmation dialogs built in code-behind, such as delete, reset and continue in the Mapping tab
- Download progress in `UpdateDialog`
- The tray menu in `App.axaml`, because native menus do not accept the binding

## Keyboard layouts

`KeyLocalization` holds the key grids. Saved layers store LED ids, so changing the layout has to remap them. QWERTY is the pivot, and the QWERTZ and AZERTY tables swap keys in pairs. Applying one twice must return the original key.

Hotbar key names come from the game in the client's language. `HotbarModifierParser` has to know each language's words for Ctrl, Alt and Shift.
