# QMK Raw HID provider

Drives QMK keyboards: per-key with the OpenRGB firmware module, or one colour through VIA. General provider rules are in the [parent guide](../AGENTS.md).

**Belongs here:** adoption records, layouts, devices, the provider and the update queue.
**Does not belong here:** HID commands and discovery, which go in [Protocol](Protocol/AGENTS.md).

## Files

- `QmkKeycodeMap.cs`: maps keycap labels and HID usage bytes to `LedId`.
- `QmkKeymapFetcher.cs`: reads the embedded `qmk_keymap_data.json` keycap labels and can merge them into a layout.
- `QmkRawHidAdoptedDevice.cs`: saved record of one board, matched by vendor id, product id and USB strings.
- `QmkRawHidClientDefinition.cs`: runtime settings for one board, plus the per-LED layout entry type.
- `QmkRawHidDevice.cs`: adds one LED per layout entry, or a single LED when there is none.
- `QmkRawHidDeviceInfo.cs`: device name, maker and type.
- `QmkRawHidProtocolMode.cs`: VIA only or OpenRGB, fixed at load.
- `QmkRawHidRGBDeviceProvider.cs`: opens adopted boards, builds layouts from firmware keycodes, handles hot-plug and holds the adoption filter.
- `QmkRawHidUpdateQueue.cs`: sends a VIA colour or changed LED chunks, and restores the prior OpenRGB mode.
- `QmkRawHidUpdateTrigger.cs`: paces the queue at 30 Hz.

## Rules

- A VIA keyboard exposes the full QWERTY grid so keyboard layers paint it. Keep the extra `Custom1` for older saved layers.
- Never ask the firmware to save during painting. Keep `save: false`, or EEPROM wears out.
- Write inside `_lock` or check `_shuttingDown` before each write. The provider disposes the stream on shutdown.
- Keycodes arrive as one byte. The Keychron overrides rely on the LED's row to tell clashes apart.
- `qmk_keymap_data.json` is generated. Do not edit it by hand.
