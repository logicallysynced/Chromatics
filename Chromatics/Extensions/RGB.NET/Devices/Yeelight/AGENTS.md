# Yeelight provider

Drives Yeelight bulbs and strips over the LAN, one colour per light element. General provider rules are in the [parent guide](../AGENTS.md).

**Belongs here:** adoption records, the model table, devices, the provider and the update queue.
**Does not belong here:** TCP commands and SSDP discovery, which go in [Protocol](Protocol/AGENTS.md).

## Files

- `YeelightAdoptedDevice.cs`: saved record of one light, keyed by its SSDP id.
- `YeelightClientDefinition.cs`: runtime settings for one light, with capability checks from its `support` list.
- `YeelightDevice.cs`: one LED for the main light, a second for a background light.
- `YeelightDeviceInfo.cs`: device name and type from the model table.
- `YeelightDeviceUpdateTrigger.cs`: paces the queue at 30 Hz and wakes every 50 ms when idle.
- `YeelightModelCatalog.cs`: display name and device type by model string, with a bulb fallback.
- `YeelightRGBDeviceProvider.cs`: refreshes addresses, connects, tries Music Mode and owns the connections.
- `YeelightUpdateQueue.cs`: sends colour and brightness per channel, skips repeats and forgets values whose send failed.

## Rules

- Without Music Mode a bulb accepts about 60 commands a minute. Treat new commands as costly.
- No original state is captured, so restore does nothing.
- Send results arrive on continuations. Update the sent-colour cache under `_lock`, and only after success.
- Report a send fault once per outage, through `SurfaceSendFault`.
