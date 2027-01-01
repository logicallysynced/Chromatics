# QMK Raw HID protocols

Finds Raw HID interfaces and builds VIA and OpenRGB-QMK reports. Parent guide: [QmkRawHid](../AGENTS.md).

**Belongs here:** command ids, report builders, reply parsers and handshake discovery.
**Does not belong here:** layouts, mode restore and pacing, which go in [QmkRawHid](../AGENTS.md).

## Files

- `OpenRgbQmkProtocol.cs`: commands, builders and parsers for the OpenRGB firmware module.
- `QmkRawHidConstants.cs`: Raw HID usage page, usage and reply timeout.
- `QmkRawHidDiscovery.cs`: finds Raw HID interfaces through Windows HID caps and probes which protocol answers.
- `ViaProtocol.cs`: VIA RGB matrix builders and the version reply parser.

## Rules

- Both protocols use command `0x01`. Only OpenRGB-QMK ends the reply with `0x64` in the last byte.
- Take report sizes from `HidP_GetCaps` (33 or 65 bytes). A hardcoded size gets no reply.
- Buffers start with a report id byte. Pass builders the slice after it.
- Request at most `(payload - 2) / 7` LED records, or the end marker overwrites the last keycode.
- VIA lighting uses `id_custom_set_value` with a channel byte. Without the channel the firmware ignores the packet.
- `Id_CustomSave` and `save: true` write EEPROM. Keep them out of the paint path.
