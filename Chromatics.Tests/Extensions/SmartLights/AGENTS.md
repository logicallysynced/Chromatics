# Smart light tests

Runs the LIFX, Yeelight and Hue providers from start to stop against simulated lights. Nanoleaf uses the same base class.

Parent: [extension tests guide](../AGENTS.md). Code under test: [LIFX](../../../Chromatics/Extensions/RGB.NET/Devices/LIFX/AGENTS.md), [Yeelight](../../../Chromatics/Extensions/RGB.NET/Devices/Yeelight/AGENTS.md), [Hue](../../../Chromatics/Extensions/RGB.NET/Devices/Hue/AGENTS.md).

**Belongs here:** simulated lights, and tests of a whole smart light provider.
**Does not belong here:** Nanoleaf tests, which go in [Nanoleaf](../Nanoleaf/AGENTS.md).

## Files

- `HueProviderTests.cs`: painting, restoring, a busy, missing or moved bridge, a removed key, replies with errors, white bulbs, and a bulb that lost its power.
- `HueSimulator.cs`: a bridge with its bulbs, in place of the HTTP connection.
- `LifxDiscoveryTests.cs`: a search that ends while it is still listening. Uses this PC only.
- `LifxProviderTests.cs`: bulbs and strips, lost packets, lost power, and a light that starts late or moves.
- `LifxSimulator.cs`: a UDP light with one or more zones.
- `YeelightCommandLimiterTests.cs`: never more commands in a minute than a lamp accepts.
- `YeelightProviderTests.cs`: Music Mode, the command limit without it, the second light, every colour mode, and reconnecting after a power cut.
- `YeelightSimulator.cs`: a TCP lamp that connects back for Music Mode and refuses colours while it is off.

## Rules

- **Never search the real network.** Override `RefreshEndpointsAsync` or `CreateBridge`, or the tests take over the lights of whoever runs them.
- Write a simulator from the vendor's protocol pages, not with our packet code. A mistake on both sides would cancel out.
- Every smart light needs these cases: it was off before, it comes back after losing power, it starts late, it is turned off in the Mappings tab, and it goes back to how it was.
- Give lights with different names different hardware ids. A saved device keeps its layers when its name changes.
