# Decorator harness

A small Avalonia app for trying decorators on real devices without the game. It is a developer tool and does not ship, so it has no version number. Parent: [root](../AGENTS.md).

**Belongs here:** harness UI, effect presets and code snippet output.
**Does not belong here:** the effects themselves ([Decorators](../Chromatics/Extensions/RGB.NET/Decorators/AGENTS.md)).

It references the Chromatics project and runs the real decorators. Keep its Avalonia packages on the same versions as the app.

## Files

- `App.axaml`: application class, Fluent theme and colour picker styles.
- `ColorPickerDialog.axaml`: modal colour picker that returns null on cancel.
- `ColorSlot.cs`: one numbered, editable colour in the slot list.
- `GlobalUsings.cs`: aliases `AvColor` and `AvColors`, which keeps Avalonia colours apart from RGB.NET's.
- `MainViewModel.cs`: providers, effect lists, parameters, running effects, saved presets and snippet generation.
- `MainWindow.axaml`: the window. Code-behind handles colour swatches, the clipboard and disposal.
- `Program.cs`: Avalonia entry point.

## Keep it in step with Chromatics

Every decorator in `Chromatics/Extensions/RGB.NET/Decorators` belongs here, and every raid or weather effect belongs in the preset lists. To add one, edit `MainViewModel.cs`:

1. Add it to `RawEffects`, `RaidPresets` or `WeatherPresets`.
2. Build it in `BuildEffect`, and return an action that removes it.
3. Write the matching case in `BuildCodeSnippet`. The output is meant to be pasted into Chromatics. Gradient effects also go in `IsGradientEffect`.
4. Show its settings in `UpdateParamVisibility`.
5. Set starting values and colours in `ApplyDefaults`.

A new parameter also needs a control in `MainWindow.axaml`, an `OnParam...Changed` handler and a field in `SavedParams`.

## Colours

- `ColorSlots` holds 1 to 16 colours. Use `SlotsRgb()` for decorators that take an array and `SlotRgb(i)` for single colours.
- `ColorBase` is the background and is not one of the slots.

## Rules

- All selected devices share one group and one decorator instance. The app runs one per device, so grid effects can look different.
- The harness updates the surface on its own timer, not at the app's refresh rate.
- The WASD highlight works by subscribing to `surface.Updating` last. Call `RefreshWasdOverlay` after building an effect.
- `/4` on the speed list means four beats per cycle. The `/4` BPM button divides the BPM.
- Providers come from the app's `ProviderSetup` and load through a `DeviceHost`. `Dispose` closes the host before the surface.
- Nullable reference types are on in this project, unlike Chromatics.
- UI text is plain English here. It does not use `loc:Tr`.
