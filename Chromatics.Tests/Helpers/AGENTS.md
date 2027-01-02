# Helper tests

Tests for shared helpers, saved file handling and error classification.

Parent: [tests guide](../AGENTS.md). Child guide: [Saved devices](SavedDevices/AGENTS.md). Code under test: [Helpers](../../Chromatics/Helpers/AGENTS.md).

**Belongs here:** tests of helper classes and of how saved files load and migrate.
**Does not belong here:** layer store tests, which go in [Mapping](../Mapping/AGENTS.md); palette coverage of game data, which goes in [Models](../Models/AGENTS.md).

## Files

- `AssemblyLoadGuardTests.cs`: blocked DLL errors are recognised however they are wrapped.
- `BackgroundFaultPolicyTests.cs`: which background errors are harmless and which still count as crashes.
- `ColorHelperTests.cs`: colour conversion round trips and interpolation end points.
- `CustomComparersTests.cs`: layer order comparer.
- `DelayedSaveTests.cs`: a burst of changes is saved once, and waiting changes are saved on exit.
- `EnumExtensionsTests.cs`: display names and attribute lookup on enums.
- `FileOperationsHelperTests.cs`: which JSON counts as a layer file.
- `FileOperationsMigrationTests.cs`: renaming version 3 files and moving data from the exe folder to AppData.
- `HotbarModifierParserTests.cs`: the game's words for Ctrl, Alt and Shift in each language.
- `LayerCopierTests.cs`: default LED mapping when copying layers between devices.
- `LedKeyHelperTests.cs`: conversion between LED ids and hotbar key names, and key lists per device type.
- `LogRedactorTests.cs`: support zips lose device keys and the user folder.
- `MathHelperTests.cs`: clamp, percentage and linear interpolation.
- `NetworkFailureHelperTests.cs`: which errors mean a network device is unreachable.
- `PaletteCompatibilityTests.cs`: palettes from older and newer builds, unique status names and display name fixes.
- `UpdateNotesTests.cs`: trimming release notes to one version's section.
- `WindowsStartupTests.cs`: the startup entry and the one-time repair of the two swapped switches.

## Rules

- File tests make their own temp folder, pass it in, and delete it in `Dispose`.
- The strings in `HotbarModifierParserTests` are the game's own spellings. Do not correct them.
