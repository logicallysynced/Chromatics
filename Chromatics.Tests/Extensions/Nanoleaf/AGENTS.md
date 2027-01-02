# Nanoleaf tests

Provider, protocol, discovery and REST tests for Nanoleaf, with a fake controller.

Parent: [extension tests guide](../AGENTS.md). Code under test: [Nanoleaf provider](../../../Chromatics/Extensions/RGB.NET/Devices/Nanoleaf/AGENTS.md).

**Belongs here:** Nanoleaf tests and the simulator they use.
**Does not belong here:** provider code, which goes in the [provider folder](../../../Chromatics/Extensions/RGB.NET/Devices/Nanoleaf/AGENTS.md).

## Files

- `NanoleafDiscoveryLoopTests.cs`: a quiet sweep throws no cancellations and a failed probe throws nothing, even internally.
- `NanoleafDiscoverySocketTests.cs`: the discovery socket survives the Windows UDP "port unreachable" reset.
- `NanoleafPanelSlotsTests.cs`: panels keep their LED slot when others are added, removed or return.
- `NanoleafProtocolTests.cs`: stream frame bytes, state parsing and the mDNS query.
- `NanoleafProviderTests.cs`: the whole provider: painting, restoring, turning panels off and on, and finding a controller that is late, lost or moved.
- `NanoleafRestClientTests.cs`: pairing, streaming, scene restore, retries and quiet failure when a controller is offline.
- `NanoleafSimulator.cs`: local HTTP and UDP fake controller with pairing and write-failure switches.

## Rules

- The "throws nothing" tests filter exceptions by stack trace text. If you rename `NanoleafDiscovery`, `ProbeAsync` or `NanoleafRestClient`, update the filter or the test checks nothing.
- The simulator serves only the endpoints the provider uses. Add a new endpoint there along with the client call.
- Keep fake devices on loopback with free ports, and dispose the simulator with `using`.
