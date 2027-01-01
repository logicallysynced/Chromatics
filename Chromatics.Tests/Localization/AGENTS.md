# Localization tests

Checks on keyboard layouts and locale files.

Parent: [tests guide](../AGENTS.md). Code under test: [Localization](../../Chromatics/Localization/AGENTS.md).

**Belongs here:** translation completeness and keyboard layout data.
**Does not belong here:** hotbar key name parsing, which is tested in [Helpers](../Helpers/AGENTS.md).

## Files

- `KeyLocalizationTests.cs`: every layout has keys, unknown layouts fall back to QWERTY, and QWERTY has no duplicate LEDs.
- `LocaleCompletenessTests.cs`: every listed locale has every key in `en.json`.

## Rules

- The locale list in `LocaleCompletenessTests` is written by hand. Add a new language to it.
- It reads the locale files from the source tree, found through `[CallerFilePath]`.
- It checks that keys exist, not that their values are translated.
