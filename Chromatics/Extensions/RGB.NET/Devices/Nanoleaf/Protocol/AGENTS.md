# Nanoleaf protocol

Finds controllers, calls their REST API and encodes stream frames. Parent guide: [Nanoleaf](../AGENTS.md).

**Belongs here:** wire formats, discovery and HTTP calls, with no RGB.NET types.
**Does not belong here:** panel slots and restore order, which go in [Nanoleaf](../AGENTS.md).

## Files

- `NanoleafDiscovery.cs`: hand-written mDNS query, plus a probe for a typed IP address.
- `NanoleafModels.cs`: controller state, panel position, restore snapshot and streaming endpoint shapes.
- `NanoleafRestClient.cs`: pairing, state reads and retried writes. Failures return null or false.
- `NanoleafStreamProtocol.cs`: encodes an extControl v2 frame.
- `NanoleafTcpCheck.cs`: tests whether a port accepts connections without throwing.

## Rules

- Frames are big-endian: panel count, then 8 bytes per panel.
- Check reachability before any `HttpClient` call. An offline controller is normal and must not throw.
- Keep the unicast-reply bit in the mDNS query. Windows owns port 5353, so multicast replies never arrive.
- Create discovery sockets with `CreateDiscoverySocket`, which stops ICMP resets from throwing on every receive.
- Keep the discovery loop polling. Cancelled receives throw on every quiet interval.
- `HttpClient` is shared and static. Do not create one per request.
