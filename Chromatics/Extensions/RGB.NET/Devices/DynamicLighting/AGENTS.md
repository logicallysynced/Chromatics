# Windows Dynamic Lighting provider

Drives any device Windows exposes as a `LampArray`. General provider rules and the package identity requirement are in the [parent guide](../AGENTS.md).

**Belongs here:** LampArray adoption, hot-plug, lamp layout and vendor overlap.
**Does not belong here:** sparse package registration, which lives in [Core](../../../../Core/AGENTS.md).

## Files

- `DynamicLightingClientDefinition.cs`: one device's id, name and lamps.
- `DynamicLightingDevice.cs`: maps lamps to LED ids and positions. Goes dark when it is turned off or Chromatics closes.
- `DynamicLightingDeviceInfo.cs`: adds the vendor name and a "(Dynamic Lighting)" suffix to the device name.
- `DynamicLightingKeyMap.cs`: `LedId.Keyboard_*` to Windows virtual key table used to find key lamps.
- `DynamicLightingRGBDeviceProvider.cs`: adopts the devices Windows lists. Leaves those of an enabled vendor provider alone, and takes them once it is off.
- `DynamicLightingUpdateQueue.cs`: sends changed lamps in one call while Windows allows this app to write.
- `DynamicLightingVendorOverlap.cs`: USB vendor ids shared with vendor providers, and vendor display names.
- `LostControlNotice.cs`: when to tell the user that Windows gave their lights to another app.
- `WindowsLamps.cs`: the only file that calls `LampArray` and the device watcher. Tests replace it.

## Rules

- Skip writes when `IsConnected` or `IsEnabled` is false. A `COMException` means Windows took the device, so do not report it.
- Do not release a device by setting `LampArray.IsEnabled = false`. It broke re-enabling in the same session.
- `Show` gets the whole buffers. Keep padding the unused tail, or stale entries repaint lamps with old colours.
- Windows drops our colours while another app has the lights. The queue paints everything again once they are ours.
- Razer, Logitech, ASUS, MSI, SteelSeries and Alienware win while they are on. Corsair and Cooler Master do not, because they are on by default and would take working devices away from users who only use Dynamic Lighting.
- Darfon and Chicony also make keyboards for other brands, so Alienware only wins for devices it has adopted.
- Windows cannot say what the lamps showed, so they go dark.
- Vendor providers win unless the user sets `dynamicLightingBypassConflictCheck`. Call `DeviceProviders.ShareDevicesAgain` after a change to that choice, because Windows does not report one.
