# Yeelight LAN protocol

Finds lights and sends them commands over TCP. Parent guide: [Yeelight](../AGENTS.md).

**Belongs here:** the command connection, Music Mode handshake and discovery.
**Does not belong here:** pacing and repeat checks, which go in [Yeelight](../AGENTS.md).

## Files

- `YeelightCommandLimiter.cs`: counts commands sent outside of Music Mode and tells how long to wait.
- `YeelightConnection.cs`: one light's TCP channel, Music Mode reverse connection and command builders.
- `YeelightDiscovery.cs`: sends an SSDP search and parses the replies.
- `YeelightOriginalState.cs`: what a light showed before Chromatics, read from its properties.

## Rules

- Each command is one JSON object ending in CR LF.
- Discovery uses port 1982, not the usual SSDP port, with search type `wifi_bulb`.
- Lights answer only when the user has turned on LAN Control.
- In Music Mode the bulb connects back to us. Commands then use that socket, with no rate cap.
- The firmware rejects RGB 0. Brightness stays between 1 and 100.
- Send a command and its line end in one write. Two writes let commands mix.
- Ask for properties before `WatchForLoss` starts, because that drops every reply.
- Dispose the connection to close both sockets.
