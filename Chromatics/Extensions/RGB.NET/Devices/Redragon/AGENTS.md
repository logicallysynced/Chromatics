# Redragon mouse provider

Drives single-zone Redragon mice over HID feature reports. It adopts every one it finds. General provider rules are in the [parent guide](../AGENTS.md).

**Belongs here:** the mouse provider, device and update queue.
**Does not belong here:** the model table, discovery and reports, which go in [Protocol](Protocol/AGENTS.md). Redragon keyboards go in [EVision](../EVision/AGENTS.md).

## Files

- `RedragonClientDefinition.cs`: ids, names and HID path for one mouse.
- `RedragonDevice.cs`: one `LedId.Mouse1` LED.
- `RedragonDeviceInfo.cs`: device name, maker and type.
- `RedragonRGBDeviceProvider.cs`: opens all detected mice, handles hot-plug and reads the hidden update rate setting.
- `RedragonUpdateQueue.cs`: sets profile and static mode once, then writes and commits changed colours.

## Rules

- Keep the 15 Hz default. Each commit dips the LED output, and faster rates flicker.
- Send profile 0 and static mode before colours, or a firmware animation overrides them.
- A timeout is tried again. Any other failed write ends the connection, and the next search opens the mouse again.
- The mouse cannot say which effect it shows, so it keeps the Chromatics colour after closing.
