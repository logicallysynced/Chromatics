# Saved devices

Keeps each user's layers on the right device when Chromatics moves from RGB.NET 3.2 to 4.0. Parent: [Helpers](../AGENTS.md).

`RGBController` runs it, and gets every device's id from it.

**Belongs here:** which saved layers belong to which physical device, and what 3.2 called its devices and lights.
**Does not belong here:** reading and writing files ([Helpers](../AGENTS.md)), the layer store ([Layers](../../Layers/AGENTS.md)), and the window that asks the user ([Dialogs](../../Views/Dialogs/AGENTS.md)).

## Files

- `DeviceLog.cs`: reads device names from the log, because layer files only hold a hash of each name.
- `DeviceMatcher.cs`: finds the layer id for each connected device, and works out what to ask the user.
- `DeviceRecords.cs`: the contents of `devices.chromatics4`.
- `DeviceUpgrade.cs`: runs the whole upgrade as devices are found.
- `FoundDevice.cs`: what 4.0 reports about a device, and the same device described the 3.2 way.
- `FoundDevices.cs`: fills in a `FoundDevice` from a live device.
- `OldLights.cs`: which 4.0 light each saved 3.2 light id means.
- `OldNames.cs`: the name and type 3.2 gave each device.

## How to use it

`RGBController` creates one `DeviceUpgrade` after `MappingLayers.LoadMappings`. It owns the order of every step: back up, match, convert, save the layers, then save the records.

1. Call `Add` for every device as it is found, before it gets default layers, and again when its lights change. Use the id it returns. Any thread may call it.
2. Once every provider has loaded, open the window if `ShouldAsk`. Pass its choices to `Answer`, or call `AskLater`.
3. `Answer` returns the devices whose id changed. Move anything else stored under the old id.

## Rules

- Names must match 3.2 exactly, including its quirks such as "Asus Asus Motherboard". They come from its source code, so check there before changing one.
- Never match a device silently on anything less than its exact old name. Only spaces may differ.
- A new device gets its own id straight away. It stays `isNew`, so the user can still give it another device's layers from Settings.
- A device is converted once. `MappingLayers` keeps the list in the layer file, with a marker in `disabledDevices` that survives a save by 4.4.
- Nanoleaf light ids move whenever the wall changes. `panelOrders` in the layer file says which panel each id means.
- Devices of our own providers are never converted, because they kept the light ids of 4.4. They are not marked either, so RGB.NET's own provider can take one over and convert it then. Dynamic Lighting keyboards are the exception, because their keys moved from letter to place.
- A device of ours that gets other lights reports its old ones as `EarlierLights`. Layers that covered all of them then cover all the new ones, once.
- Read vendor types in `FoundDevices` in a method per vendor. App Control can block one library and must not take the others with it.
- Keep the provider name options at their defaults. Hardware ids start with them.
- `hardwareId` can hold a serial number or network address. `LogRedactor` removes it from support zips.
