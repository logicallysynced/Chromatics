# Views and view models

The UI is Avalonia 12 with CommunityToolkit.Mvvm. Views are here, and view models are in `../ViewModels`.

## Rules

- Every visible string goes through the [locale files](../Localization/AGENTS.md).
- View models never dispose devices. `RGBController` owns them.
- Use the generated property (`Foo`), not its field (`_foo`).
- Do not write your own `InitializeComponent()`. It hides the generated one and named controls stay null.
- Provider toggles must not block the UI thread while a device connects. Report a failure in the console and switch the toggle back.

## Avalonia traps

- A `ToggleButton` changes `IsChecked` before it runs its command. React in `partial void OnFooChanged(bool value)` instead.
- `DispatcherPriority.Loaded` runs before `Render`. Post at `Background` for work that needs the first frame on screen.
- An `ItemsControl` in a tab that has never been shown can come up empty. Set `ItemsSource` to null and back when it attaches to the visual tree.
- Put `Canvas.Left` and `Canvas.Top` styles inside the `ItemsControl.Styles`. Higher up, they affect other controls.
- Buttons mark pointer presses as handled. Drag code needs `AddHandler(..., handledEventsToo: true)` on a parent.
- Set `e.Handled = true` in an inner `Tapped` handler to stop the outer one running too.

## Mapping tab

- `KeycapViewModel` has two constructors. Use the eight-argument one when a saved position exists, or Reset goes back to the wrong place.
- `LayerItemViewModel._dynamicLayerOrder` decides what number is saved for a layer type. Read the [layers guide](../Layers/AGENTS.md) before touching it.
