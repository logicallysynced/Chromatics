# Effect recordings

Checks that every lighting effect still looks the way it did on RGB.NET 3.2. Parent: [Tests](../AGENTS.md).

**Belongs here:** recorded effect output and the code that plays effects back.
**Does not belong here:** tests of how an effect is built or configured, which go in [Extensions](../Extensions/AGENTS.md).

## Files

- `EffectGoldenTests.cs`: compares each effect with its recording.
- `EffectRecorder.cs`: runs an effect with fixed inputs, a fixed seed and fixed time steps, and returns the LED colours.
- `EffectStage.cs`: the RGB.NET 3.2 surface and virtual device the recorder plays on.

`Golden/` holds one compressed recording per effect. [Chromatics.RgbNet4](../../Chromatics.RgbNet4/AGENTS.md) runs the same tests on RGB.NET 4.0.

## Rules

- Never record again to make a failing test pass. The recordings define the look users know.
- Recording is for a new effect, or a change of look the maintainer asked for. Set `CHROMATICS_RECORD` to the full path of `Golden`, run this class, and commit only the files you meant to change.
- A new effect is picked up by itself once it implements `IGroupDecorator`. If the recorder does not know a constructor argument, teach it in `EffectRecorder.Argument`.
- `AudioVisualizerEffect` is left out because it listens to real audio.
- These tests share the effect seed and the keyboard layout setting, so they never run beside other tests.
