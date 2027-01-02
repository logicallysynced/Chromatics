# The app project

The Chromatics desktop app: its entry point, Avalonia application object and build settings. Read the [repo guide](../AGENTS.md) first.

**Belongs here:** process startup and shutdown, app-wide styles, theme brushes, the tray icon, manifests and the project file.
**Does not belong here:** services ([Core](Core/AGENTS.md)), shared logic ([Helpers](Helpers/AGENTS.md)), windows and dialogs ([Views](Views/AGENTS.md)).

## Files

- `App.axaml`: theme colours, global styles and the tray menu. Code-behind opens the first-run wizard or main window and handles exit.
- `Program.cs`: entry point. Runs Velopack, the single-instance check, crash hooks, the Visual C++ runtime check, Sentry, data migration, settings, elevation, the 7.0 palette migration and the Dynamic Lighting package registration, which restarts the app once. Then it starts Avalonia.

## Child guides

| Folder | Holds |
|---|---|
| [Core](Core/AGENTS.md) | Game loop, device surface, settings, logging, crash reports |
| [Layers](Layers/AGENTS.md) | Layer processors and raid effects |
| [Extensions](Extensions/AGENTS.md) | Extension methods and RGB.NET add-ons |
| [Devices](Extensions/RGB.NET/Devices/AGENTS.md) | Our own RGB.NET device providers |
| [Decorators](Extensions/RGB.NET/Decorators/AGENTS.md) | Lighting effects |
| [Helpers](Helpers/AGENTS.md) | Saved files and shared helpers |
| [Models](Models/AGENTS.md) | Settings, palette and other data classes |
| [Enums](Enums/AGENTS.md) | Layer, palette and setting enums |
| [Interfaces](Interfaces/AGENTS.md) | Shared contracts |
| [Localization](Localization/AGENTS.md) | Translation lookup and keyboard layouts |
| [Views](Views/AGENTS.md) | Windows and dialogs |
| [ViewModels](ViewModels/AGENTS.md) | View state and commands |
| [Properties](Properties/AGENTS.md) | Generated resource and settings classes |

`locale/` holds the translation JSON and `Resources/` holds images and the Dynamic Lighting package (`SparsePackage/`). Neither has a guide.

## Rules

- The order in `Program.Main` matters. Velopack runs first. The log directory and Sentry come before settings load, so early failures are recorded.
- Exit ends with `Process.Kill` because background threads do not stop on their own. Finish saves and flushes before it.
- Close the app with `App.Quit`. It restores the devices, saves what is waiting, flushes the clipboard and shuts down Sentry before the kill.
- Wrap work that can throw during window construction and send the exception to `CrashHandler`. Otherwise the app can sit in the tray with no window.
- Anything `Program` runs that names an RGB.NET type goes inside an `AssemblyLoadGuard.TryRun` lambda. See [Core](Core/AGENTS.md).
- A new image for the UI needs an `AvaloniaResource` entry in `Chromatics.csproj`.
- `app.manifest` is the default. The two `app.fusion*.manifest` files are for published builds, and a manifest change usually belongs in all three. The `msix` values in the fusion manifests must match the package manifests in `Resources/SparsePackage`.
