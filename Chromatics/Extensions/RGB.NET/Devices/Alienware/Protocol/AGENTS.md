# AlienFX wire formats

Finds AlienFX hardware and builds the HID reports for its three dialects. Parent guide: [Alienware](../AGENTS.md).

**Belongs here:** dialect detection and report builders, with no RGB.NET types.
**Does not belong here:** caching, pacing and I/O, which go in [Alienware](../AGENTS.md).

## Files

- `AlienwareApiVersion.cs`: the dialects: zone V4, per-key notebook V5, per-key external V8.
- `AlienwareDiscovery.cs`: lists HID devices and picks dialect, report length and light count from the vendor id and the report size.
- `AlienwareInterfaceCheck.cs`: tells AlienFX lighting interfaces from other ones, by usage and report size.
- `AlienwarePerKeyV5Protocol.cs`: a reset and a status read, feature reports of up to 15 lights, then a loop report and an update report.
- `AlienwarePerKeyV8Protocol.cs`: an announce report, then output reports of up to four lights each.
- `AlienwareZoneV4Protocol.cs`: reset, set colour and commit commands in 34-byte output reports.

## Rules

- Keep each frame's order. V5 drops a frame without the loop report. V4 appends to the old frame without the reset pair.
- Start each V5 frame with a reset and a status read. Wait around the V8 announce, and wait until V4 is no longer busy.
- V4 commands go through the control endpoint (`IHidControl`). `HidStream.Write` uses the interrupt endpoint.
- V5 sends every report as a feature report. V8 announces with a feature report and sends data as output reports.
- V5 light ids are 1-based on the wire because the firmware skips id 0.
- Commit V4 frames with `ControlFinishPlay`. The save, default and startup controls change what the hardware stores.
- V4 brightness is inverted: 0 is full, 100 is off.
- Take report formats from a working reference. The current ones follow T-Troll's [alien-tools](https://github.com/T-Troll/alien-tools) (MIT), which was called alienfx-tools. Check its newest version, because the bytes change.
