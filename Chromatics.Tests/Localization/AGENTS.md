# Localization tests

Checks on keyboard layouts and locale files.

Parent: [tests guide](../AGENTS.md). Code under test: [Localization](../../Chromatics/Localization/AGENTS.md).

**Belongs here:** translation completeness and keyboard layout data.
**Does not belong here:** hotbar key name parsing, which is tested in [Helpers](../Helpers/AGENTS.md).

## Files

- `KeyLocalizationTests.cs`: every layout has keys and no light twice, unknown layouts fall back to QWERTY, and effects reach the ISO keys.
- `LocaleCompletenessTests.cs`: every locale has exactly the keys in `en.json` with the same placeholders, and `en.json` has every text the app asks for.

## Rules

- The locale list in `LocaleCompletenessTests` is written by hand. Add a new language to it.
- It reads the locale files from the source tree, found through `[CallerFilePath]`.
- It checks that keys exist, not that their values are translated.
- It finds keys written as `{loc:Tr Key=...}` or `Instance["..."]`. A key passed through a variable is not checked.
