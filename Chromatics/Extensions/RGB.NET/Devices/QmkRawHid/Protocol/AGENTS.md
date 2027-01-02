# QMK Raw HID protocols

Finds Raw HID interfaces and builds VIA and OpenRGB-QMK reports. Parent guide: [QmkRawHid](../AGENTS.md).

**Belongs here:** command ids, report builders, reply parsers and handshake discovery.
**Does not belong here:** layouts, mode restore and pacing, which go in [QmkRawHid](../AGENTS.md).

## Files

- `OpenRgbQmkProtocol.cs`: commands, builders and parsers for the OpenRGB firmware module.
- `QmkRawHidConstants.cs`: Raw HID usage page, usage and reply timeout.
- `QmkRawHidDiscovery.cs`: finds Raw HID interfaces through Windows HID caps and probes which protocol answers.
- `QmkRawHidLink.cs`: sends commands and waits for the answer that belongs to a question.
- `ViaProtocol.cs`: VIA RGB matrix builders and the version reply parser.

## Rules

- Ask through `QmkRawHidLink.Ask`. VIA answers every command, and Windows gives each app the answers to all apps, so the next answer can belong to something else. An answer that came too late is thrown away before the next question.
- Both protocols use command `0x01`. Only OpenRGB-QMK ends the reply with `0x64` in the last byte.
- Take report sizes from `HidP_GetCaps` (33 or 65 bytes). A hardcoded size gets no reply.
- Buffers start with a report id byte. Pass builders the slice after it.
- Request at most `(payload - 2) / 7` LED records, or the end marker overwrites the last keycode.
- VIA lighting uses `id_custom_set_value` with a channel byte. Without the channel the firmware ignores the packet.
- `save: true` and the VIA save command write EEPROM. Never send them.
