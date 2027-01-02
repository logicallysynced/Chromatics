# Extension tests

Tests for the code under `Chromatics/Extensions`.

Parent: [tests guide](../AGENTS.md). Child guides: [DynamicLighting](DynamicLighting/AGENTS.md), [Nanoleaf](Nanoleaf/AGENTS.md), [SmartLights](SmartLights/AGENTS.md), [Usb](Usb/AGENTS.md). Code under test: [Extensions](../../Chromatics/Extensions/AGENTS.md).

**Belongs here:** screen capture and effect helper tests, Alienware protocol checks, and device provider tests in a folder per provider.
**Does not belong here:** colour and other helper tests, which go in [Helpers](../Helpers/AGENTS.md). Enum extension tests sit there too.

## Files

- `EffectRandomTests.cs`: a coin flip lands on both sides.
- `LostControlNoticeTests.cs`: when to say that Windows gave the lights to another app.
- `ScreenCaptureExtensionTests.cs`: the screen capture runs once while it is asked for, ends when it is not, and survives a failed sample.
- `AlienwareDeviceMatcherTests.cs`: a keyboard saved several times opens once and keeps its id.
- `AlienwareInterfaceCheckTests.cs`: ordinary keyboards and mice are not taken for Alienware lighting.
- `AudioFrameCollectorTests.cs`: short audio packets add up to full blocks with nothing lost.
- `BrightnessCorrectionTests.cs`: brightness scales colour, keeps alpha and clamps.
- `CompatTests.cs`: effect stepping, blending, clamping and draw order.
- `ConsoleLoggerFactoryTests.cs`: which RGB.NET messages reach the console tab.
- `DeviceHostTests.cs`: plugging, unplugging, disabled devices, vendor app restarts, slow and failing providers, quick toggling and closing.
- `OwnDeviceProviderTests.cs`: what our own providers share: restoring lights, ids, replugging, retries, when they search again, repeated messages and pausing.
- `ProviderTest.cs`: base class that starts a provider, paints, and turns a device off and on.

## Rules

- Tests that check every console line use `ConsoleLog` and `[Collection("Console")]`.
- Never start a search by hand to see a device come back. Shorten `SearchInterval` or `RetryInterval`, or the test passes while the app never searches.
- No test starts a capture, so none needs a display. Keep it that way.
