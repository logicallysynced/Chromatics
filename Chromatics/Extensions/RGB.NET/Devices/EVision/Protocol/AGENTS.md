# EVision wire format

Finds EVision keyboards and builds their HID reports. Parent guide: [EVision](../AGENTS.md).

**Belongs here:** supported models, HID filtering and report builders.
**Does not belong here:** colour caching and I/O, which go in [EVision](../AGENTS.md).

## Files

- `EVisionDiscovery.cs`: matches known ids on interface 1 with usage page `0xFF1C`, one candidate per keyboard.
- `EVisionKeyboardModel.cs`: supported keyboards, each value holding vendor id and product id, with display names.
- `EVisionKeyboardProtocol.cs`: begin, seven data chunks and end reports, the checksum and the 6x23 LED matrix.

## Rules

- Add a model only with a confirmed product id. These vendors reuse ids across products, and a wrong match can brick the board.
- Keep the interface and usage page filters. Other interfaces reject the protocol.
- Every report is 64 bytes starting with `0x04`. Data reports carry a checksum over bytes 3 to 63.
- A frame is always 126 slots, even on small keyboards.
- `EVisionKeyboardModel` stays `uint` so `Enum.IsDefined` accepts the combined id.
- The protocol has no streaming mode. Each frame goes to flash.
