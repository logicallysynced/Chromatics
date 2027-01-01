# Decorator harness

A small Avalonia app for trying decorators on real devices without the game. It is a developer tool and does not ship, so it has no version number.

It references the Chromatics project and runs the real decorators. Keep its Avalonia packages on the same versions as the app.

## Keep it in step with Chromatics

Every decorator in `Chromatics/Extensions/RGB.NET/Decorators` belongs here, and every raid or weather effect belongs in the preset lists. To add one, edit `MainViewModel.cs`:

1. Add it to `RawEffects`, `RaidPresets` or `WeatherPresets`.
2. Build it in `BuildEffect`.
3. Write the matching case in `BuildCodeSnippet`. The output is meant to be pasted into Chromatics.
4. Show its settings in `UpdateParamVisibility`.
5. Set starting values and colours in `ApplyDefaults`.

## Colours

- `ColorSlots` holds 1 to 16 colours. Use `SlotsRgb()` for decorators that take an array and `SlotRgb(i)` for single colours.
- `ColorBase` is the background and is not one of the slots.
