# PlayStation provider hooks

Connects the `RGB.NET.Devices.PlayStation` library to Chromatics logging. The provider itself is a DLL in `Build Dependencies/RGB.NET/`. Parent guide: [device providers](../AGENTS.md).

**Belongs here:** glue between the external PlayStation provider and Chromatics.
**Does not belong here:** controller protocol or device code, which belongs in the RGB.NET repository.

## Files

- `PlayStationProviderHooks.cs`: forwards the library's trace lines to the console tab and logs a hint when no controller loads.

## Rules

- Only lines starting with `[RGB.NET.PlayStation]` are forwarded. Keep the prefix in step with the library.
- `EnsureInstalled` must stay safe to call on every enable, so the listener is added only once.
- Forward with `forwardToSentry: false`. These are local hardware messages.
