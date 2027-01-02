# Core and lifetime tests

Tests for startup, shutdown and disposal of long-lived app objects.

Parent: [tests guide](../AGENTS.md). Code under test: [Core](../../Chromatics/Core/AGENTS.md) and [Layers](../../Chromatics/Layers/AGENTS.md).

**Belongs here:** safety of static controllers and processors before setup, after disposal and on repeat calls.
**Does not belong here:** saved file and error policy tests, which go in [Helpers](../Helpers/AGENTS.md).

## Files

- `DeviceControlTests.cs`: when devices are released while the game is not running, and when they are taken back.
- `DeviceIdentityTests.cs`: devices keep their id, brightness and layers through replugging and restarts, and take over the ones the user matches.
- `DeviceProvidersTests.cs`: the provider registry covers every setting, runs changes in order, waits for closed vendor apps, tells Dynamic Lighting about vendor providers and survives blocked libraries.
- `FakeProvider.cs`: a registry entry and a provider of ours with devices a test plugs in.
- `GameControllerTests.cs`: exit and getters are safe when the game loop was never set up. Runs last, because exit stops the game loop for good.
- `GameHealthTests.cs`: repeated read errors are logged once in a while, and the game's version is found.
- `KeyControllerTests.cs`: stopping the keyboard hook is safe without setup and twice, and each side of a modifier counts on its own.
- `LoggerTests.cs`: the log files are listed oldest first.
- `ProviderSetupTests.cs`: saved settings reach each provider, and every setup creates a new one.
- `RuntimePrerequisiteCheckTests.cs`: when the Visual C++ runtime counts as installed.
- `ScreenCaptureProcessorLifetimeTests.cs`: the screen capture processor is rebuilt after disposal instead of reused.
- `SwitchableDeviceTests.cs`: turning one device off restores it, and turning it on paints it in full.
- `TelemetryFilterTests.cs`: what may go to Sentry with and without consent, and the personal details taken out of it.
- `TrayUpdateCheckTests.cs`: the update check after a start in the tray repeats without a network and stops once the window opens.

## Rules

- Mark a class that loads or sets up providers `[Collection("MappingLayers")]`. They are shared, and two classes at once can send real network traffic.
- The controllers are static and shared by the whole test run. A test that calls `Setup` breaks the "before setup" tests, and needs hooks or a game.
