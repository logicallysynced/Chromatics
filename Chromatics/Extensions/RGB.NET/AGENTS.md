# RGB.NET add-ons

What Chromatics adds to RGB.NET. Parent: [Extensions](../AGENTS.md).

**Belongs here:** turning providers on and off, and names and helpers that every add-on folder uses.
**Does not belong here:** anything that fits a child folder: [Decorators](Decorators/AGENTS.md), [Devices](Devices/AGENTS.md) or [ColorCorrections](ColorCorrections/AGENTS.md).

## Files

- `ConsoleLoggerFactory.cs`: sends RGB.NET's warnings and errors to the console tab, leaves out repeats, and writes the rest with full error details to `verbose.log`.
- `DeviceHost.cs`: turns providers on and off, prepares new devices, and reports them found, lost, returned and removed.
- `EffectLedGroup.cs`: an LED group that takes effects and can be enumerated.
- `GradientMotion.cs`: movers and brushes for gradients, with speeds in degrees a second or cycles per beat.
- `IGroupDecorator.cs`: marks an effect that paints its group's LEDs itself.
- `LedPainting.cs`: draws a colour over the one an LED has.
- `Rgb.cs`: builds colours and clamps channels.
- `SurfaceDecorator.cs`: base class that steps an effect before any group draws, and logs the first failure of each.

## Rules

- `DeviceHost` owns the providers, not the surface. Call `CloseAsync` before disposing the surface, or smart lights are not put back.
- Device names and network errors can hold personal details. Give Sentry only the exception type, through `sentryMessage`.
- Add and remove providers through `DeviceHost`. RGB.NET throws on the blocking calls inside provider events.
- When devices change hands, no provider may wait for another without a limit. Vendor code can hang, and the other lights would stay dark.
- `SetReleasedAsync` gives devices back to their own apps. Providers without `SupportsControlHandoff` close their connection for it, so their devices are removed and come back as new objects.
- `SearchAgainAsync` is for a change a provider cannot see. It waits for a start that is still running.
- A provider in the `Ready` state has not listed its devices yet, and can still fail. Do not tell the user it is connected on that alone.
- `DeviceHost` events come from provider threads. Move to the UI thread before touching a view model.
- The surface needs `ClearAfterCommit` and `CompositeOverBlack` set to false. The defaults turn LEDs black when an effect leaves them alone.
- RGB.NET has no `new Color(int, int, int)`, and the version with alpha is a compile error. Use `Rgb.Of` and `Rgb.FromArgb`.
- RGB.NET steps a brush or gradient effect only while its brush is drawn. `SurfaceDecorator` steps on every update.
