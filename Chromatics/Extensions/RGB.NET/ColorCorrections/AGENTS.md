# Brightness corrections

RGB.NET `IColorCorrection` types that dim a device without changing any effect. Parent: [Extensions](../../AGENTS.md).

**Belongs here:** corrections applied to a device's colours.
**Does not belong here:** effects ([Decorators](../Decorators/AGENTS.md)) and hardware protocols ([Devices](../Devices/AGENTS.md)).

## Files

- `GlobalBrightnessCorrection.cs`: the app-wide brightness percentage, a singleton added to every device.
- `PerDeviceBrightnessCorrection.cs`: one device's percentage. `RGBController` keeps one per device GUID. It multiplies with the global one.

## Rules

- RGB.NET applies a device's corrections before the colours reach its update queue.
- Keep the percentage `volatile` and clamped to 0 to 100. The render thread reads it while other code writes it.
- Scale red, green and blue only. Keep alpha.
- Hue also needs brightness on the bridge's own channel, because uniform RGB scaling leaves chromaticity unchanged.
- Naming these types loads `RGB.NET.Core`. Early startup code references them inside a lambda so a blocked DLL can be caught, as `AppSettings` does.
