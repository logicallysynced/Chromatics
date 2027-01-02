# Yeelight provider

Drives Yeelight bulbs and strips over the LAN, one colour per light element. General provider rules are in the [parent guide](../AGENTS.md).

**Belongs here:** adoption records, the model table, devices, the provider and the update queue.
**Does not belong here:** TCP commands and SSDP discovery, which go in [Protocol](Protocol/AGENTS.md).

## Files

- `YeelightAdoptedDevice.cs`: saved record of one light, keyed by its SSDP id.
- `YeelightClientDefinition.cs`: runtime settings for one light, with capability checks from its `support` list.
- `YeelightDevice.cs`: one LED for the main light, a second for a background light.
- `YeelightDeviceInfo.cs`: device name and type from the model table.
- `YeelightModelCatalog.cs`: display name and device type by model string, with a bulb fallback.
- `YeelightRGBDeviceProvider.cs`: refreshes addresses, connects, reads what the light shows, tries Music Mode and opens lost lights again.
- `YeelightUpdateQueue.cs`: sends colour and brightness per channel, skips repeats, and puts the light back to how it was.

## Rules

- Without Music Mode a bulb ignores everything after 60 commands in a minute. The queue waits for `YeelightCommandLimiter`, which leaves room to put the light back. Treat new commands as costly.
- Send the colour at full brightness and the brightness by itself. Black keeps the last colour at the lowest brightness.
- Read the original state once per session. After a power cut the light can show our own colours.
- Switching on and putting back wait for each other, or quick clicks mix their commands. A light that is already put back is left alone, because the user can have chosen another colour.
- A light that is off refuses colours. Switch it on first, then send the colour again.
- A failed send or a closed socket calls `OnLost`, and the provider then opens the light again.
- Send results arrive on continuations. Update the sent-colour cache under `_lock`, and only after success.
- Report a send fault once per outage, through `SurfaceSendFault`.
