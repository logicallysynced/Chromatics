# Nanoleaf provider

Drives paired Nanoleaf controllers: REST for control and UDP for colour frames. One LED per panel. General provider rules are in the [parent guide](../AGENTS.md).

**Belongs here:** adoption records, panel slots, devices, the provider and the update queue.
**Does not belong here:** REST, discovery and frame encoding, which go in [Protocol](Protocol/AGENTS.md).

## Files

- `NanoleafAdoptedDevice.cs`: saved record of one controller, with its auth token and panel order.
- `NanoleafClientDefinition.cs`: runtime settings for one controller, including endpoint, token and panel order.
- `NanoleafDevice.cs`: places one LED per present panel, numbered by saved slot, with the y axis flipped.
- `NanoleafDeviceInfo.cs`: device name and type, based on panel count.
- `NanoleafPanelSlots.cs`: merges the saved panel order with the panels reported now.
- `NanoleafRGBDeviceProvider.cs`: loads controllers, saves new panel orders and restores state when it stops.
- `NanoleafUpdateQueue.cs`: streams frames, captures and restores state, and checks during updates that streaming is still on.

## Rules

- Panel slots are append-only. A removed panel keeps its slot so later LED ids do not move.
- Do not power on or start streaming on a disabled device. Streaming stops the user's scene.
- A plain colour or temperature is put back as one, and an effect by its name.
- UDP frames get no answer. `KeepAlive` asks over REST whether the panels still stream, and that is how a lost controller shows.
- Every re-enable must start streaming again, because restore leaves it.
- Retry REST writes. Never retry UDP frames.
- `_lock` guards only the socket and endpoint. Reuse the scratch arrays on the hot path.
- Change behaviour together with the tests and simulator in [Chromatics.Tests](../../../../../Chromatics.Tests/AGENTS.md).
