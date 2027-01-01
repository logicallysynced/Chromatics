# USB provider tests

Runs our USB providers from start to stop against simulated devices.

Parent: [extension tests guide](../AGENTS.md). Code under test: [QmkRawHid](../../../Chromatics/Extensions/RGB.NET/Devices/QmkRawHid/AGENTS.md).

**Belongs here:** simulated USB devices, and tests of a whole USB provider.
**Does not belong here:** lights on the network, which go in [SmartLights](../SmartLights/AGENTS.md).

## Files

- `FakeUsb.cs`: USB ports in memory. Plugging, unplugging, blocked devices and failed writes.
- `QmkProviderTests.cs`: painting, restoring, replugging, lost answers and searching again for VIA and OpenRGB keyboards.
- `QmkSimulator.cs`: both QMK protocols, written from the firmware source.

## Rules

- Write a simulator from the firmware or the vendor's pages, not with our packet code. A mistake on both sides would cancel out.
- Every USB device needs these cases: painted, put back when Chromatics closes or the user turns it off, replugged, turned off from the start, and a write that fails.
- Give devices with different ids different product names, or the second one gets another saved id.
