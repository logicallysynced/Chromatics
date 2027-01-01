# Saved devices

Keeps each user's layers on the right device when Chromatics moves from RGB.NET 3.2 to 4.0. Parent: [Helpers](../AGENTS.md).

Nothing calls this yet. Phase 4 of the migration connects it once the app runs on 4.0.

**Belongs here:** which saved layers belong to which physical device, and what 3.2 called its devices and lights.
**Does not belong here:** reading and writing files ([Helpers](../AGENTS.md)), the layer store ([Layers](../../Layers/AGENTS.md)), and the window that asks the user ([Dialogs](../../Views/Dialogs/AGENTS.md)).

## Files

- `DeviceLog.cs`: reads device names from the log, because layer files only hold a hash of each name.
- `DeviceMatcher.cs`: finds the layer id for each connected device, and works out what to ask the user.
- `DeviceRecords.cs`: the contents of `devices.chromatics4`.
- `FoundDevice.cs`: what 4.0 reports about a device, and the same device described the 3.2 way.
- `OldLights.cs`: which 4.0 light each saved 3.2 light id means.
- `OldNames.cs`: the name and type 3.2 gave each device.

## Order of calls

1. `FileOperationsHelper.BackUpUserFiles`. If it returns null, stop and leave the files alone.
2. `DeviceMatcher.Find` for every device, as it is found.
3. `MappingLayers.ConvertDevice` for each device whose id is not temporary, then save.
4. `DeviceMatcher.Settle` once every provider has loaded, and the window if `ShouldAsk`.
5. `FileOperationsHelper.SaveDeviceRecords`.

## Rules

- Names must match 3.2 exactly, including its quirks such as "Asus Asus Motherboard". They come from its source code, so check there before changing one.
- Never match a device silently on anything less than its exact old name.
- Do not save layers under an id while `IsTemporary` is true for it.
- `hardwareId` can hold a serial number or network address. `LogRedactor` removes it from support zips.
