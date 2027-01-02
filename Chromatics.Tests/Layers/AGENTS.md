# Layer tests

Checks on what the layer processors show and when. Parent: [Tests](../AGENTS.md).

**Belongs here:** tests of effect recipes, raid timing and painting.
**Does not belong here:** saved layers and mappings ([Mapping](../Mapping/AGENTS.md)), the look of an animation ([Effects](../Effects/AGENTS.md)).

## Files

- `BarLayerLifeTests.cs`: every bar through edits, replugs, logouts and two devices.
- `BarLayerMatrixTests.cs`: every bar with every kind of value, mode and number of keys.
- `BarLayers.cs`: how to set each bar's value and which colours it uses.
- `BaseLayerTests.cs`: the backgrounds.
- `CatalogText.cs`: writes out everything an effect of the catalog is made of.
- `DeletedLayerTests.cs`: a deleted or replaced layer leaves the device.
- `EffectCatalogTests.cs`: every effect equals its text in `EffectCatalog.txt`, which is stored beside it, and runs on any size of device.
- `EffectLayerTests.cs`: when each effect of the effect layer starts and stops.
- `JobGaugeLayerTests.cs`: the three gauges of every job.
- `KeyLayerTests.cs`: layers that colour keys one by one or all alike.
- `KeybindColorTests.cs`: the colour of a hotbar action.
- `LayerBench.cs`: base class with a fake game, fake devices and a palette whose colours are all different.
- `LayersOnADeviceTests.cs`: key layers, the HP bar, the target cast bar, job gauges, the duty finder bell and raid effects on a device in the app's own surface.
- `PlayerLayerTests.cs`: HP, MP, castbar and experience.
- `RaidDirectorTests.cs`: when raid effects start, stop and change with the music.
- `RaidOverlaysTests.cs`: raid effects keep running, stay under dynamic layers, hide the background and come back with a device.
- `TargetLayerTests.cs`: target and focus target HP and castbars, and enmity.

## Rules

- The delays and tempos here match the game's music. If a test fails after a change, the change is wrong.
- Nothing here reads the game's memory. Set the fields of `FakeGame` and call `Tick`, which runs the real game loop over the layers.
- A class built on `LayerBench` changes the shared palette and puts devices on the app's surface, so it goes in the collection below too.
- Use `ManualClock` or a made-up time. Nothing here waits for real time.
- `RaidEffectState` and the effect seed are static, so mark the class `[Collection("Effects")]`.
