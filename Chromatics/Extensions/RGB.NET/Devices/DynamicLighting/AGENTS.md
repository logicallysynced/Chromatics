# Windows Dynamic Lighting provider

Drives any device Windows exposes as a `LampArray`. General provider rules and the package identity requirement are in the [parent guide](../AGENTS.md).

**Belongs here:** LampArray adoption, hot-plug, lamp layout and vendor overlap.
**Does not belong here:** sparse package registration, which lives in [Core](../../../../Core/AGENTS.md).

## Files

- `DynamicLightingClientDefinition.cs`: one device's id, name and live `LampArray`.
- `DynamicLightingDevice.cs`: maps lamps to LED ids and positions, and paints all lamps black on shutdown.
- `DynamicLightingDeviceInfo.cs`: adds the vendor name and a "(Dynamic Lighting)" suffix to the device name.
- `DynamicLightingKeyMap.cs`: `LedId.Keyboard_*` to Windows virtual key table used to find key lamps.
- `DynamicLightingRGBDeviceProvider.cs`: adopts devices at load and when Windows reports one, skipping ones an enabled vendor provider owns.
- `DynamicLightingUpdateQueue.cs`: sends changed lamps in one call while Windows allows this app to write.
- `DynamicLightingVendorOverlap.cs`: USB vendor ids shared with vendor providers, and vendor display names.
- `LostControlNotice.cs`: when to tell the user that Windows gave their lights to another app.

## Rules

- Skip writes when `IsConnected` or `IsEnabled` is false. A `COMException` means Windows took the device, so do not report it.
- Do not release a device by setting `LampArray.IsEnabled = false`. It broke re-enabling in the same session.
- `SetColorsForIndices` gets the whole buffers. Keep padding the unused tail, or stale entries repaint lamps with old colours.
- Windows drops our colours while another app has the lights. The queue paints everything again once they are ours.
- Vendor providers win unless the user sets `dynamicLightingBypassConflictCheck`.
