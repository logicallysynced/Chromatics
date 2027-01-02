# Shared contracts

Interfaces that let folders depend on a shape and not on a class. Parent guide: [Chromatics](../AGENTS.md).

**Belongs here:** interfaces used by more than one folder.
**Does not belong here:** interfaces with a single consumer, which sit next to it, such as the processor contracts in [Layers](../Layers/AGENTS.md).

## Files

- `IMappingLayer.cs`: one configured layer (device, type, z-index, keys, mode) as the game loop and processors see it.

## Rules

- `Layer` in `Layers/MappingLayers.cs` implements `IMappingLayer` and is saved to disk. A member change can change the layer file, see [Helpers](../Helpers/AGENTS.md).
- `requestUpdate` is a one-shot signal that tells the game loop and processors to rebuild a layer's LED groups.
