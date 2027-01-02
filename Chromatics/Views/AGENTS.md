# Views and view models

The main window, its tabs, the provider pairing windows and the crash window. The UI is Avalonia 12 with CommunityToolkit.Mvvm.

Parent: [app guide](../AGENTS.md). Child guides: [dialogs](Dialogs/AGENTS.md), [Mapping tab](Mapping/AGENTS.md), [view models](../ViewModels/AGENTS.md).

**Belongs here:** AXAML and code-behind for the main window, tab views, device adoption windows and crash windows.
**Does not belong here:** prompts and hints, which go in [Dialogs](Dialogs/AGENTS.md); Mapping tab controls, which go in [Mapping](Mapping/AGENTS.md); state and logic, which go in [view models](../ViewModels/AGENTS.md).

## Files

- `ConsoleView.axaml`: Console tab. Follows new lines to the bottom and copies the whole log.
- `CrashApp.axaml`: minimal Avalonia app that only hosts the crash window when the main app failed to start.
- `CrashFeedbackDialog.axaml`: crash report window with no view model. Starts `CrashApp` if needed, else falls back to a Win32 message box.
- `EffectsView.axaml`: Effects tab, a grid of toggle tiles.
- `HueAdoptionDialog.axaml`: picks which lights on a paired Hue bridge to control. `WantsOtherBridge` asks the caller to pair again.
- `HueBridgeDialog.axaml`: finds and pairs a Hue bridge. It returns the IP and key and loads no provider.
- `LifxAdoptionDialog.axaml`: picks LIFX devices. Searching again keeps ticks and drops unticked offline devices.
- `MainWindow.axaml`: tab host. Opening it, or starting in the tray, starts providers and the game loop once. Closing hides to tray or kills the process.
- `NanoleafAdoptionDialog.axaml`: pairs Nanoleaf controllers, by discovery or typed IP address.
- `PaletteView.axaml`: Palette tab, with import and export. It validates JSON palette files before importing.
- `SettingsView.axaml`: Settings tab. Code-behind handles reset, update check and log collection.
- `YeelightAdoptionDialog.axaml`: picks Yeelight devices. Searching again keeps ticks and drops unticked offline devices.

## Rules

- Every visible string goes through the [locale files](../Localization/AGENTS.md).
- View models never dispose devices. `RGBController` owns them.
- Use the generated property (`Foo`), not its field (`_foo`).
- Do not write your own `InitializeComponent()`. It hides the generated one and named controls stay null.
- Provider toggles must not block the UI thread while a device connects. Report a failure in the console and switch the toggle back.
- Give buttons that only show an icon, and pickers without a label, an `AutomationProperties.Name`.
- Catch exceptions inside `async void` handlers. One that escapes can crash the app.
- An adoption window disposes its view model and cancels its search in `Closed`. Callers read `Saved`, then `SelectedDevices`.
- After writing to the clipboard, call `ClipboardHelper.FlushOleClipboard()`. Chromatics kills its process on exit and the text would be lost.

## Avalonia traps

- `Opened` fires every time a window is shown, including from the tray. Startup work goes in `MainWindow.StartBackendAsync`, which runs once.
- Avalonia shows `desktop.MainWindow` when the app lifetime starts. Set it after that point to keep the window hidden.
- A `ToggleButton` changes `IsChecked` before it runs its command. React in `partial void OnFooChanged(bool value)` instead.
- `DispatcherPriority.Render` runs before `Loaded`, and `Background` runs after both. Use `Loaded` or lower for work that needs the first layout to finish.
- An `ItemsControl` in a tab that has never been shown can come up empty. Set `ItemsSource` to null and back when it attaches to the visual tree.
- A tab loses its `DataContext` when another tab is selected, and `AttachedToVisualTree` fires before it is back.
- `TabControl.SelectionChanged` also fires for a `ComboBox` inside a tab. Check `e.Source`.
- Put `Canvas.Left` and `Canvas.Top` styles inside the `ItemsControl.Styles`. Higher up, they affect other controls.
- Buttons mark pointer presses as handled. Drag code needs `AddHandler(..., handledEventsToo: true)` on a parent.
- Set `e.Handled = true` in an inner `Tapped` handler to stop the outer one running too.

## Mapping tab

- Keycaps are built at their default position. `VirtualDeviceViewModel.PlaceKeys` then moves them to the saved one, so Reset knows where to go back to.
- `LayerItemViewModel._dynamicLayerOrder` decides what number is saved for a layer type. Read the [layers guide](../Layers/AGENTS.md) before touching it.
