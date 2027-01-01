# Extensions

Helpers that extend framework and library types, the screen sampler, and the RGB.NET add-ons in subfolders. Parent: [the app project](../AGENTS.md).

**Belongs here:** extension methods, attributes and small wrappers around framework types.
**Does not belong here:** app services ([Core](../Core/AGENTS.md)) and saved files or shared helpers ([Helpers](../Helpers/AGENTS.md)).

Child guides:

- [RGB.NET add-ons](RGB.NET/AGENTS.md)
- [Decorators](RGB.NET/Decorators/AGENTS.md)
- [Device providers](RGB.NET/Devices/AGENTS.md)
- [Colour corrections](RGB.NET/ColorCorrections/AGENTS.md)

## Files

- `DisplayAttributeExtensions.cs`: the `LayerDisplay` attribute, holding a layer type's name, description and compatible modes.
- `EnumExtensions.cs`: reads attributes and display names from enum values.
- `GraphicsExtension.cs`: third-party GDI+ rounded rectangle and font metric helpers, in the `Plasmoid.Extensions` namespace.
- `JsonConverterExtensions.cs`: reflection type checks, casts and late-bound dictionaries for `DictionaryConverter`.
- `ScreenCaptureExtension.cs`: samples the game window, or primary monitor, into a main colour and horizontal bands.

## Rules

- `ScreenCaptureExtension` captures on its own thread while someone keeps calling `GetScreenColours`, and ends by itself 5 seconds after the last call.
- `GetScreenColours` returns null until the first sample is in.
- It skips near-black pixels and doubles saturation. Keep both, or the ambient layer changes look.
- `GraphicsExtension.cs` is Ms-PL code. Keep its header.
