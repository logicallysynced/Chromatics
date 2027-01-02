# Philips Hue provider

Drives bulbs through a Hue bridge using HueApi and CLIP v2. Each bulb is one LED. General provider rules are in the [parent guide](../AGENTS.md).

**Belongs here:** bridge discovery, bulb adoption records, the provider and its update queue.
**Does not belong here:** pairing and picking windows, which live in [Views](../../../../Views/AGENTS.md).

## Files

- `AsyncHelper.cs`: runs a task to completion from synchronous code on the default scheduler.
- `HueAdoptedDevice.cs`: saved record of one bulb, keyed by its CLIP v2 light id.
- `HueBridgeDiscovery.cs`: finds bridges through the Philips cloud discovery address.
- `HueClientDefinition.cs`: bridge IP and the app name to register with. The key comes from the settings.
- `HueDevice.cs`: picks the LED id, size and shape from the bulb's model id.
- `HueDeviceInfo.cs`: takes the device name and model from the bridge.
- `HueRGBDeviceProvider.cs`: registers with the bridge, builds adopted bulbs, and restores them one by one when it stops.
- `HueUpdateQueue.cs`: turns the first colour into one bridge request, and captures and restores bulb state.

## Rules

- The bridge allows about 10 requests a second. Keep the 100 ms loop limit and never add per-tick requests.
- The bridge does not repaint a bulb that lost its power. `CheckOpenDevicesAsync` asks it every 30 seconds which bulbs are back.
- Judge each bridge by itself. Bulbs behind one that does not answer stay as they are, and lost ones stay lost until it does.
- A reply can report success and still list errors. Check `HasErrors` after every write, and stop repeating after a few, because a bulb without power always has them. `CheckOpenDevicesAsync` repaints a bulb that has power and refused its last colour.
- HueApi cannot cancel a request. Searches ask through `AskAsync`, which stops waiting after 10 seconds. Painting and putting lights back do not.
- Restore bulbs one at a time with a pause. The bridge drops parallel writes.
- Send brightness as `Dimming`. Scaling RGB does not change the colour point the bulb receives.
- Send black as `On = false`, and keep brightness between 1 and 100.
- Pass the model id to colour conversion, or wide-gamut bulbs show the wrong colours.
- An empty adopted list means adopt every bulb. Older settings rely on that.
- The error log throttle is static so all bulbs share it.
