# Alienware AlienFX provider

Drives AlienFX lighting over HID without Alienware software: zone lighting and per-key keyboards. General provider rules are in the [parent guide](../AGENTS.md).

**Belongs here:** the AlienFX provider, its devices, key layout and update queue.
**Does not belong here:** HID report builders and device matching, which go in [Protocol](Protocol/AGENTS.md).

## Files

- `AlienwareAdoptedDevice.cs`: saved record of one device, with its dialect stored as a string.
- `AlienwareClientDefinition.cs`: runtime settings for one device: ids, dialect, light count, report length and HID path.
- `AlienwareDefaultKeymap.cs`: the LEDs of a per-key board with the lights under each, from the tables or as a guess in ANSI 104 order.
- `AlienwareDevice.cs`: lays out keys for per-key boards, or a `Custom1..N` grid for zones.
- `AlienwareDeviceInfo.cs`: device name and type. Zone hardware reports as a mainboard.
- `AlienwareDeviceMatcher.cs`: pairs saved devices with the HID interfaces present, each used once.
- `AlienwareKeyTables.cs`: light numbers of the keyboards where they are known, by product id.
- `AlienwareRGBDeviceProvider.cs`: opens adopted devices when they are plugged in, and names Alienware Command Center when it blocks the HID handle.
- `AlienwareUpdateQueue.cs`: sends changed lights using the frame sequence of the device's dialect.

## Rules

- Keep saved devices in order. Repeated names are numbered by position, and layers are stored under that name's id.
- `AlienwareDevice` and `AlienwareUpdateQueue` must have the same LEDs. Change both through `AlienwareDefaultKeymap`.
- Do not rename `AlienwareApiVersion` members. Settings store the name.
- A timeout is tried again. Any other failed write ends the connection, and the next search opens the device again.
- AlienFX cannot say what the lights show, so they keep the Chromatics colours after closing.
- Zone hardware with reports under 34 bytes speaks an older AlienFX version. It is skipped but still counted in the numbering.
- Keep the 30 Hz limit.
