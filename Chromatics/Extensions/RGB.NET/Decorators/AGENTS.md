# Decorators

Timed lighting effects and the grid helper they share. Layers, raid effects and weather effects attach them. In the app each device gets its own instance. Parent: [Extensions](../../AGENTS.md).

**Belongs here:** code that animates LEDs, brushes or gradients over time.
**Does not belong here:** deciding when an effect runs ([Layers](../../../Layers/AGENTS.md)) and gradient shapes ([Gradients](../Gradients/AGENTS.md)).

## Files

"Grid" means the effect places LEDs by row and column.

- `ArenaLightShowDecorator.cs`: shimmering sine pulses with a random phase per LED, cycling colours. No grid.
- `AudioFrameCollector.cs`: joins short audio packets into blocks long enough for `AudioVisualizerEffect` to analyse.
- `AudioVisualizerEffect.cs`: spectrum bars driven by system audio. Starts loopback capture in its constructor. Grid.
- `BlockFallEffect.cs`: coloured square blocks sliding across the device in one of four directions. Grid.
- `BlueParticlesEffect.cs`: soft dots that rise, drift and fade. Grid.
- `BPMBlueParticlesEffect.cs`: a burst of fading dots at random places on each beat. Grid.
- `BPMChaseDecorator.cs`: a comet lapping the edge every four beats; inner LEDs follow their nearest edge. Grid.
- `BPMChaseRandom.cs`: a new random handful of LEDs each beat, with optional crossfade. No grid.
- `BPMCircularPulseEffect.cs`: a ring expanding from a random point each beat. Grid.
- `BPMCloudsEffect.cs`: drifting noise clouds over a sky colour, brighter on each beat. Grid.
- `BPMEqualizerEffect.cs`: fake equalizer bars that jump on each beat and fall. Ignores audio. Grid.
- `BPMFastStarfieldDecorator.cs`: quick twinkling stars. `fadeSpeed` sets the pace; BPM only jitters start times. No grid.
- `BPMHeartbeatEffect.cs`: a double ring from the centre on each beat. Grid.
- `BPMLaserEffect.cs`: fires one beam across the device each beat. Grid.
- `BPMLaserEffect2.cs`: keeps a fixed number of beams in flight; BPM sets their speed. Grid.
- `BPMMatrixEffect.cs`: falling streaks with fading tails, speed tied to BPM. Grid.
- `BPMPinwheelEffect.cs`: spinning spiral blades, one blade step per cycle. Grid.
- `BPMPWMDecorator.cs`: on each beat LEDs crossfade linearly to new colours in groups. No grid.
- `BPMRippleDecorator.cs`: rings from the centre on each beat. Grid.
- `BPMSINDecorator.cs`: like `BPMPWMDecorator` with sine easing. No grid.
- `BPMSnowstormDecorator.cs`: swaying flakes blowing in one of eight directions, speed set in beats. Grid.
- `BPMSpinnerEffect.cs`: a rotating radar wedge. Grid.
- `BPMStarfieldDecorator.cs`: a fresh batch of fading stars each beat. No grid.
- `BPMThunderstrikeEffect.cs`: decaying flashes on random LEDs each beat, bigger every Nth beat. No grid.
- `BPMWireframeEffect.cs`: mirrored pairs of bars leaving the centre each beat, in cycling hues. Grid.
- `CircularPulseEffect.cs`: rings from random points on a timer. Grid.
- `CloudsEffect.cs`: scrolling noise clouds over a sky colour. Grid.
- `DeviceGridHelper.cs`: builds the row and column grid. Not a decorator.
- `EffectRandom.cs`: where effects get their random numbers. Tests seed it to make runs repeatable.
- `FastStarfieldDecorator.cs`: twinkling stars with a density multiplier. No grid.
- `FireEffect.cs`: flickering flames, hottest on the bottom rows. Grid.
- `LaserEffect.cs`: beams spawned on a timer. Declares `LaserDirection` for all laser effects. Grid.
- `MatrixEffect.cs`: falling streaks with flicker. Declares `MatrixDirection`, also used by the BPM version. Grid.
- `MoveBPMDiagonalGradientDecorator.cs`: moves a gradient one cycle per beat. Direction only picks the sign. Gradient.
- `MoveBPMGradientDecorator.cs`: moves a gradient one cycle per beat, forward or back. Gradient.
- `OneShotPulseEffect.cs`: a single ring from the centre. Grid.
- `PinwheelEffect.cs`: spinning spiral blades, speed in degrees per second. Grid.
- `PulseDecorator.cs`: keyboards ripple out from Y by hard-coded key lists; other devices fade whole. No grid.
- `ReactiveKeyboardEffect.cs`: a ring from a chosen key, once or repeating. Grid.
- `RippleBrushDecorator.cs`: a ring drawn as a brush, so layers below show around it. Grid.
- `ShotFlashDecorator.cs`: flashes a brush's opacity with an attack and release envelope. No grid.
- `SnowstormDecorator.cs`: swaying flakes. Declares `SnowDirection`, also used by the BPM version. Grid.
- `StarfieldDecorator.cs`: LEDs fading in and out at random, at least one star on tiny devices. No grid.
- `StrobeDecorator.cs`: all free LEDs flash and fade together, optionally at random intervals. No grid.
- `WireframeEffect.cs`: mirrored rainbow bars leaving the centre. Holds helpers `BPMWireframeEffect` shares. Grid.

## Rules

- Keep the look. Users know these effects by sight. A refactor keeps colours, timing and movement. [Recordings](../../../../Chromatics.Tests/Effects/AGENTS.md) check this.
- Get random numbers from `EffectRandom.Create()`, never `new Random()` or the clock. Recordings depend on it.
- Group effects use `EffectLedGroup`, `SurfaceDecorator`, `IGroupDecorator`, `Rgb.Of` and `led.Paint`, so they also build on [RGB.NET 4.0](../../../../Chromatics.RgbNet4/AGENTS.md).
- Build grids only with `DeviceGridHelper.GetGrid`, once, in the constructor. It tries the keyboard layout, then Mappings tab positions, then a made-up rectangle.
- Paint LEDs missing from the grid with the base colour. Check a strip and a single LED.
- Animate from elapsed time, never a frame count. The update rate changes when idle.
- `beatsPerCycle` is beats per cycle: 1.0 is one per beat, lower is faster, fractions are valid. Each effect sets its own minimum.
- Every `IGroupDecorator` detaches its group in `OnAttached` and calls `led.Paint` itself. `OnDetached` does not attach it again.
- Those writes happen before brushes render, so an opaque group attached to the same LEDs paints over them. To composite, write an `IBrushDecorator`.
- Release in `OnDetached` whatever the constructor or `OnAttached` acquired. An unattached `AudioVisualizerEffect` keeps capturing.
- Create a new instance instead of reattaching one. Some null or clear their state on detach.
- Owners remove a decorator once its `IsFinished` is true. Others, such as `ShotFlashDecorator`, call `Detach()` themselves.
- Gradient decorators attach to the gradient, so remove them from the gradient. They use the `RGB.NET.Presets.Decorators` namespace.
- Audio arrives on a capture thread. Guard shared state, as `_peakLock` does.
- `Color` channels read as 0 to 1. `Rgb.Of` takes whole numbers from 0 to 255, or four fractions with alpha first.

## Adding one

Add it to the harness in the same commit. Chromatics and the harness offer the same set. `RippleBrushDecorator` is the one still missing.
