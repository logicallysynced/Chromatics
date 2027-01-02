# Core services

The long-lived services behind the app: the game connection and loop, the devices, settings, logging and crash reporting. Parent guide: [Chromatics](../AGENTS.md). Child guide: [Providers](Providers/AGENTS.md).

**Belongs here:** app-wide lifetime services and Windows integration.
**Does not belong here:** layer painting ([Layers](../Layers/AGENTS.md)), device providers ([Devices](../Extensions/RGB.NET/Devices/AGENTS.md)), file formats ([Helpers](../Helpers/AGENTS.md)), UI ([Views](../Views/AGENTS.md)).

## Files

- `AdminElevationHelper.cs`: prompts for and performs the relaunch as administrator, which reading game memory needs.
- `AppSettings.cs`: holds the live `SettingsModel`, loads and saves it, repairs bad values and raises the keyboard layout event.
- `CrashHandler.cs`: single path for fatal errors. Shows the feedback dialog, then kills the process. Does nothing under a debugger.
- `DeviceControl.cs`: decides when the devices go back to their own apps because FFXIV is not running, and when to take them back.
- `GameController.cs`: attaches to the game, runs the loop, detects the title screen and hands each layer to its processor.
- `GameFrame.cs`: what the game shows on one tick. Each part is read when a layer first asks, and is null when it cannot be read.
- `GameHealth.cs`: reports parts of the game that cannot be read, and a game newer than the one Chromatics was checked with.
- `KeyController.cs`: tracks Ctrl, Alt and Shift with a global keyboard hook.
- `LightIdentifier.cs`: blinks one light over everything else, for Identify in the Mappings tab.
- `Logger.cs`: Console tab lines and `verbose.log`. Buffers messages logged before the console view subscribes.
- `RGBController.cs`: owns the RGB.NET surface, gives each device its saved id, layout and brightness, and holds the active palette, effect settings and running effect groups.
- `RuntimePrerequisiteCheck.cs`: warns at startup when the Visual C++ runtime is missing.
- `SentryService.cs`: starts Sentry, follows the user's consent, sends crash reports and a heartbeat. Not started under a debugger.
- `SparsePackageRegistrar.cs`: registers the sparse package that lets Dynamic Lighting run in the background.
- `TelemetryFilter.cs`: decides what may go to Sentry and takes the user folder, IP and MAC addresses out of it.
- `TrayNotice.cs`: a Windows notification with a click action, which also works when Chromatics runs as administrator.
- `TrayUpdateCheck.cs`: looks for an update after a start in the tray, and again while there is no network.

## Devices and surface

- `RGBController` and RGB.NET own every `IRGBDevice`. UI code must never dispose one.
- Load and unload providers through [DeviceProviders](Providers/AGENTS.md). Launch, Settings and the first-run wizard all use it.
- Providers load and report devices through [DeviceHost](../Extensions/RGB.NET/AGENTS.md). Its events, `Surface_Updating` and the preview callback run off the UI thread.
- An unplugged device keeps its object and its place. Only a removed one is gone.
- `_devices`, `_activeDevices`, the tagged effects and the running effects each have their own lock. Take it for reads too.
- Add and remove effect groups with `AddRunningEffect`, `RemoveRunningEffect` and `RegisterLiveLayerGroup`.
- A device's GUID is a hash of its name, and saved layers point at it. Changing how names are built disconnects users from their layers.
- Devices that share a name are numbered as they arrive, so launch loads providers one after another.

## Game loop

- `GameLoop` runs on the thread pool. Let processor exceptions reach it, since it alone decides between retry and reconnect.
- Change the cancellation sources and the memory handler only under `_shutdownLock`.
- `GetGameData()` returns null until the game is attached. Check it. Layers use `GameFrame` instead.
- `ProcessLayers` takes every layer through one tick, and the layer tests call it with a made-up frame.
- After a game patch, check the layers and raise `GameHealth.CheckedVersion`.

## Blocked assemblies

Windows App Control can block unsigned vendor DLLs. The failure happens when .NET compiles the method that names the blocked type, which is before any `try` in that method runs. Put the risky code inside the lambda passed to `AssemblyLoadGuard.TryRun`, never in the calling method.

## Keyboard hook

- The hook sees keys while the game has focus and Chromatics sits in the tray.
- It runs on its own thread with a message loop. Every key press on the PC waits for the callback, so keep it short.
- Keep the callback in a static field. The garbage collector frees it otherwise and the hook dies.

## Logging, crashes and startup

- `Logger.WriteConsole` sends error lines to Sentry as events and attaches every line to later reports. Pass `forwardToSentry: false` for problems on the user's side, such as a sleeping bulb or a closed vendor app, and `sentryMessage` when the line names a light or another thing of the user's.
- `Logger.WriteVerbose` writes to the log file only.
- `OnConsoleLogged` fires on the caller's thread inside the logger's lock. A subscriber posts to the UI thread and returns.
- Add harmless background errors to `BackgroundFaultPolicy` in Helpers, with a test. The crash dialog and the Sentry filter both use it.
- Sentry follows the user's telemetry setting. A crash report leaves only when the user clicks "Send Report", whatever the setting.
- Sentry starts before settings load and sends nothing until `ApplySettings`. Start sessions from `ApplyConsent`, never automatically, or users who opted out are counted.
- `VelopackApp.Build().Run()` must run on every launch, including debug. The updater depends on it.
- The administrator prompt is skipped while a debugger is attached. Without administrator rights the app cannot read the game.
- `PackagePublisher` in `SparsePackageRegistrar` is a placeholder that publishing replaces. Commit only the placeholder.
