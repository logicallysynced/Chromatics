# Base layers

Processors that paint a device's background, under every other layer. Read the [layers guide](../AGENTS.md) first.

**Belongs here:** one processor for each `BaseLayerType`.
**Does not belong here:** colours on chosen keys ([DynamicLayers](../DynamicLayers/AGENTS.md)), event and raid effects ([EffectLayers](../EffectLayers/AGENTS.md)), animation code ([Decorators](../../Extensions/RGB.NET/Decorators/AGENTS.md)), screen sampling ([Extensions](../../Extensions/AGENTS.md)).

## Files

- `AudioVisualizer.cs`: attaches the audio spectrum decorator, which writes LEDs itself while the group stays detached.
- `BattleStance.cs`: one colour in combat and another out of it.
- `Black.cs`: holds the background black.
- `JobClasses.cs`: colours the background by current job.
- `ReactiveWeather.cs`: colour for the zone and weather, or the animation [Recipes](../Recipes/AGENTS.md) has for it. Rebuilt only when an input changes.
- `ScreenCapture.cs`: horizontal gradient sampled from the game window.
- `Static.cs`: the palette base colour.

## Rules

- Return early while `RGBController.IsBaseLayerEffectRunning(layer.deviceGuid)`. Another effect owns the background then.
- A background of one colour derives from `SolidColorProcessor`. Others keep one group per layer at `layer.zindex` and build it again after `requestUpdate`, when it is gone from the registry.
- A disabled base layer paints black.
- Attach the group on every tick. Raid effects and Vegas mode take it off.
- Tie audio capture and similar resources to a decorator and release them in `OnDetached`. A type change only removes decorators and detaches groups.
- Weather colours are found by field name, `Weather<Name>Base` in `PaletteColorModel`. A renamed field silently falls back to the unknown colour.

## Adding one

Follow the steps in the [layers guide](../AGENTS.md).
