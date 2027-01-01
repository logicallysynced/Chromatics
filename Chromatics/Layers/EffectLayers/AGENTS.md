# Effect layers and raid effects

Effects that cover a device, or override the user's layers, when something happens in the game. Read the [layers guide](../AGENTS.md) first.

**Belongs here:** effect layer processors, the raid overlay processors and their shared state.
**Does not belong here:** colours on chosen keys ([DynamicLayers](../DynamicLayers/AGENTS.md)), weather animations ([BaseLayers](../BaseLayers/AGENTS.md)), reusable animations ([Decorators](../../Extensions/RGB.NET/Decorators/AGENTS.md)), effect toggles and palette entries ([Models](../../Models/AGENTS.md)).

## Files

- `CastingSuccess.cs`: ripple when your cast finishes. A cast last seen at 85% or more counts as finished.
- `CutsceneAnimation.cs`: moving gradient in cutscenes outside instances, suppressed by raid effects and the victory fanfare.
- `DamageFlash.cs`: flash on HP loss, ignoring hits under 1.5% of max HP.
- `DutyFinderBell.cs`: flashes while a duty finder pop is waiting.
- `EffectZIndex.cs`: fixed stacking order of whole-device effects.
- `GoldSaucerVegas.cs`: rainbow in The Gold Saucer that replaces each device's background.
- `RaidEffectHighlightProcessor.cs`: raid colour for the zone, painted over highlight-style dynamic layers only.
- `RaidEffectProcessor.cs`: raid animation for the zone over base layers, with music-timed starts and fight choreography.
- `RaidEffectState.cs`: state shared by the raid processors: zone, music, duty completion and hold delays.
- `StatusInflicted.cs`: ripple for a new harmful status, coloured by its palette entry, with a cooldown.

## Rules

- Every processor in `EffectLayerProcessorFactory` runs against each effect layer, and each owns its own group.
- Add the group with `RGBController.RegisterLiveLayerGroup` and rebuild it once it leaves the registry. An earlier processor can clear `requestUpdate` in the same tick.
- Take the z-index from `EffectZIndex`. When idle, use a transparent brush or detach.
- Effect processors live as long as the app. `DisposeAll` does not reach them, so reset state inside `Process`.
- `SetBaseLayerEffect` is one global flag. While Vegas mode holds it, base processors on every device skip.

## Raid effects

- Raid overlays are private. Type changes, `ResetLayerGroups` and `DisposeAll` do not remove them, so detach them from `Process`.
- Each device has its own overlay. Track progress per `layerID`, or the first device uses up a shared flag.
- Only `RaidEffectProcessor` writes raid state. The highlight processor can run first.
- Decorator effects leave the overlay detached and write LEDs directly, so attached dynamic layers paint over them.
- Gradient effects put the decorator on the gradient. Rebuild when the overlay brush is not a `TextureBrush`, because the overlay's decorator count stays 0.
- A `surface.Updating` hook keeps the base group detached while an overlay runs. Lock its ID set.
- Keep `CutsceneViewerTestMode` false.

## Adding a fight

1. Add a case to `ApplyRaidEffect`, using the zone name from `GameHelper.GetZoneNameById`.
2. Add a case to `TryGetRaidHighlightColor`.
3. Add the colours to `PaletteColorModel`.
4. Put any start or transition delay for that zone in `RaidEffectState`.
