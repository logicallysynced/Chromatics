# Redragon mouse wire format

Finds supported mice and builds their feature reports. Parent guide: [Redragon](../AGENTS.md).

**Belongs here:** supported models, HID filtering and report builders.
**Does not belong here:** colour caching and I/O, which go in [Redragon](../AGENTS.md).

## Files

- `RedragonDiscovery.cs`: matches known product ids on interface 2 with usage page `0xFFA0`, one candidate per mouse.
- `RedragonMouseModel.cs`: supported product ids and display names.
- `RedragonMouseProtocol.cs`: 16-byte address write and apply reports, with profile, mode and colour addresses.

## Rules

- Add a product id only when it is confirmed to speak this protocol. The vendor id is shared with unrelated hardware, which writes can brick.
- Keep the interface filter and the one-per-mouse grouping. Two handles double the traffic and cause flicker.
- Write only the documented addresses.
- Nothing shows until an apply report follows the write.
