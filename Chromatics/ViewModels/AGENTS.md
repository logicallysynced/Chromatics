# View models

State and commands behind the windows and tabs. CommunityToolkit.Mvvm supplies the change notification.

Parent: [app guide](../AGENTS.md). Child guide: [Mapping view models](Mapping/AGENTS.md). The MVVM rules shared with views are in the [views guide](../Views/AGENTS.md).

**Belongs here:** bindable state, commands, list row types and provider toggle logic.
**Does not belong here:** controls and window code, which go in [Views](../Views/AGENTS.md); saved file handling, which goes in [Helpers](../Helpers/AGENTS.md); device protocols, which go in [Devices](../Extensions/RGB.NET/Devices/AGENTS.md).

## Files

- `ConsoleEntry.cs`: one console line, keeping its raw colour so a theme change can repaint it.
- `ConsoleViewModel.cs`: takes log lines from `Logger`, including ones buffered before it existed, and trims old ones.
- `CopyLayersDialogViewModel.cs`: source, destination and key mapping for layer copying. Unplugged devices can only be sources.
- `DeviceToggleItem.cs`: provider tile. It flips at once and reverts if enabling returns false or throws. Quick clicks run in order, and the last one wins.
- `DeviceToggleList.cs`: builds the provider tiles and shows each provider's pairing, hint and error windows.
- `EffectToggleItem.cs`: effect tile. Saves through a callback and translates its label and tooltip keys on each read.
- `EffectsViewModel.cs`: builds the Effects tab tiles. The startup and title toggles also start or stop their animation.
- `HueAdoptionDialogViewModel.cs`: lists a bridge's lights, ticking the ones already adopted.
- `HueSetup.cs`: shows the Hue pairing and light windows for Settings and the first start. It pairs only when the saved key fails or the user wants another bridge.
- `LifxAdoptionDialogViewModel.cs`: merges discovered LIFX devices with adopted ones that are offline.
- `MainWindowViewModel.cs`: owns the tab view models. It listens for device changes only after RGB setup.
- `MatchDevicesDialogViewModel.cs`: saved layers without a device, and the device picked for each.
- `NanoleafAdoptionDialogViewModel.cs`: discovery, button-press pairing and removal, with its controller row type.
- `PaletteMappingItem.cs`: one palette row. Setting its colour writes into the active palette. `EnglishName` never changes, `DisplayName` is translated.
- `PaletteViewModel.cs`: category filter, search in English and translated names, colour editor, import, export and restore default. Some unused entries are hidden.
- `SettingsViewModel.cs`: settings that save as soon as they change, and reset.
- `ViewModelBase.cs`: shared base class over `ObservableObject`.
- `YeelightAdoptionDialogViewModel.cs`: merges discovered Yeelight devices with adopted ones that are offline.

## Rules

- `EffectToggleItem` takes English locale keys. Do not pass it text that is already translated.
- A provider tile's label also identifies it. Dynamic Lighting overlap detection matches on it, so renaming a label can break that check.
- Subscribe to `DeviceConnectionChanged` in `InitializeAfterRgb`. A device seen before layers load gets defaults over its saved ones.
- Change bound collections on the UI thread. `Logger` and `RGBController` raise events from other threads.
- View models that follow the language unsubscribe from `LocalizationService` in `Dispose`.
- The LIFX and Yeelight adoption view models take their search as a constructor argument, so tests need no network. After an `await` they return if the search was cancelled.
- A `RelayCommand` given an `async` lambda runs it as `async void`. Catch inside the lambda.
