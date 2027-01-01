# Core and lifetime tests

Tests for startup, shutdown and disposal of long-lived app objects.

Parent: [tests guide](../AGENTS.md). Code under test: [Core](../../Chromatics/Core/AGENTS.md) and [Layers](../../Chromatics/Layers/AGENTS.md).

**Belongs here:** safety of static controllers and processors before setup, after disposal and on repeat calls.
**Does not belong here:** saved file and error policy tests, which go in [Helpers](../Helpers/AGENTS.md).

## Files

- `DeviceProvidersTests.cs`: the provider registry covers every setting, runs changes in order, reports load errors and survives blocked libraries.
- `FakeProvider.cs`: a provider, device and registry entry that need no hardware.
- `GameControllerTests.cs`: exit and getters are safe when the game loop was never set up.
- `KeyControllerTests.cs`: stopping the keyboard hook is safe without setup and twice.
- `ProviderSetupTests.cs`: saved settings reach each provider, and setting one up twice changes nothing.
- `ScreenCaptureProcessorLifetimeTests.cs`: the screen capture processor is rebuilt after disposal instead of reused.
- `SwitchableDeviceTests.cs`: turning one device off and on pauses, restores, resumes and wakes it in that order.

## Rules

- Mark a class that loads or sets up providers `[Collection("MappingLayers")]`. They are shared, and two classes at once can send real network traffic.
- The controllers are static and shared by the whole test run. A test that calls `Setup` breaks the "before setup" tests, and needs hooks or a game.
