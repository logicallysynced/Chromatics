# EVision keyboard provider

Drives keyboards with the shared EVision firmware, sold under several brands. It adopts every one it finds. General provider rules are in the [parent guide](../AGENTS.md).

**Belongs here:** the EVision provider, device and update queue.
**Does not belong here:** the model table, discovery and reports, which go in [Protocol](Protocol/AGENTS.md).

## Files

- `EVisionClientDefinition.cs`: ids, names and HID path for one keyboard.
- `EVisionDevice.cs`: one `Custom` LED per populated matrix cell, numbered by firmware slot.
- `EVisionDeviceInfo.cs`: device name, maker and type.
- `EVisionRGBDeviceProvider.cs`: opens all detected keyboards, handles hot-plug and reads the hidden update rate setting.
- `EVisionUpdateQueue.cs`: patches a 378-byte frame, sends it only when it changed and waits for each ACK.
- `EVisionUpdateTrigger.cs`: paces the queue, 10 Hz by default.

## Rules

- **Every frame writes the keyboard's flash.** Keep the unchanged-frame check. Never add a timed resend or keep-alive.
- Do not raise the 10 Hz default. The setting is capped at 30 Hz.
- Read the 64-byte ACK after each report before writing the next.
- A failed write or ACK timeout stops the queue until the device is recreated.
- LED ids are `Custom1 + slot` because the physical key at each slot differs by model.
- The provider owns the `HidStream`s and disposes them on unplug and in `Dispose`.
