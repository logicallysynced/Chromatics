# LIFX LAN protocol

Encodes LIFX packets, finds lights and describes products. Parent guide: [LIFX](../AGENTS.md).

**Belongs here:** packet codec, message ids, discovery and product capabilities.
**Does not belong here:** frame diffing and state restore, which go in [LIFX](../AGENTS.md).

## Files

- `LifxDiscovery.cs`: broadcasts on every interface for the whole window and asks each reply for label, version and zones.
- `LifxMessageTypes.cs`: message type numbers from the LIFX protocol documentation.
- `LifxPacket.cs`: builds and reads the 36-byte header and converts MAC addresses to targets.
- `LifxProductCatalog.cs`: capabilities by product id. Unknown ids count as a single colour bulb.

## Rules

- All fields are little-endian.
- Use a random `source` of 2 or more and ignore replies with another one.
- Do not pass a `CancellationToken` to UDP send or receive. Race the task against a completion source, so normal timeouts do not throw.
- Extended multizone packets hold up to 82 zones. All strips get them, because every strip with current firmware takes them.
- Ask only strips and unknown products for zones. Bulbs never answer, and the wait slows the search.
- Take new products from the published LIFX `products.json`.
