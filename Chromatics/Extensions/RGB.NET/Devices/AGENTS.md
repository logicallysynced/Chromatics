# Device providers

Each folder is an RGB.NET device provider that Chromatics maintains. All of them build on the base classes in this folder.

**Belongs here:** providers, devices, update queues, discovery and wire protocols for hardware Chromatics drives itself.
**Does not belong here:** colour corrections ([ColorCorrections](../ColorCorrections/AGENTS.md)), effects ([Decorators](../Decorators/AGENTS.md)), provider loading ([Providers](../../../Core/Providers/AGENTS.md)), device add or remove ([Core](../../../Core/AGENTS.md)), and adoption windows ([Views](../../../Views/AGENTS.md)). Vendor SDK providers, including PlayStation, come from NuGet.

## Files

- `ISwitchableDevice.cs`: what `RGBController` calls when the user turns one device off or on.
- `LedUpdateExtensions.cs`: lets a loop split an LED update into its id and colour.
- `OwnDevice.cs`: base of our devices. Pausing, shutdown and closing the connection.
- `OwnDeviceProvider.cs`: base of our providers. Searching, ids, replugging, and putting lights back.
- `OwnUpdateQueue.cs`: base of our queues. Drops frames while paused, sends a failed frame again, and wakes or puts back a light.
- `UsbBus.cs`: the USB devices Windows lists, and the search for the one interface that takes lighting commands. Tests replace it with simulated ones.
- `UsbDeviceProvider.cs`: base for USB devices. Searches again when Windows reports a change.

## Folders

- [Alienware](Alienware/AGENTS.md): AlienFX zones and per-key keyboards over HID.
- [DynamicLighting](DynamicLighting/AGENTS.md): Windows LampArray devices.
- [EVision](EVision/AGENTS.md): keyboards with EVision firmware.
- [Hue](Hue/AGENTS.md): bulbs behind a Philips Hue bridge.
- [LIFX](LIFX/AGENTS.md): LIFX lights on the LAN.
- [Nanoleaf](Nanoleaf/AGENTS.md): Nanoleaf panels on the LAN.
- [QmkRawHid](QmkRawHid/AGENTS.md): QMK keyboards over Raw HID.
- [Redragon](Redragon/AGENTS.md): Redragon mice.
- [Yeelight](Yeelight/AGENTS.md): Yeelight lights on the LAN.

## Layout of a provider

| File | Job |
|---|---|
| `*RGBDeviceProvider` | Opens devices, either adopted ones or every one it finds, and sets how often they are sent to |
| `*ClientDefinition` | What is needed to connect to one device |
| `*AdoptedDevice` | The record saved in the user's settings, for providers that save one |
| `*Device`, `*DeviceInfo` | The RGB.NET device and its name, type and model |
| `*UpdateQueue` | Sending colours |
| `Protocol/` | Wire format and discovery, with no RGB.NET types where possible |

Nanoleaf is the best one to copy. Simulators for it and the other smart lights are in `Chromatics.Tests/Extensions`.

## Rules

- **Names are permanent.** `DeviceInfo.DeviceName` is hashed into the GUID that saved layers use. Renaming a device loses its layers.
- **LED ids are permanent** for the same reason. Keep the same id for the same physical light. If that is not possible, report the old ids as `EarlierLights`, see [Saved devices](../../../Helpers/SavedDevices/AGENTS.md).
- **Save adopted devices by a hardware id** such as a serial or MAC address. IP addresses change.
- **`Paint` gets only the LEDs that changed**, unless the whole frame is sent again. Keep per-LED state in the queue and patch it. Return false when the frame did not arrive, and mark LEDs as sent only after it did.
- **The first frame is sent in full.** A device still shows its last colours, so LEDs that start black count too.
- **One update loop serves all devices of a provider.** A slow or sleeping `Paint` delays the others.
- **Put lights back.** Capture a light's state before painting and show it in `ShowOriginalAsync`. `OwnUpdateQueue` keeps waking and putting back apart when the user clicks quickly. Hue, LIFX, Nanoleaf, Yeelight and QMK do. Alienware, EVision and Redragon cannot be asked what they show, and neither can Windows, so Dynamic Lighting turns its lamps dark.
- **`MakeId` names the hardware.** Use a serial or MAC address, or the USB ids and product name. An address or port in it makes a moved device a new one.
- **A provider object can stop and start again.** That happens when devices are released to other apps, so reset the state of a session in `OnDisconnected`. Turning a provider on again in Settings creates a new object, so keep nothing static.
- **The device closes its own connection** in `Close`. The base class calls it after the restore.
- **Look for missing devices again.** Override `IsAnyMissing`, skip devices that `IsKeyOpen` finds, and report a missing one with `ReportMissing`. Call `LoseConnection` when a connection dies, so the device is opened again.
- **RGB.NET does not search on a schedule.** `OwnDeviceProvider` does, every 30 seconds while `IsAnyMissing` or `KeepsSearching` is true. Call `TryAgainLater` for a device that is there but could not be opened, and `TryUnreadableAgain` for a USB interface that does not say what it is for.
- **Nobody may drop a task that can still fail.** Call `OnLateFailure` on one you stop waiting for, or its error closes Chromatics with the crash dialog.
- **Expect devices to vanish.** Bulbs sleep and cables get pulled. Report it once in the console with `forwardToSentry: false` and keep the other devices running.
- **Discovery must not throw** to signal that nothing answered. Return null or an empty list.
- **Respect the device's rate.** LAN lights and HID firmware drop commands or lag when flooded, so each provider sets `MinUpdateInterval` on its loop.

## Adding a provider

1. Add `device{Name}Enabled` and any adopted-device list to `Models/SettingsModel.cs`, off by default.
2. Add an entry to `DeviceProviders` and its setup to `ProviderSetup`. Launch loads it from there.
3. Add the tile in `DeviceToggleList` and, if new users should see it, in `FirstRunDialog`. A device that needs pairing or picking opens its own window from the toggle, as Hue and LIFX do.
4. Build on `OwnDeviceProvider`, or `UsbDeviceProvider` for USB, with `OwnDevice` and `OwnUpdateQueue`. Call `PauseIfDisabled` on each new device before anything is sent to it.
5. If Windows Dynamic Lighting can also drive the hardware, add the vendor id to `DynamicLightingVendorOverlap`. The vendor provider wins by default.
6. Add the locale keys, protocol tests and a changelog entry.

## Dynamic Lighting

Windows lets an app control lights in the background only when it has a package identity. Chromatics gets one by registering the sparse package in `Resources/SparsePackage` through `SparsePackageRegistrar`. Registration errors only reach the log, so test a manifest change on a signed, installed build. CI checks that the manifest packs.
