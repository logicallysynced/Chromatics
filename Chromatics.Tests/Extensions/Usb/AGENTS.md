# USB provider tests

Runs our USB providers from start to stop against simulated devices.

Parent: [extension tests guide](../AGENTS.md). Code under test: [Devices](../../../Chromatics/Extensions/RGB.NET/Devices/AGENTS.md).

**Belongs here:** simulated USB devices, and tests of a whole USB provider.
**Does not belong here:** lights on the network, which go in [SmartLights](../SmartLights/AGENTS.md).

## Files

- `AlienwareProviderTests.cs`: the three AlienFX dialects, saved interfaces that are not for lighting, and numbering.
- `AlienwareSimulator.cs`: zones, notebook keys and desk keys, written from alienfx-tools.
- `EVisionProviderTests.cs`: painting, flash writes, frames that fail or are cut short, and picking the interface.
- `EVisionSimulator.cs`: the keyboard and its flash, written from OpenRGB.
- `FakeUsb.cs`: USB ports in memory. Plugging, unplugging, blocked or unreadable devices and failed writes.
- `QmkProviderTests.cs`: painting, restoring, replugging, lost or late answers and searching again for VIA and OpenRGB keyboards.
- `QmkSimulator.cs`: both QMK protocols, written from the firmware source.
- `RedragonProviderTests.cs`: painting, reports that fail, replugging and picking the interface.
- `RedragonSimulator.cs`: the addresses in the mouse, written from OpenRGB.

## Rules

- Write a simulator from the firmware or the vendor's pages, not with our packet code. A mistake on both sides would cancel out.
- Every USB device needs these cases: painted, lights that start black, put back when Chromatics closes or the user turns it off (if the device can say what it showed), replugged, turned off from the start, and a write that fails.
- Give devices with different ids different product names, or the second one gets another saved id.
