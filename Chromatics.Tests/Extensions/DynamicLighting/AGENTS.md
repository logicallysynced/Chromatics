# Dynamic Lighting provider tests

Runs the Dynamic Lighting provider from start to stop against simulated lamps.

Parent: [extension tests guide](../AGENTS.md). Code under test: [DynamicLighting](../../../Chromatics/Extensions/RGB.NET/Devices/DynamicLighting/AGENTS.md).

**Belongs here:** simulated Windows lamps, and tests of the whole provider.
**Does not belong here:** USB devices that Chromatics talks to itself, which go in [Usb](../Usb/AGENTS.md).

## Files

- `DynamicLightingProviderTests.cs`: painting, key ids, other apps taking the lights, switching off, replugging and vendor providers.
- `FakeWindowsLamps.cs`: Windows and its devices in memory. Plugging, unplugging, control by another app and failed frames.

## Rules

- Follow the Windows documentation in the fake. Windows ignores colours while a device is not enabled.
- Never open a real `LampArray`. A test would change the lights of the person running it.
