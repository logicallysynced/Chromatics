# View model tests

Tests for view models outside the Mapping tab.

Parent: [tests guide](../AGENTS.md). Code under test: [view models](../../Chromatics/ViewModels/AGENTS.md).

**Belongs here:** view model behaviour that needs no window.
**Does not belong here:** Mapping tab view model tests, which go in [Mapping](../Mapping/AGENTS.md).

## Files

- `DeviceToggleItemTests.cs`: a provider toggle reverts when enabling or disabling fails or is refused, and ends off when turned off during a slow enable.
- `DeviceToggleListTests.cs`: every provider has one tile, what turning one on and off saves and loads, and which messages it shows.
- `GameVersionNoticeTests.cs`: picking Chinese or Korean shows the message about those versions of FFXIV.
- `MatchDevicesDialogViewModelTests.cs`: preselected, unanswered and repeated choices in the device matching window.
- `PaletteViewModelTests.cs`: the search looks inside the chosen category and keeps the selection.

## Rules

- The test delegates finish synchronously, so the toggle is settled right after `IsEnabled` is set. A delegate that yields needs an explicit wait.
