# Tests on RGB.NET 4.0

Parent: [side project](../AGENTS.md).

**Belongs here:** tests of [Compat](../Compat/AGENTS.md), and the 4.0 half of the effect recorder.
**Does not belong here:** recordings and the shared recorder, which stay in [Effects](../../Chromatics.Tests/Effects/AGENTS.md).

## Files

- `AppStubs.cs`: stand-ins for the app classes the shared files use.
- `BrightnessCorrectionTests.cs`: brightness scales colour, keeps alpha and clamps.
- `CompatTests.cs`: effect stepping, blending, clamping and draw order.
- `DevicePresenceTests.cs`: unplugging, replugging and disabled devices on a virtual keyboard.
- `EffectStage.cs`: plays an effect on a 4.0 surface for the recorder.
- `ManualClock.cs`: a clock the recorder moves by fixed steps.
- `TestBoard.cs`: a virtual device, and a surface with the settings the app needs.

## Rules

- Never change a recording to make 4.0 pass.
- No hardware. Use the debug provider.
