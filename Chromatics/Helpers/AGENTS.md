# Helpers and saved files

Shared logic with no better home, including everything that reads and writes user data. Parent guide: [Chromatics](../AGENTS.md). Child guide: [Saved devices](SavedDevices/AGENTS.md).

**Belongs here:** file formats and migrations, conversions, lookup tables and small static utilities used across folders.
**Does not belong here:** app lifetime services ([Core](../Core/AGENTS.md)), data classes ([Models](../Models/AGENTS.md)), key grids and translation ([Localization](../Localization/AGENTS.md)).

## Files

- `AssemblyLoadGuard.cs`: runs code that may load a blocked DLL and turns the load failure into console guidance.
- `BackgroundFaultPolicy.cs`: decides which off-thread exceptions are harmless. Every member of an aggregate must be.
- `ClipboardHelper.cs`: flushes the OLE clipboard so copied text survives the process exiting.
- `ColorHelper.cs`: converts between `System.Drawing` and RGB.NET colours and interpolates in HSL. Alpha 0 becomes opaque.
- `CustomComparers.cs`: the integer comparer that orders layers by z-index.
- `DefaultLayoutInference.cs`: invents LEDs for keyboards and headsets that report none.
- `DelayedSave.cs`: saves once after a burst of changes, such as a dragged slider. `App.Quit` writes what is still waiting.
- `DeviceHelper.cs`: derives a device GUID from its name. A device that shows one name and saves under another implements `IIdentityNamed`.
- `DictionaryConverter.cs`: Newtonsoft converter that reads enum-keyed dictionaries. It never writes.
- `FileOperationsHelper.cs`: loads, saves, migrates, imports and exports the `.chromatics4` files.
- `GameHelper.cs`: job categories, job palette colours and zone names.
- `HidCapabilities.cs`: usage and report sizes of a HID interface, read without claiming it.
- `HidControl.cs`: reads and writes HID reports through the control endpoint, which HidSharp has no call for.
- `HotbarModifierParser.cs`: reads Ctrl, Alt and Shift from the game's keybind hints in each client language.
- `LayerCopier.cs`: copies layers between devices. Replaces the target's base or effect layer.
- `LedKeyHelper.cs`: LED id to key name tables, LED lists per device type and default keys for new layers.
- `LogCollectionHelper.cs`: zips logs, system details and config files for a support request.
- `LogRedactor.cs`: strips device keys, hardware ids and the user folder from support zips. Add new secret fields here.
- `LogitechLayoutFixup.cs`: gives Logitech keyboard LEDs real positions, which the provider lacks.
- `MathHelper.cs`: interpolation, percentage and clamp.
- `NetworkFailureHelper.cs`: recognises a network device that did not answer.
- `SystemHelpers.cs`: reads the Windows dark mode setting.
- `TaskHelper.cs`: looks at the error of a task that nobody waits for any longer.
- `TextHelper.cs`: fills `{name}` placeholders in layer help text.
- `UpdateService.cs`: checks and applies Velopack updates. Portable builds skip it.
- `VersionHelper.cs`: the version string shown to users.
- `WindowsStartup.cs`: the registry entry that starts Chromatics with Windows.

## Where user data lives

`FileOperationsHelper` keeps `layers`, `palette`, `effects`, `settings` and `devices` as `.chromatics4` files in `%AppData%\Chromatics`. Never save next to the exe. The updater replaces that folder.

These files hold hours of a user's work:

- Write them through `WriteJsonAtomic`, so a crash mid-save leaves the old file intact. Exports of layer files use it too.
- Load files from every earlier version. Missing fields get defaults.
- A file that cannot be read is renamed to `<name>_unreadable_<date>`, never overwritten. `LoadOrSetAside` does this.
- A newer file opened in an older build must not crash it. Reset values the build does not know.
- Call `BackUpUserFiles` before any one-way migration, and only when there is something to convert. Stop if it returns null. Layer files that change on load use `CreateLayersBackup` instead.
- `SetConfigDirectoryOverride` is for tests, and cannot be undone. The test project calls it before the first test, so no test reaches real user files.

## Layer file schema

Bump `schemaVersion` when a layer file can hold something new, including a new layer type that leaves the shape unchanged. The number is `MappingFileV3.CurrentSchema` in `Layers/MappingLayers.cs`, for both saving and exporting. Users go back to 4.4 and forward again, so today's file must load there and survive a save.

Add a line to the version history above `MappingFileV3`. `SanitizeLayerTypeIndexes` in `MappingLayers` resets unknown layer types on load and import.

Palette, effects and settings have no `schemaVersion`. `devices.chromatics4` has one, always 1, and nothing reads it yet. The palette has `PaletteColorModel.CurrentVersion`, which triggers a re-save on load. When you rename a palette entry, add a migration and a test like `PaletteRenameMigrationTests`.

## Other traps

- `GenerateDeviceGuid` uses MD5 over `Encoding.Default`. Saved layers depend on that exact result.
- `Chromatics.Helpers.DeviceHelper` and `RGB.NET.Core.DeviceHelper` share a name. Write the full name when both are in scope.
- `LedKeyHelper` uses `FrozenDictionary`, which does not keep insertion order. Read the plain dictionary when order matters.
