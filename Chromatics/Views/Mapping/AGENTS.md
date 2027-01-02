# Mapping tab controls

The controls of the Mapping tab: the toolbar, the on-screen device and the layer list.

Parent: [views guide](../AGENTS.md). State lives in the [Mapping view models](../../ViewModels/Mapping/AGENTS.md).

**Belongs here:** AXAML and code-behind for layer editing, including drag handling, file pickers and confirmations.
**Does not belong here:** layer rules and key selection, which go in [view models](../../ViewModels/Mapping/AGENTS.md); saved layer data, which goes in [Layers](../../Layers/AGENTS.md).

## Files

- `LayerListView.axaml`: layer cards with type, mode, key editing, delete and drag to reorder.
- `MappingView.axaml`: tab layout, device picker, preview, layer import and export. Import replaces the layers of every device.
- `VirtualDeviceView.axaml`: keycap canvas with drag to reposition, identify, brightness, layout reset and layer copy.

## Rules

- `LayerListView` and `VirtualDeviceView` reset `ItemsSource` on first attach. Removing that brings back empty lists.
- `MappingView` subscribes to the parent `TabControl` on attach to refresh its tip. Keep the matching unsubscribe on detach.
- Keep the `ComboBoxItem` tooltip style scoped to `ComboBox.typeCombo`. On other combo boxes its compiled binding throws `InvalidCastException`.
- The card drag starts from a tunnelling `PointerPressed` handler on the list, on controls with the `dragHandle` class.
- `ComputeDropIndex` returns an insert-before index. Subtract one before `ObservableCollection.Move` when dragging down.
- A keycap press under 3 pixels of travel is a click. Clicks pick keys and drags save positions. Enter and Space pick the focused key.
- Save mappings off the UI thread after a drag. The first save stutters otherwise.
