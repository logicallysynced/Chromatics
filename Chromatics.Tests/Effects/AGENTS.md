# Effect recordings

Checks that every lighting effect still looks the way it did on RGB.NET 3.2. Parent: [Tests](../AGENTS.md).

**Belongs here:** recorded effect output, the code that plays effects back, and tests of what recordings cannot hold.
**Does not belong here:** tests of how an effect is built or configured, which go in [Extensions](../Extensions/AGENTS.md).

## Files

- `AudioVisualizerTests.cs`: sound in every format lights the bars, and one capture serves all devices. Uses made-up sound.
- `EffectGoldenTests.cs`: compares each effect with its recording.
- `EffectRecorder.cs`: runs an effect with fixed inputs, a fixed seed and fixed time steps, and returns the LED colours.
- `EffectStage.cs`: the surface and virtual device the recorder plays on.
- `EffectVariant.cs`: the devices, layouts and options each effect is played with.
- `LayerOrderTests.cs`: which of several stacked layers shows.
- `ManualClock.cs`: a clock the recorder moves by fixed steps.
- `SurfaceDecoratorTests.cs`: late frames, effects that fail, and a strobe that plays once.
- `TestBoard.cs`: a virtual device, and a surface with the options the app uses.

`Golden/` holds one compressed recording per effect. They were made on RGB.NET 3.2, before the move to 4.0. Strobe and Pulse were recorded again in 4.5.54, because the old ones held a rounding bug that cut their intervals to whole seconds.

## Rules

- Never record again to make a failing test pass. The recordings define the look users know.
- Recording is for a new effect, or a change of look the maintainer asked for. Set `CHROMATICS_RECORD` to the full path of `Golden`, run this class, and commit the new files. Existing recordings are only compared. To replace one, delete it first.
- A new effect is picked up by itself if it is a public, top-level class that implements `IGroupDecorator` or `IBrushDecorator`. If the recorder does not know a constructor argument, teach it in `EffectRecorder.Argument`.
- Add new variants at the end of the list, so the earlier part of every recording stays the same.
- These tests share the effect seed, so they never run beside other tests.
- Not recorded: devices placed in the Mappings tab, `AudioVisualizerEffect`, and time steps other than 50 ms.
