# LIFX provider

Drives LIFX bulbs, multizone strips and matrix lights over the LAN. General provider rules are in the [parent guide](../AGENTS.md).

**Belongs here:** adoption records, devices, the provider and the update queue.
**Does not belong here:** packet layout, discovery and the product table, which go in [Protocol](Protocol/AGENTS.md).

## Files

- `LifxAdoptedDevice.cs`: saved record of one light, keyed by MAC address.
- `LifxClientDefinition.cs`: runtime settings for one light: MAC, endpoint, product id and zone count.
- `LifxDevice.cs`: lays out a strip, a matrix or a single LED. A reported zone count beats the product table.
- `LifxDeviceInfo.cs`: device name and type from the product table.
- `LifxRGBDeviceProvider.cs`: refreshes addresses, builds adopted lights and restores them one by one when it stops.
- `LifxUpdateQueue.cs`: sends single, multizone or matrix frames, and captures and restores light state.

## Rules

- Keep 30 ms between multizone chunks and the 20 Hz limit. The firmware drops bursts.
- Build chunks inside `_lock` and send them outside it, so `ResetCache` on the UI thread does not wait on the pauses.
- Lights send no confirmation. `KeepAlive` repeats the frame every 10 seconds, which also covers a light that lost its power.
- Read a light's power from `LightState`, in the same packet as its colour.
- A light can move to another address. A search of the network finds it by its MAC address. While a light stays away the searches get rarer, up to every 5 minutes.
- A strip that does not tell its zones gets one LED and is painted as one light.
- Never capture original state again after painting.
- Capture state without powering on a device the user disabled.
- Restore sends are repeated because UDP loses packets. Keep the repeats.
- The provider owns the shared send socket. Queues must not dispose it.
