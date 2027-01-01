# Device providers

Each folder is an RGB.NET 3.2 device provider that Chromatics maintains. `PlayStation` holds hooks for a provider built outside this repo.

**Belongs here:** providers, devices, update queues, discovery and wire protocols for hardware Chromatics drives itself.
**Does not belong here:** colour corrections ([ColorCorrections](../ColorCorrections/AGENTS.md)), effects ([Decorators](../Decorators/AGENTS.md)), provider loading ([Providers](../../../Core/Providers/AGENTS.md)), device add or remove ([Core](../../../Core/AGENTS.md)), and adoption windows ([Views](../../../Views/AGENTS.md)). Vendor SDK providers come from NuGet or from `Build Dependencies/RGB.NET/`.

## Files

- `ISwitchableDevice.cs`: what `RGBController` calls when the user turns one device off or on.

## Folders

- [Alienware](Alienware/AGENTS.md): AlienFX zones and per-key keyboards over HID.
- [DynamicLighting](DynamicLighting/AGENTS.md): Windows LampArray devices.
- [EVision](EVision/AGENTS.md): keyboards with EVision firmware.
- [Hue](Hue/AGENTS.md): bulbs behind a Philips Hue bridge.
- [LIFX](LIFX/AGENTS.md): LIFX lights on the LAN.
- [Nanoleaf](Nanoleaf/AGENTS.md): Nanoleaf panels on the LAN.
- [PlayStation](PlayStation/AGENTS.md): logging hooks for the controller provider.
- [QmkRawHid](QmkRawHid/AGENTS.md): QMK keyboards over Raw HID.
- [Redragon](Redragon/AGENTS.md): Redragon mice.
- [Yeelight](Yeelight/AGENTS.md): Yeelight lights on the LAN.

## Layout of a provider

| File | Job |
|---|---|
| `*RGBDeviceProvider` | Singleton that creates devices, either adopted ones or every one it finds |
| `*ClientDefinition` | What is needed to connect to one device |
| `*AdoptedDevice` | The record saved in the user's settings, for providers that save one |
| `*Device`, `*DeviceInfo` | The RGB.NET device and its name, type and model |
| `*UpdateQueue`, `*UpdateTrigger` | Sending colours and pacing them |
| `Protocol/` | Wire format and discovery, with no RGB.NET types where possible |

Nanoleaf is the best one to copy. It has a simulator and protocol tests in `Chromatics.Tests/Extensions/Nanoleaf`.

## Rules

- **Names are permanent.** `DeviceInfo.DeviceName` is hashed into the GUID that saved layers use. Renaming a device loses its layers.
- **LED ids are permanent** for the same reason. Keep the same id for the same physical light.
- **Save adopted devices by a hardware id** such as a serial or MAC address. IP addresses change.
- **`Update` gets only the LEDs that changed**, unless a flush was asked for. Keep per-LED state in the queue and patch it.
- **One trigger thread serves all devices of a provider.** A slow or sleeping `Update` delays the others.
- **Put lights back.** Capture a light's state before painting and restore it on exit and disable. Hue, LIFX and Nanoleaf do. Yeelight does not yet. QMK restores only its OpenRGB mode, on exit or provider disable.
- **`Instance` creates a provider when none exists.** `Dispose` clears it, so a later read builds a new one.
- **Dispose in order:** gate the queues, restore within a time limit, close handles, call `base.Dispose`, then clear `_instance`.
- **Expect devices to vanish.** Bulbs sleep and cables get pulled. Report it once in the console with `forwardToSentry: false` and keep the other devices running.
- **Discovery must not throw** to signal that nothing answered. Return null or an empty list.
- **Respect the device's rate.** LAN lights and HID firmware drop commands or lag when flooded, so each provider has its own trigger.

## Adding a provider

1. Add `device{Name}Enabled` and any adopted-device list to `Models/SettingsModel.cs`, off by default.
2. Add an entry to `DeviceProviders` and its setup to `ProviderSetup`. Launch loads it from there.
3. Add the tile in `DeviceToggleList` and, if new users should see it, in `FirstRunDialog`. A device that needs pairing or picking opens its own window from the toggle, as Hue and LIFX do.
4. If the queue needs gating or restoring on device disable, implement `ISwitchableDevice` on the device. A test checks that every device of ours does. For a slow restore, set `RestoresLights` on the entry.
5. If Windows Dynamic Lighting can also drive the hardware, add the vendor id to `DynamicLightingVendorOverlap`. The vendor provider wins by default.
6. Add the locale keys, protocol tests and a changelog entry.

## Dynamic Lighting

Windows lets an app control lights in the background only when it has a package identity. Chromatics gets one by registering the sparse package in `Resources/SparsePackage` through `SparsePackageRegistrar`. Registration errors only reach the log, so test a manifest change on a signed, installed build. CI checks that the manifest packs.
