# Layers

The layer model, the live layer store and the code that picks a processor for each layer. Every tick, `GameController` walks the layers in z-order and calls `Process(layer)`. Read the [app project guide](../AGENTS.md) first.

**Belongs here:** the `Layer` model, saved mappings in memory, the processor base class and the factories.
**Does not belong here:** painting code (the child folders), file reading and writing ([Helpers](../Helpers/AGENTS.md)), animations ([Decorators](../Extensions/RGB.NET/Decorators/AGENTS.md)), layer UI ([ViewModels](../ViewModels/AGENTS.md)).

## Files

- `LayerProcessor.cs`: processor base class and LED lookups, plus `NoneProcessor` and `EffectLayerProcessorFactory`.
- `LayerProcessorFactory.cs`: maps base and dynamic types to processors, disposes the ones it handed out, and tells every processor about deleted layers.
- `MappingLayers.cs`: the `Layer` class, the live store, per-device settings, keyboard layout remapping, load and import.

## Child guides

| Folder | Holds |
|---|---|
| [BaseLayers](BaseLayers/AGENTS.md) | Backgrounds |
| [DynamicLayers](DynamicLayers/AGENTS.md) | Game data on chosen keys |
| [EffectLayers](EffectLayers/AGENTS.md) | Whole-device effects and raid effects |
| [Recipes](Recipes/AGENTS.md) | The list of raid and weather effects |

## Rules

- Processors are singletons shared by every layer of a type. Keep state per `layerID`.
- Processors run on the game loop thread. `surface.Updating` handlers run on the render thread, so lock state that both touch.
- `DisposeAll` runs on the return to the title screen, and new instances replace the old ones. Ask `LayerProcessorFactory` for base and dynamic processors instead of holding one.
- Several `Dispose` overrides clear the whole live group registry. Dispose processors only through `DisposeAll`.
- The game loop does not skip devices with effects switched off. A processor that paints effects checks `MappingLayers.IsDeviceEffectsEnabled` itself.
- Put processors in the `Chromatics.Layers` namespace, whatever their folder.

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
- `LayerProcessorFactory.ForgetDeletedLayers` removes the groups of deleted layers and calls `CleanupLayer` on every processor. Override it if a processor keeps groups elsewhere.
- `layer.requestUpdate` means the type, keys or settings changed. `GameController` detaches the old groups before it calls the processor. The processor sets it back to false, which clears only the requests made before `BeginFrame`.
- Base and effect layers also get `RemoveAllDecorators()` there. That call releases the audio capture when a user leaves Audio Visualizer.
- Override `CleanupLayer` only for state the shared cleanup cannot see. On a type change the game loop calls it on dynamic processors only.
- Fade-mode processors must detach and clear their old groups before adding new ones. `Contains` compares references, so a new group never matches an old one and the list grows every tick.

## Saved mappings

- Background threads serialise the mappings. Replace dictionaries instead of editing them in place, as `SetDeviceKeyPosition` does.
- Get the next id from the highest key. `LastOrDefault()` on a `ConcurrentDictionary` returns any key.
- `LoadMappings` can swap the layer dictionary for a new one. Call `GetLayers()` each time.
