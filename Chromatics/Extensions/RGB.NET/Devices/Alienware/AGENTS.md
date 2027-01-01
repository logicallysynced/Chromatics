# Alienware AlienFX provider

Drives AlienFX lighting over HID without Alienware software: zone lighting and per-key keyboards. General provider rules are in the [parent guide](../AGENTS.md).

**Belongs here:** the AlienFX provider, its devices, key layout and update queue.
**Does not belong here:** HID report builders and device matching, which go in [Protocol](Protocol/AGENTS.md).

## Files

- `AlienwareAdoptedDevice.cs`: saved record of one device, with its dialect stored as a string.
- `AlienwareClientDefinition.cs`: runtime settings for one device: ids, dialect, light count, report length and HID path.
- `AlienwareDefaultKeymap.cs`: guessed ANSI 104 order for per-key boards, with extra lights as `Custom` ids.
- `AlienwareDevice.cs`: lays out keys for per-key boards, or a `Custom1..N` grid for zones.
- `AlienwareDeviceInfo.cs`: device name and type. Zone hardware reports as a mainboard.
- `AlienwareDeviceMatcher.cs`: pairs saved devices with the HID interfaces present, each used once.
- `AlienwareRGBDeviceProvider.cs`: opens adopted devices and names Alienware Command Center when it blocks the HID handle.
- `AlienwareUpdateQueue.cs`: sends changed lights using the frame sequence of the device's dialect.
- `AlienwareUpdateTrigger.cs`: paces the queue at 30 Hz.

## Rules

- Keep saved devices in order. Repeated names are numbered by position, and layers are stored under that name's id.
- `AlienwareDevice` and `AlienwareUpdateQueue` must map lights in the same order. Change both through `AlienwareDefaultKeymap`.
- Do not rename `AlienwareApiVersion` members. Settings store the name.
- There is no hot-plug. Devices are opened only when the provider loads.
- A failed HID write stops the queue. Only a new device object restarts it.
- The provider owns the `HidStream`s and disposes them after gating every queue.
