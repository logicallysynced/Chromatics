# Layer tests

Checks on what the layer processors show and when. Parent: [Tests](../AGENTS.md).

**Belongs here:** tests of effect recipes, raid timing and painting.
**Does not belong here:** saved layers and mappings ([Mapping](../Mapping/AGENTS.md)), the look of an animation ([Effects](../Effects/AGENTS.md)).

## Files

- `CatalogText.cs`: writes out everything an effect of the catalog is made of.
- `DeletedLayerTests.cs`: a deleted layer leaves the device.
- `EffectCatalogTests.cs`: every effect equals its text in `EffectCatalog.txt`, and runs on any size of device.
- `KeybindColorTests.cs`: the colour of a hotbar action.
- `LayersOnADeviceTests.cs`: key layers, the HP bar, the target cast bar, job gauges, the duty finder bell and raid effects on a device in the app's own surface.
- `RaidDirectorTests.cs`: when raid effects start, stop and change with the music.
- `RaidOverlaysTests.cs`: raid effects keep running, stay under dynamic layers, hide the background and come back with a device.

## Rules

- The delays and tempos here match the game's music. If a test fails after a change, the change is wrong.
- The tests cannot fake the game's memory. A layer under test has a `Show` method that takes the game data, and `Process` only reads it.
- Use `ManualClock` or a made-up time. Nothing here waits for real time.
- `RaidEffectState` and the effect seed are static, so mark the class `[Collection("Effects")]`.
