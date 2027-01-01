# Compatibility layer

Gives effects on RGB.NET 4.0 the behaviour they had on 3.2, plus the few classes that had to be ported by hand. Parent: [side project](../AGENTS.md).

**Belongs here:** types the app will need once it runs on 4.0. Use the namespaces they will have there.
**Does not belong here:** test helpers, which go in [Tests](../Tests/AGENTS.md).

## Files

- `BrightnessCorrection.cs`: dims a device. Replaces the two identical 3.2 corrections.
- `DevicePresence.cs`: tells an unplugged device from a removed one.
- `EffectLedGroup.cs`: an LED group that takes effects and can be enumerated.
- `GradientMotion.cs`: turns BPM into a gradient speed. Replaces both `MoveBPM` decorators.
- `IGroupDecorator.cs`: marks an effect that paints its group's LEDs itself.
- `LedPainting.cs`: draws a colour over the one an LED has, as 3.2 did on every assignment.
- `Rgb.cs`: builds colours and clamps channels.
- `RippleBrushDecorator.cs`: 4.0 version of the brush-drawn ring.
- `ShotFlashDecorator.cs`: 4.0 version of the brush flash.
- `SurfaceDecorator.cs`: base class that steps an effect before any group draws.

## Rules

- On 3.2 the same names are aliases in [RgbNetCompat.cs](../../Chromatics/Extensions/RGB.NET/AGENTS.md). Change both together.
- The surface needs `ClearAfterCommit` and `CompositeOverBlack` set to false. The 4.0 defaults turn LEDs black when an effect leaves them alone.
- 4.0 has no `new Color(int, int, int)`, and the version with alpha always throws. Use `Rgb.Of`.
- 4.0 steps a brush or gradient effect only while its brush is drawn. `SurfaceDecorator` steps on every update, as 3.2 did. Gradient movers use the 4.0 behaviour, so they pause while hidden.
