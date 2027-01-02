# Philips Hue provider

Drives bulbs through a Hue bridge using HueApi and CLIP v2. Each bulb is one LED. General provider rules are in the [parent guide](../AGENTS.md).

**Belongs here:** bridge discovery, bulb adoption records, the provider and its update queue.
**Does not belong here:** pairing and picking windows, which live in [Views](../../../../Views/AGENTS.md).

## Files

- `HueAdoptedDevice.cs`: saved record of one bulb, keyed by its CLIP v2 light id.
- `HueBridge.cs`: a connected bridge. Shares its request limit between its bulbs and remembers when it stopped answering.
- `HueBridgeDiscovery.cs`: finds bridges through the Philips cloud discovery address.
- `HueClientDefinition.cs`: bridge IP and the app name to register with. The key comes from the settings.
- `HueDevice.cs`: picks the LED id, size and shape from the bulb's model id.
- `HueDeviceInfo.cs`: takes the device name and model from the bridge.
- `HueRGBDeviceProvider.cs`: registers with the bridge, builds adopted bulbs, and restores them one by one when it stops.
- `HueUpdateQueue.cs`: turns the first colour into one bridge request, and captures and restores bulb state.

## Rules

- The bridge allows about 10 requests a second for all of its bulbs. Take a turn from `HueBridge` before every request about a bulb.
- The bridge does not repaint a bulb that lost its power. `CheckOpenDevicesAsync` asks it every 30 seconds which bulbs are back.
- Judge each bridge by itself. Bulbs behind one that does not answer stay as they are, and lost ones stay lost until it does.
- A reply can report success and still list errors. Check `HasErrors` after every write, and stop repeating after a few, because a bulb without power always has them. `CheckOpenDevicesAsync` repaints a bulb that has power and refused its last colour.
- HueApi cannot cancel a request, so the `HttpClient` gives up after 5 seconds. Bulbs then send nothing until the next check, or one dead bridge would hold up every other light.
- A bridge can move to another address. The provider looks for it at most every 10 minutes, because the search asks a Philips server with a request limit. Its id is saved, so the key goes to no other bridge.
- Do not paint a bulb before its state was read. It waits in `_waiting` while the bridge does not answer.
- The fade of a colour follows the time since the last one. See `HueBridge.FadeFor`.
- A 403 answer means the user removed Chromatics in the Hue app. Say so once, and do not count it as a lost bridge.
- Restore bulbs one at a time with a pause. The bridge drops parallel writes.
- Send brightness as `Dimming`: the brightest channel times the brightness set in Chromatics. The colour sent to the bulb says nothing about how dark it is.
- White bulbs refuse colours. Send them only brightness.
- Send black as `On = false`, and keep brightness between 1 and 100.
- Pass the model id to colour conversion, or wide-gamut bulbs show the wrong colours.
- An empty adopted list means adopt every bulb. Older settings rely on that.
- The error log throttle is static so all bulbs share it.
