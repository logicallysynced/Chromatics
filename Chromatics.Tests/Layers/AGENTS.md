# Layer tests

Checks on what the layer processors show and when. Parent: [Tests](../AGENTS.md).

**Belongs here:** tests of effect recipes, raid timing and painting.
**Does not belong here:** saved layers and mappings ([Mapping](../Mapping/AGENTS.md)), the look of an animation ([Effects](../Effects/AGENTS.md)).

## Files

- `DeletedLayerTests.cs`: a deleted layer leaves the device.
- `EffectCatalogTests.cs`: the tempo of every fight, and that each recipe runs on any size of device.
- `KeybindColorTests.cs`: the colour of a hotbar action.
- `RaidDirectorTests.cs`: when raid effects start, stop and change with the music.
- `RaidOverlaysTests.cs`: raid effects keep running, stay under dynamic layers and change on every device.

## Rules

- The delays and tempos here match the game's music. If a test fails after a change, the change is wrong.
- Use `ManualClock` or a made-up time. Nothing here waits for real time.
- `RaidEffectState` and the effect seed are static, so mark the class `[Collection("Effects")]`.
