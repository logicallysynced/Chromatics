# Provider registry

One entry per device provider, and the only way to load or unload one. Launch, Settings and the first-run wizard share it.

Parent: [Core](../AGENTS.md).

**Belongs here:** which setting turns a provider on, how the saved settings reach it, and loading order.
**Does not belong here:** the providers ([Devices](../../Extensions/RGB.NET/Devices/AGENTS.md)), their windows ([DeviceToggleList](../../ViewModels/AGENTS.md)), and attaching devices to the surface, which `RGBController` does.

## Files

- `DeviceProviderEntry.cs`: what the app knows about one provider, and the result of loading it.
- `DeviceProviders.cs`: the entries in launch order, with load, unload and saving the setting.
- `ProviderSetup.cs`: turns saved settings into a provider that is ready to load. Adopts devices on first use.

## Rules

- No field may name an RGB.NET or vendor type. Windows App Control can block those libraries, and a field would break Settings along with the provider. Providers are passed as `object`, and a test checks it.
- Setup runs at launch and again on every enable. Clear lists before filling them.
- Put a setting a provider needs in `ProviderSetup`, never in the Settings tile. Launch would miss it.
- Changes to one provider run one at a time, in the order they were asked for. `Load` and `Unload` run on the calling thread when nothing else is running, and queue otherwise. Await the task if you need the result.
- Use `LoadInBackground` for anything that searches the network.
- Save the setting before calling `Unload`. Launch reads it when the provider's turn comes.
- Set `RestoresLights` when disposing puts lights back, so exit closes those side by side within 30 seconds.
