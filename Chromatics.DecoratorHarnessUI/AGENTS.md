# Decorator harness

A small Avalonia app for trying effects without the game, on a virtual keyboard or on real devices. It is a developer tool and does not ship, so it has no version number. Parent: [root](../AGENTS.md).

**Belongs here:** harness UI, one sample per decorator, and the code it prints for the effect catalog.
**Does not belong here:** the decorators themselves ([Decorators](../Chromatics/Extensions/RGB.NET/Decorators/AGENTS.md)), and raid or weather effects ([Recipes](../Chromatics/Layers/Recipes/AGENTS.md)).

It references the Chromatics project and runs the real decorators. Keep its Avalonia and RGB.NET packages on the same versions as the app.

## Files

- `App.axaml`: application class, Fluent theme and colour picker styles.
- `CatalogCode.cs`: prints an effect as code for `RaidEffects.cs` or `WeatherEffects.cs`.
- `ColorPickerDialog.axaml`: modal colour picker that returns null on cancel.
- `ColorSlot.cs`: one numbered, editable colour, and conversion between Avalonia and RGB.NET colours.
- `DevicePicture.cs`: the lights of one device, drawn in the window.
- `EffectSamples.cs`: one sample recipe per decorator, and the full list with the app's raid and weather effects.
- `GlobalUsings.cs`: aliases `AvColor` and `AvColors`, which keeps Avalonia colours apart from RGB.NET's.
- `HarnessProviders.cs`: the device providers on offer, and the temporary copy of the user's settings.
- `MainViewModel.cs`: devices, the selected effect, its colours, and what runs on which device.
- `MainWindow.axaml`: the window. Code-behind handles colour swatches, the clipboard and disposal.
- `Program.cs`: Avalonia entry point. It switches to the copied settings before anything else.
- `RecipeEditor.cs`: takes a recipe apart into settings, and builds or prints it again with new values.
- `SettingViewModel.cs`: the label, limits and shortcut buttons of a setting, by parameter name.
- `VirtualKeyboard.cs`: a keyboard without hardware that can be unplugged and plugged in. It has the shape the Mappings tab draws.

## Keep it in step with Chromatics

Raid and weather effects need nothing here. The list reads them from `EffectCatalog`.

A new decorator needs two things:

1. One line in `EffectSamples.Decorators`.
2. A label and limits in `SettingViewModel` for each parameter name that is new.

`HarnessEffectsTests` fails when either is missing.

## Rules

- Play effects the way the app does: one effect per device, and the same surface options.
- Never save to the user's settings. Providers save the whole settings file when they find a light, so `UseCopyOfSettings` has to run first.
- The surface updates 20 times a second, not at the app's refresh rate.
- On BPM, `/4` divides the BPM. On beats per cycle, `/4` sets four beats and `x4` a quarter of a beat.
- Providers come from the app's `ProviderSetup` and load through a `DeviceHost`. `Dispose` closes the host before the surface.
- Nullable reference types are on in this project, unlike Chromatics.
- UI text is plain English here. It does not use `loc:Tr`.
