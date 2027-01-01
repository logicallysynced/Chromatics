# Helpers and saved files

## Where user data lives

`FileOperationsHelper` reads and writes `layers`, `palette`, `effects` and `settings` as `.chromatics4` files in `%AppData%\Chromatics`. Never save next to the exe. The updater replaces that folder.

These files hold hours of a user's work:

- Write layer files through `WriteJsonAtomic`, so a crash mid-save leaves the old file intact.
- Load files from every earlier version. Missing fields get defaults.
- A newer file opened in an older build must not crash it. Reset values the build does not know.
- Keep a backup before any one-way migration.

## Layer file schema

Bump `schemaVersion` when a layer file can hold something new, including a new layer type that leaves the shape unchanged. The number is in three places and they must match:

- `MappingFileV3` in `Layers/MappingLayers.cs`
- `SaveLayerMappings` in `FileOperationsHelper.cs`
- `ExportLayerMappingsToPath` in `FileOperationsHelper.cs`

Add a line to the version history above `MappingFileV3`. `MappingLayers.SanitizeLayerTypeIndexes` resets unknown layer types on load and import.

Palette, effects and settings files have no schema number. When you rename a palette entry, add a migration and a test like `PaletteRenameMigrationTests`.

## Device ids

`DeviceHelper.GenerateDeviceGuid` hashes the device name with MD5 and `Encoding.Default`. Saved layers depend on that exact result, so leave both alone.

`Chromatics.Helpers.DeviceHelper` and `RGB.NET.Core.DeviceHelper` share a name. Write the full name when both are in scope.

## Other traps

- `LedKeyHelper` uses `FrozenDictionary`, which does not keep insertion order. Read from a normal dictionary when order matters.
- Use `NetworkFailureHelper.IsUnreachable` to recognise a device that did not answer.
