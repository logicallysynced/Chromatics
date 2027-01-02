# Saved device tests

Tests that an update to RGB.NET 4.0 keeps layers on the right device.

Parent: [helper tests](../AGENTS.md). Code under test: [saved devices](../../../Chromatics/Helpers/SavedDevices/AGENTS.md).

**Belongs here:** old names, old light ids, device matching, and the files that store them.
**Does not belong here:** the matching window's state, which goes in [ViewModels](../../ViewModels/AGENTS.md).

## Files

- `DamagedFilesTests.cs`: unreadable files are kept, imports only replace the devices in the file, and the palette migration keeps the user's colours.
- `DeviceLogTests.cs`: device names found in the log.
- `DeviceMatcherTests.cs`: automatic matches, questions, answers, and a second start that changes nothing.
- `DeviceUpgradeTests.cs`: whole launches, from the files 4.4 left to the ones 4.0 writes.
- `FoundDevicesTests.cs`: what is read from each vendor's device info.
- `OldLightsTests.cs`: light ids that changed, per provider.
- `OldNamesTests.cs`: names and device types as 3.2 reported them.
- `SavedFilesTests.cs`: converting layers once, going back to 4.4, importing and exporting, the backup, and redaction.

## Rules

- Expected names come from the 3.2 source code. Do not change one to make a test pass.
