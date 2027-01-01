# View model tests

Tests for view models outside the Mapping tab.

Parent: [tests guide](../AGENTS.md). Code under test: [view models](../../Chromatics/ViewModels/AGENTS.md).

**Belongs here:** view model behaviour that needs no window.
**Does not belong here:** Mapping tab view model tests, which go in [Mapping](../Mapping/AGENTS.md).

## Files

- `DeviceToggleItemTests.cs`: a provider toggle reverts when enabling or disabling fails or is refused.
- `DeviceToggleListTests.cs`: every provider has one tile, and which tiles warn about Dynamic Lighting.
- `MatchDevicesDialogViewModelTests.cs`: preselected, unanswered and repeated choices in the device matching window.

## Rules

- The test delegates finish synchronously, so the toggle is settled right after `IsEnabled` is set. A delegate that yields needs an explicit wait.
