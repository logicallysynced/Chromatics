# Mapping view models

State for the Mapping tab: devices, layer cards and on-screen keys.

Parent: [view models guide](../AGENTS.md). Controls are in [Mapping views](../../Views/Mapping/AGENTS.md).

**Belongs here:** layer editing, key selection, keycap layout and live preview state.
**Does not belong here:** Avalonia controls, which go in [Mapping views](../../Views/Mapping/AGENTS.md); the layer store, which is in [Layers](../../Layers/AGENTS.md).

## Files

- `DeviceOptionItem.cs`: one entry in the device picker.
- `KeycapViewModel.cs`: one on-screen key, with position, default position, colour and pick order.
- `LayerItemViewModel.cs`: one layer card. Each edit saves at once. It also holds the dynamic layer order and job gauge help.
- `LayerTypeOption.cs`: one entry in a layer type list, with its name already translated.
- `MappingViewModel.cs`: devices, layer list, key picking, preview, and default layers for a device with none.
- `RazerMouseLights.cs`: the names of the lights a Razer mouse can have. Add a model here once somebody has checked it.
- `VirtualDeviceViewModel.cs`: keycap geometry. Keyboards show the full layout. Other devices show draggable keys at their reported positions, or on a grid.

## Rules

- Changing a saved setting on a layer card writes to disk and sets `requestUpdate`. The constructor assigns backing fields so building a card saves nothing.
- Read type positions from `LayerItemViewModel.DynamicLayerOrder`. A second copy of the list goes stale.
- Layer cards subscribe to `LocalizationService`. Dispose a card before you drop it.
- The top of the list has the highest z-index, with Effect pinned there and Base at the bottom. Renumber after reordering.
- Key picks are saved when editing ends, which includes changing device and closing the app. Rebuilding the list keeps them.
- A picker writes -1 or null when its list is replaced. Setters ignore both.
- Only dynamic layers can be added, moved, duplicated or removed.
- Preview ticks arrive on a background thread. `OnPreviewTick` posts at most one UI update at a time.
- A keyboard with fewer than 20 LEDs draws as a flat grid. Only its view model is typed `LedMatrix`.
