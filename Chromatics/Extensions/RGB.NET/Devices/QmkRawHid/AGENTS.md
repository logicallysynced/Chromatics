# QMK Raw HID provider

Drives QMK keyboards: per-key with the OpenRGB firmware module, or one colour through VIA. General provider rules are in the [parent guide](../AGENTS.md).

**Belongs here:** adoption records, layouts, devices, the provider and the update queue.
**Does not belong here:** HID commands and discovery, which go in [Protocol](Protocol/AGENTS.md).

## Files

- `QmkKeycodeMap.cs`: maps HID usage bytes to `LedId`.
- `QmkOwnLighting.cs`: what a keyboard showed before Chromatics, kept while it stays plugged in.
- `QmkRawHidAdoptedDevice.cs`: saved record of one board, matched by vendor id, product id and USB strings. Nothing reads its LED count, protocol and keymap key.
- `QmkRawHidClientDefinition.cs`: runtime settings for one board, plus the per-LED layout entry type.
- `QmkRawHidDevice.cs`: adds one LED per layout entry, or a single LED for VIA.
- `QmkRawHidDeviceInfo.cs`: device name, maker and type.
- `QmkRawHidProtocolMode.cs`: VIA only or OpenRGB, fixed at load.
- `QmkRawHidRGBDeviceProvider.cs`: opens adopted boards, builds layouts from firmware keycodes, handles hot-plug and holds the adoption filter.
- `QmkRawHidUpdateQueue.cs`: sends one VIA colour or the keys that changed, and puts the keyboard's own effect back.

## Rules

- A VIA keyboard has one LED, `Custom1`, because the firmware takes one colour for all keys. Saved layers use that id.
- A layout is used whole or not at all. Part of one gives the keys other ids and loses their layers.
- Never ask the firmware to save during painting. Keep `save: false`, or EEPROM wears out.
- Ask for the keyboard's own effect only once. One that is opened again after an error shows our effect.
- The direct effect is number 1, as in OpenRGB. Firmware that has it at another number accepts 1 as well, and its answers do not tell the two apart.
- Talk to the keyboard inside `_lock` and check `IsSilent` before each write, or a late frame lands on the restored effect.
- The firmware keeps the last colours after Chromatics closes, so the first frame sends every key.
- Keycodes arrive as one byte. The Keychron overrides rely on the LED's row to tell clashes apart.
