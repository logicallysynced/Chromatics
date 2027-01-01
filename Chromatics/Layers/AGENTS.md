# Layers

Every tick, `GameController` walks the layers in z-order and calls `Process(layer)` on the processor for each layer's type. Processors are singletons shared by all layers of that type, so keep state per `layerID`.

## Layer types are saved as numbers

`layer.layerTypeindex` is written to the user's file and cast straight to `BaseLayerType` or `DynamicLayerType`. Renumbering or reordering a type turns users' layers into different ones.

To add a layer type:

1. Append it to the enum in `Enums/LayerTypes.cs`, using the next number.
2. For a dynamic layer, append it to `_dynamicLayerOrder` in `LayerItemViewModel`. Its position in that list must equal its enum value, even though the enum source lists `JobGaugeC` out of order.
3. Register the processor in `LayerProcessorFactory`. Unknown types throw.
4. For an effect layer, also add it to `EffectLayerProcessorFactory` in `LayerProcessor.cs`. The game loop runs that list for every effect layer.
5. Bump the layer file's `schemaVersion` and check that `SanitizeLayerTypeIndexes` covers the new value. See the [helpers guide](../Helpers/AGENTS.md).
6. Add the name and description to the locale files, and add tests.

## Cleaning up

- Store the layer's LED groups in `RGBController.GetLiveLayerGroups()[layerID]` at the end of `Process`.
- `layer.requestUpdate` means the type, keys or settings changed. `GameController` detaches the old groups before it calls the processor. The processor sets the flag back to false.
- Base and effect layers also get `RemoveAllDecorators()` there. That call releases the audio capture when a user leaves Audio Visualizer.
- Override `CleanupLayer` only for state the shared cleanup cannot see.
- Fade-mode processors must detach and clear their old groups before adding new ones. `Contains` compares references, so a new group never matches an old one and the list grows every tick.

## Saved mappings

- Background threads serialise the mappings. Replace dictionaries instead of editing them in place, as `SetDeviceKeyPosition` does.
- Get the next id from the highest key. `LastOrDefault()` on a `ConcurrentDictionary` returns any key.

## Raid effects

`RaidEffectProcessor` paints its own overlay group per layer, separate from the live layer groups, so a type change does not remove it.

- Add a fight as a case in `ApplyRaidEffect`. There is no other list to update.
- Decorator effects run on the overlay at z-index 500 and cover dynamic layers.
- Gradient effects put the decorator on the gradient, so `overlay.Decorators.Count` is 0. They use the base layer's z-index and dynamic layers stay on top.
- The base layer's group is detached every tick while an overlay runs, because its processor attaches it again every tick.
- `RaidEffectHighlightProcessor` covers highlight layers only. Gauges, trackers and cast bars keep showing game data.
