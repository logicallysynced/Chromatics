# Extension tests

Tests for the code under `Chromatics/Extensions`.

Parent: [tests guide](../AGENTS.md). Child guide: [Nanoleaf](Nanoleaf/AGENTS.md). Code under test: [Extensions](../../Chromatics/Extensions/AGENTS.md).

**Belongs here:** screen capture and effect helper tests, and device provider tests in a folder per provider.
**Does not belong here:** colour and other helper tests, which go in [Helpers](../Helpers/AGENTS.md). Enum extension tests sit there too.

## Files

- `EffectRandomTests.cs`: a coin flip lands on both sides.
- `ScreenCaptureExtensionTests.cs`: screen capture can be stopped or disposed unused, and refuses to start after disposal.
- `AlienwareDeviceMatcherTests.cs`: a keyboard saved several times opens once and keeps its id.
- `AlienwareInterfaceCheckTests.cs`: ordinary keyboards and mice are not taken for Alienware lighting.
- `AudioFrameCollectorTests.cs`: short audio packets add up to full blocks with nothing lost.

## Rules

- No test starts a capture, so none needs a display. Keep it that way.
