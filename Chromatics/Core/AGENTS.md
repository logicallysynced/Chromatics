# Core

- `GameController` attaches to the game, runs the loop and hands each layer to its processor.
- `RGBController` owns the RGB.NET surface, the providers and every live device.
- `KeyController` watches the keyboard.
- `AppSettings`, `Logger`, `SentryService` and `CrashHandler` do what their names say.

## Devices and surface

- `RGBController` and RGB.NET own every `IRGBDevice`. UI code must never dispose one.
- Load and unload providers through `LoadDeviceProvider` and `UnloadDeviceProvider`. They handle disabled devices, duplicate names and load errors.
- `_devices`, `_activeDevices`, the tagged effects and the running effects each have their own lock. Take it for reads as well as writes.
- A device's GUID is a hash of its name, and saved layers point at that GUID. Changing how names are built disconnects users from their layers.
- A provider's `Exception` event also fires when one device out of many fails. Only `IsCritical` means the provider failed.

## Blocked assemblies

Windows App Control can block unsigned vendor DLLs. The failure happens when .NET compiles the method that names the blocked type, which is before any `try` in that method runs. Put the risky code inside the lambda passed to `AssemblyLoadGuard.TryRun`, never in the calling method.

## Keyboard hook

- `KeyController` uses a low-level global hook so it sees keys while the game has focus and Chromatics sits in the tray.
- Install the hook on the UI thread. It needs a message loop.
- Keep the callback in a static field. The garbage collector frees it otherwise and the hook dies.

## Logging and crash reports

- `Logger.WriteConsole` shows a line in the Console tab and sends error lines to Sentry. Pass `forwardToSentry: false` for problems on the user's side, such as a sleeping bulb or a closed vendor app.
- `Logger.WriteVerbose` writes to the log file only.
- `BackgroundFaultPolicy` in Helpers decides which background errors are harmless. The crash dialog and the Sentry filter both use it, so add new cases there and add a test.
- Sentry must respect the user's telemetry setting.

## Startup

- `VelopackApp.Build().Run()` must run on every launch, including debug. The updater depends on it.
- The administrator prompt is skipped while a debugger is attached. Without administrator rights the app still runs but cannot read the game.
