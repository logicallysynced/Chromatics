# Device providers

Each folder is an RGB.NET 3.2 device provider that Chromatics maintains. Vendor SDK providers come from NuGet or from `Build Dependencies/RGB.NET/`. `PlayStation` holds hooks for a provider built outside this repo.

## Layout of a provider

| File | Job |
|---|---|
| `*RGBDeviceProvider` | Singleton that creates devices from `ClientDefinitions` |
| `*ClientDefinition` | What is needed to connect to one device |
| `*AdoptedDevice` | The record saved in the user's settings |
| `*Device`, `*DeviceInfo` | The RGB.NET device and its name, type and model |
| `*UpdateQueue`, `*UpdateTrigger` | Sending colours and pacing them |
| `Protocol/` | Wire format and discovery, with no RGB.NET types where possible |

Nanoleaf is the best one to copy. It has a simulator and protocol tests in `Chromatics.Tests/Extensions/Nanoleaf`.

## Rules

- **Names are permanent.** `DeviceInfo.DeviceName` is hashed into the GUID that saved layers use. Renaming a device loses its layers.
- **LED ids are permanent** for the same reason. Keep the same id for the same physical light.
- **Save adopted devices by a hardware id** such as a serial or MAC address. IP addresses change.
- **Put lights back.** LAN lights return to the colour and power state they had before Chromatics took over, both on exit and when the provider is turned off.
- **Expect devices to vanish.** Bulbs sleep and cables get pulled. Report it once in the console with `forwardToSentry: false` and keep the other devices running.
- **Discovery must not throw** to signal that nothing answered. Return null or an empty list.
- **Respect the device's rate.** LAN lights and HID firmware drop commands or lag when flooded, so each provider has its own trigger.

## Adding a provider

1. Add `device{Name}Enabled` and any adopted-device list to `Models/SettingsModel.cs`, off by default.
2. Load it in `RGBController.Setup()` inside the isolated loader.
3. Add the toggle in `SettingsViewModel` and in `FirstRunDialog`. A device that needs pairing or picking opens its own window from the toggle, as Hue and LIFX do.
4. If Windows Dynamic Lighting can also drive the hardware, add the vendor id to `DynamicLightingVendorOverlap`. The vendor provider wins by default.
5. Add the locale keys, protocol tests and a changelog entry.

## Dynamic Lighting

Windows lets an app control lights in the background only when it has a package identity. Chromatics gets one by registering the sparse package in `Resources/SparsePackage` through `SparsePackageRegistrar`. Registration errors only reach the log, so test a manifest change on a signed, installed build. CI checks that the manifest packs.
