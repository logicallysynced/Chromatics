# Mapping tests

Tests for the layer store and the Mapping tab view models.

Parent: [tests guide](../AGENTS.md). Code under test: [Mapping view models](../../Chromatics/ViewModels/Mapping/AGENTS.md) and [Layers](../../Chromatics/Layers/AGENTS.md).

**Belongs here:** layer editing, ordering, key layout and saved device positions.
**Does not belong here:** other view model tests, which go in [ViewModels](../ViewModels/AGENTS.md); layer copy rules, which are in [Helpers](../Helpers/AGENTS.md).

## Files

- `LayerItemViewModelTests.cs`: card edits reach the layer store, and construction or an empty picker changes nothing.
- `LayerRequestTests.cs`: a request to start over survives the frame it arrives in.
- `MappingLayersTests.cs`: saved key positions, including that callers get a copy.
- `MappingViewModelTests.cs`: add, remove, move, duplicate, layout change and when key picks are saved. Also defines the `MappingLayers` collection and its temp folder.
- `VirtualDeviceViewModelLayoutTests.cs`: saved positions override the grid while defaults stay put.
- `VirtualDeviceViewModelTests.cs`: keycap rows, gaps, filtering, canvas size and rare keys.

## Rules

- `MappingLayers` is static. A test that uses or saves it must join the `MappingLayers` collection, so they run one at a time.
- Clear the layer store in the constructor and in `Dispose`. Key positions survive that, so use a new device GUID and clear its overrides.
- Some tests write layer types as positions, such as 1 for Highlight. A position change here means users' saved layers change too.
