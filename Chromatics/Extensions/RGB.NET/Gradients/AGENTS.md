# Custom gradients

A four-corner colour blend built on RGB.NET's gradient and texture base classes. Parent: [Extensions](../../AGENTS.md).

**Belongs here:** gradient and texture shapes that RGB.NET does not provide.
**Does not belong here:** decorators that move a gradient ([Decorators](../Decorators/AGENTS.md)) and gradients a layer assembles from stops ([Layers](../../../Layers/AGENTS.md)).

## Files

- `RectangularGradient.cs`: holds four corner colours. `GetColor` drives both axes from one value, so it samples a diagonal.
- `RectangularGradientTexture.cs`: blends the four corners across a size. It reads the corner fields and never calls `GetColor`.

## Rules

- Blend in `System.Drawing.Color`, then convert with `ColorHelper.ColorToRGBColor`.
- A change to the corner blend has to go in both files.
