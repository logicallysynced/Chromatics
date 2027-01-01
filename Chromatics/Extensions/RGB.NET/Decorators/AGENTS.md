# Decorators

A decorator animates an LED group. Layers, raid effects and weather effects attach them, and each device gets its own instance.

## Keep the look

Users know these effects by sight. A refactor must produce the same colours, timing and movement. Compare before and after in the [harness](../../../../Chromatics.DecoratorHarnessUI/AGENTS.md).

## Grids

Effects that move across a device get rows and columns from `DeviceGridHelper.GetGrid(ledGroup)`. Do not build a grid another way. The helper tries, in order:

1. the keyboard layout the user picked
2. positions the user set in the Mappings tab
3. a made-up rectangle, wider than tall, based on the LED count

That gives every device a grid, so an effect must also look right on a one-row strip.

## Timing

- Animate from elapsed time, never from a frame count. The update rate changes when the app is idle and differs between devices.
- In the laser, circular pulse and ripple BPM effects, `beatsPerCycle` sets the speed. 1.0 is one sweep per beat, lower is faster and fractions are valid.

## Lifetime

- Undo in `OnDetached` what `OnAttached` set up, including event handlers and audio capture.
- Some decorators detach their group and write LEDs directly. A caller that needs the device to keep updating attaches the group again with a transparent brush, as `RaidEffectProcessor` does.
- Gradient decorators (`MoveBPM*Gradient*`) attach to the gradient. Remove them from the gradient when the effect stops.

## Adding one

Add it to the harness in the same commit. Chromatics and the harness must offer the same set. `RippleBrushDecorator` is the one still missing.
