# Effect layers and raid effects

Effects that cover a device, or override the user's layers, when something happens in the game. Read the [layers guide](../AGENTS.md) first.

**Belongs here:** effect layer processors, the raid overlay processors and their shared state.
**Does not belong here:** colours on chosen keys ([DynamicLayers](../DynamicLayers/AGENTS.md)), which raid effect plays and its settings ([Recipes](../Recipes/AGENTS.md)), reusable animations ([Decorators](../../Extensions/RGB.NET/Decorators/AGENTS.md)), effect toggles and palette entries ([Models](../../Models/AGENTS.md)).

## Files

- `CastingSuccess.cs`: ripple when your cast finishes. A cast last seen at 85% or more, or with at most 0.4 seconds left, counts as finished.
- `CutsceneAnimation.cs`: moving gradient in cutscenes outside instances, suppressed by raid effects and the victory fanfare.
- `DamageFlash.cs`: flash on HP loss. Ignores hits under 1.5% of max HP, and a change of job or maximum.
- `DeviceEffectProcessor.cs`: base class of the effects with a group of their own. Handles the switches, the group and the cleanup.
- `DutyFinderBell.cs`: flashes while a duty finder pop is waiting.
- `EffectZIndex.cs`: fixed stacking order of whole-device effects.
- `GoldSaucerVegas.cs`: rainbow in The Gold Saucer that replaces each device's background.
- `MusicGate.cs`: tells when the music of a fight has started.
- `RaidDirector.cs`: picks what to show from the zone, the music and cutscenes, with the timed opening of Arcadia.
- `RaidEffectHighlightProcessor.cs`: raid colour for the zone, painted over highlight-style dynamic layers only.
- `RaidEffectProcessor.cs`: takes the frame once per tick and passes the scene to the overlays of base layers.
- `RaidEffectState.cs`: state shared by the raid processors: zone, music, duty completion and hold delays.
- `RaidOverlays.cs`: paints a raid scene over each device's background.
- `StatusInflicted.cs`: ripple for a new harmful status, coloured by its palette entry, with a cooldown.

## Rules

- Every processor in `EffectLayerProcessorFactory` runs against each effect layer, and each owns its own group.
- Derive from `DeviceEffectProcessor`. Its group is made again when the layer changes: `OnNewGroup` stops the effect unless you override it, and the group keeps its brush.
- Take the z-index from `EffectZIndex`. When idle, use a transparent brush or detach.
- Effect processors live as long as the app. `DisposeAll` calls `CleanupLayer` on them instead of disposing them, so drop everything there. No processor runs on the title screen or after a disconnect.
- `SetBaseLayerEffect` is a flag per device. While Vegas mode holds it, the base processor skips that device.

## Raid effects

- Effects start on a beat of the music. Every delay is tuned by ear, so do not change one without the maintainer's word. `RaidDirectorTests` holds them.
- The game loop calls `RaidEffectProcessor.Update` once per tick, before the layers, and every device shows that scene. Keep time and music in `RaidDirector`, and what a device shows in `RaidOverlays`.
- A scene that equals the last one is left running, because starting it again would lose the beat. New light objects do start it again, since some effects keep the lights they started with.
- Raid overlays and the Vegas overlay are private. Type changes, `ResetLayerGroups` and `DisposeAll` do not remove them, so hide them from `Process`.
- Only `RaidEffectProcessor` writes raid state, through the director.
- Decorator effects leave the overlay detached and write LEDs directly, so attached dynamic layers paint over them. Gradient effects use the z-index of the background for the same reason.
- A `surface.Updating` hook keeps the base group detached while an overlay runs. Lock its ID set. It pauses animated backgrounds too, and `Hide` lets them go on.
- Keep `CutsceneViewerTestMode` false.
- To add a fight, see [Recipes](../Recipes/AGENTS.md).
