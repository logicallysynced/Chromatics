using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Helpers;
using Chromatics.Helpers.SavedDevices;
using Chromatics.Interfaces;
using RGB.NET.Core;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Text;

namespace Chromatics.Layers
{
    public static class MappingLayers
    {
        private static int _layerAutoID = 0;

        private static bool _preview;

        private static ConcurrentDictionary<int, Layer> _layers = new ConcurrentDictionary<int, Layer>();

        // Per-device override positions for non-keyboard virtual layouts. The
        // VM seeds keycaps on a grid; this dict lets users drag keys into any
        // shape and have the positions persist across restarts. Keyed first by
        // device GUID, then by RGB.NET LedId. Persisted alongside _layers via
        // MappingFileV3.
        private static ConcurrentDictionary<Guid, Dictionary<LedId, DeviceKeyPosition>> _deviceLayouts
            = new ConcurrentDictionary<Guid, Dictionary<LedId, DeviceKeyPosition>>();

        // Per-device brightness multiplier 0..100 (default 100 = unchanged).
        // Composes multiplicatively with the global brightness slider; the
        // global value remains the master cap. Keyed by device GUID.
        private static ConcurrentDictionary<Guid, int> _deviceBrightness
            = new ConcurrentDictionary<Guid, int>();

        // Set of device GUIDs the user disabled from the Mapping tab. Persisted
        // (schema v5+) so the device stays detached from the surface across
        // launches. RGBController consults IsDeviceDisabled on attach and
        // SetDeviceDisabled writes it through to disk via SaveMappings.
        private static readonly System.Collections.Generic.HashSet<Guid> _disabledDevices = new();
        private static readonly System.Threading.Lock _disabledDevicesLock = new();

        // Devices whose saved light ids are RGB.NET 4.0 ids (schema v9+). Kept
        // in the layer file so the ids and this mark are always saved together.
        // Converting Nanoleaf panels twice would scramble them.
        private static readonly ConcurrentDictionary<Guid, byte> _convertedDevices = new();

        // The Nanoleaf panel behind each light id, for converted devices.
        // 4.0 numbers panels again whenever one joins or leaves the wall.
        private static readonly ConcurrentDictionary<Guid, int[]> _panelOrders = new();

        // What moving to 4.0 changed for each device found since launch. Not saved.
        private static readonly ConcurrentDictionary<Guid, DeviceChange> _deviceChanges = new();

        // The lights some devices had in 4.4, and the ones they have now. Not saved.
        private static readonly ConcurrentDictionary<Guid, (IReadOnlyList<LedId> Earlier, IReadOnlyList<LedId> Now)> _newLights = new();

        // Keeps a save from writing a half-converted device, or one that is
        // converted but not marked yet.
        private static readonly System.Threading.Lock _convertLock = new();


        public static int AddLayer(int index, LayerType rootLayerType, Guid deviceGuid, RGBDeviceType deviceType, int layerTypeIndex, int zindex, bool enabled, Dictionary<int, LedId> deviceLeds, bool allowBleed, LayerModes layerModes)
        {
            _layerAutoID++;
            var id = _layerAutoID;
            var layer = new Layer(AppSettings.currentMappingLayerVersion, id, index, rootLayerType, deviceGuid, deviceType, layerTypeIndex, zindex, enabled, deviceLeds, allowBleed, layerModes);
            // Without a request an empty bar would not be painted until its value changes.
            layer.requestUpdate = true;
            _layers.GetOrAdd(id, layer);
            return id;
        }

        public static void UpdateLayer(Layer layer)
        {
            if (_layers.TryGetValue(layer.layerID, out var existingLayer))
            {
                _layers.TryUpdate(layer.layerID, layer, existingLayer);
            }
        }

        public static void RemoveLayer(int id)
        {
            _layers.TryRemove(id, out _);
        }

        public static ConcurrentDictionary<int, Layer> GetLayers()
        {
            return _layers;
        }

        public static Layer GetLayer(int index)
        {
            _layers.TryGetValue(index, out var layer);
            return layer;
        }

        // Stamps requestUpdate=true on every layer belonging to the given
        // device. Used when the per-device EffectLayer toggle on the Mappings
        // tab flips — the existing requestUpdate cleanup paths in
        // GameController.Update detach all the device's live ledgroups for the
        // next frame, so base and dynamic layers re-paint cleanly and effect-
        // class ledgroups (which would otherwise sit frozen on their last
        // brush evaluation) drop off the surface.
        public static void MarkDeviceLayersForUpdate(Guid deviceGuid)
        {
            foreach (var l in _layers.Values)
            {
                if (l.deviceGuid == deviceGuid)
                    l.requestUpdate = true;
            }
        }

        // True iff the user has the EffectLayer row enabled for this device on
        // the Mappings tab. The EffectLayer row's checkbox acts as a master
        // "effects" switch covering not just the effect-layer-rooted processors
        // (raid effects, duty bell, damage flash, cutscene, …) but ALL game-
        // state-driven painting on the device — base layers (Reactive Weather,
        // Job Classes, …), dynamic layers (HP tracker, key bindings, …), and
        // overlays (raid-effect overlay, raid highlight). GameController
        // consults this in its per-layer dispatch loop and skips processing
        // entirely for layers on a device whose effects are disabled.
        //
        // Defaults to true if no EffectLayer row exists for the device — the
        // device is unmanaged from the Mappings tab so don't suppress anything.
        public static bool IsDeviceEffectsEnabled(Guid deviceGuid)
        {
            foreach (var l in _layers.Values)
            {
                if (l.rootLayerType == LayerType.EffectLayer && l.deviceGuid == deviceGuid)
                    return l.Enabled;
            }
            return true;
        }

        // Swaps from QWERTY canonical positions to each target layout. Each dict
        // maps LedId (on QWERTY) -> LedId at the same printed letter on the
        // target layout. The dicts are involutions (swaps), so applying the same
        // table twice is a no-op — which is what lets us compose arbitrary
        // transitions via QWERTY as the pivot.
        private static readonly Dictionary<KeyboardLocalization, Dictionary<LedId, LedId>> _layoutSwapsFromQwerty =
            new Dictionary<KeyboardLocalization, Dictionary<LedId, LedId>>
            {
                { KeyboardLocalization.qwerty, new Dictionary<LedId, LedId>() },
                { KeyboardLocalization.qwertz, new Dictionary<LedId, LedId>
                    {
                        { LedId.Keyboard_Y, LedId.Keyboard_Z },
                        { LedId.Keyboard_Z, LedId.Keyboard_Y },
                    }
                },
                { KeyboardLocalization.azerty, new Dictionary<LedId, LedId>
                    {
                        { LedId.Keyboard_Q, LedId.Keyboard_A },
                        { LedId.Keyboard_A, LedId.Keyboard_Q },
                        { LedId.Keyboard_W, LedId.Keyboard_Z },
                        { LedId.Keyboard_Z, LedId.Keyboard_W },
                        // M is at the end of the home row on AZERTY.
                        { LedId.Keyboard_M, LedId.Keyboard_SemicolonAndColon },
                        { LedId.Keyboard_SemicolonAndColon, LedId.Keyboard_M },
                    }
                },
            };

        private static LedId TranslateLedId(LedId led, KeyboardLocalization from, KeyboardLocalization to)
        {
            if (from == to) return led;

            // Back-map to QWERTY canonical LedId, then forward to the target.
            // Swaps are involutions so the "from" table doubles as its own inverse.
            var fromSwap = _layoutSwapsFromQwerty[from];
            var toSwap = _layoutSwapsFromQwerty[to];

            var canonical = fromSwap.TryGetValue(led, out var c) ? c : led;
            return toSwap.TryGetValue(canonical, out var t) ? t : canonical;
        }

        // Highlight and Keybinds layers are chosen by letter. The others light a
        // place, such as the movement keys or a row used as a bar, and have to
        // stay there.
        private static bool FollowsLetters(Layer layer) =>
            layer.deviceType == RGBDeviceType.Keyboard && layer.rootLayerType == LayerType.DynamicLayer
            && layer.layerTypeindex is (int)DynamicLayerType.Highlight or (int)DynamicLayerType.Keybinds;

        // The layers a layout change would alter. Settings only asks about
        // updating them when there are any.
        public static int CountLayoutSwapAffectedLayers(KeyboardLocalization from, KeyboardLocalization to)
        {
            if (from == to) return 0;
            if (!_layoutSwapsFromQwerty.ContainsKey(from) || !_layoutSwapsFromQwerty.ContainsKey(to)) return 0;

            int count = 0;
            foreach (var kvp in _layers)
            {
                var layer = kvp.Value;
                if (!FollowsLetters(layer)) continue;
                if (layer.deviceLeds == null || layer.deviceLeds.Count == 0) continue;

                foreach (var entry in layer.deviceLeds)
                {
                    if (TranslateLedId(entry.Value, from, to) != entry.Value)
                    {
                        count++;
                        break;
                    }
                }
            }
            return count;
        }

        // Moves the keys of letter layers, so that a layer with Y on QWERTY still
        // has Y on QWERTZ. Settings asks the user first.
        public static void RemapLedIdsForLayoutChange(KeyboardLocalization from, KeyboardLocalization to)
        {
            if (from == to) return;
            if (!_layoutSwapsFromQwerty.ContainsKey(from) || !_layoutSwapsFromQwerty.ContainsKey(to)) return;

            foreach (var kvp in _layers)
            {
                var layer = kvp.Value;
                if (!FollowsLetters(layer)) continue;
                if (layer.deviceLeds == null || layer.deviceLeds.Count == 0) continue;

                var remapped = new Dictionary<int, LedId>(layer.deviceLeds.Count);
                var changed = false;
                foreach (var entry in layer.deviceLeds)
                {
                    var translated = TranslateLedId(entry.Value, from, to);
                    if (translated != entry.Value) changed = true;
                    remapped[entry.Key] = translated;
                }

                if (changed)
                {
                    layer.deviceLeds = remapped;
                    layer.requestUpdate = true;
                }
            }
        }

        public static int CountLayers()
        {
            return _layers.Count;
        }

        // Per-device key-position overrides (non-keyboard devices). Returns a
        // snapshot so callers can iterate safely while the VM updates positions
        // during a drag. Never returns null.
        public static IReadOnlyDictionary<LedId, DeviceKeyPosition> GetDeviceLayoutOverrides(Guid deviceId)
        {
            if (_deviceLayouts.TryGetValue(deviceId, out var map))
                return new Dictionary<LedId, DeviceKeyPosition>(map);
            return new Dictionary<LedId, DeviceKeyPosition>();
        }

        public static void SetDeviceKeyPosition(Guid deviceId, LedId ledId, double x, double y)
        {
            // Copy-on-write: build a fresh dict for every update and swap it in
            // via AddOrUpdate. The save path serialises _deviceLayouts on a
            // background task and was hitting "Collection was modified" when a
            // drag-release mutated the inner dict mid-enumeration. Replacing the
            // reference atomically means serializers only ever see a frozen
            // snapshot.
            var pos = new DeviceKeyPosition { X = x, Y = y };
            _deviceLayouts.AddOrUpdate(deviceId,
                _ => new Dictionary<LedId, DeviceKeyPosition> { [ledId] = pos },
                (_, existing) =>
                {
                    var next = new Dictionary<LedId, DeviceKeyPosition>(existing)
                    {
                        [ledId] = pos
                    };
                    return next;
                });
        }

        public static void ClearDeviceLayoutOverrides(Guid deviceId)
        {
            _deviceLayouts.TryRemove(deviceId, out _);
        }

        public static void ReplaceDeviceLayouts(IDictionary<Guid, Dictionary<LedId, DeviceKeyPosition>> fresh)
        {
            _deviceLayouts.Clear();
            if (fresh == null) return;
            foreach (var kvp in fresh)
                _deviceLayouts[kvp.Key] = kvp.Value;
        }

        public static int GetDeviceBrightness(Guid deviceId)
        {
            return _deviceBrightness.TryGetValue(deviceId, out var v) ? v : 100;
        }

        // Persists the per-device brightness and pushes the new value to the
        // active correction so the next render frame reflects the change.
        public static void SetDeviceBrightness(Guid deviceId, int value)
        {
            if (value < 0) value = 0;
            else if (value > 100) value = 100;

            _deviceBrightness[deviceId] = value;

            RGBController.SetDeviceBrightness(deviceId, value);
            SaveSoon();
        }

        public static void ReplaceDeviceBrightness(IDictionary<Guid, int> fresh)
        {
            _deviceBrightness.Clear();
            if (fresh == null) return;
            foreach (var kvp in fresh)
                _deviceBrightness[kvp.Key] = kvp.Value;
        }

        // Per-device disable persistence (schema v5+). RGBController reads
        // IsDeviceDisabled on attach and skips devices that the user has
        // disabled in the Mapping tab. SetDeviceDisabled flips the value AND
        // writes layers.chromatics4 so the choice survives restarts.
        public static bool IsDeviceDisabled(Guid deviceId)
        {
            lock (_disabledDevicesLock)
                return _disabledDevices.Contains(deviceId);
        }

        public static void SetDeviceDisabled(Guid deviceId, bool disabled)
        {
            lock (_disabledDevicesLock)
            {
                bool changed = disabled
                    ? _disabledDevices.Add(deviceId)
                    : _disabledDevices.Remove(deviceId);
                if (!changed) return;
            }
            System.Threading.Tasks.Task.Run(() => SaveMappings());
        }

        internal static IReadOnlyCollection<Guid> GetAllDisabledDevices()
        {
            lock (_disabledDevicesLock)
                return _disabledDevices.ToArray();
        }

        public static void ReplaceDisabledDevices(IEnumerable<Guid> fresh)
        {
            lock (_disabledDevicesLock)
            {
                _disabledDevices.Clear();
                if (fresh == null) return;
                foreach (var g in fresh) _disabledDevices.Add(g);
            }
        }

        internal static IReadOnlyCollection<Guid> GetAllConvertedDevices() => _convertedDevices.Keys.ToArray();

        public static void ReplaceConvertedDevices(IEnumerable<Guid> fresh)
        {
            _convertedDevices.Clear();
            foreach (var guid in fresh ?? [])
                _convertedDevices[guid] = 0;
        }

        public static bool IsConverted(Guid deviceId) => _convertedDevices.ContainsKey(deviceId);

        public static IReadOnlyList<int> GetPanelOrder(Guid deviceId) => _panelOrders.GetValueOrDefault(deviceId);

        public static void ReplacePanelOrders(IReadOnlyDictionary<Guid, int[]> fresh)
        {
            _panelOrders.Clear();
            foreach (var (guid, order) in fresh ?? new Dictionary<Guid, int[]>())
                _panelOrders[guid] = order;
        }

        /// <summary>Every device with layers, key positions, a brightness or a disabled mark.</summary>
        public static IReadOnlyCollection<Guid> GetSavedDevices() =>
        [
            .. _layers.Values.Select(layer => layer.deviceGuid)
                .Concat(_deviceLayouts.Keys).Concat(_deviceBrightness.Keys).Concat(GetAllDisabledDevices())
                .Where(guid => guid != Guid.Empty).Distinct()
        ];

        public static bool HasLights(Guid deviceId) =>
            _deviceLayouts.ContainsKey(deviceId) || _layers.Values.Any(layer => layer.deviceGuid == deviceId);

        /// <summary>Remembers how a connected device changed, so files imported later can be converted too.</summary>
        public static void RegisterChange(Guid deviceId, DeviceChange change) => _deviceChanges[deviceId] = change;

        public static void ClearRegisteredChanges()
        {
            _deviceChanges.Clear();
            _newLights.Clear();
        }

        /// <summary>Remembers which lights a device had in 4.4, so files imported later get the new ones too.</summary>
        public static void RegisterNewLights(Guid deviceId, IReadOnlyList<LedId> earlier, IReadOnlyList<LedId> now) => _newLights[deviceId] = (earlier, now);

        public static bool LacksNewLights(Guid deviceId) => LayersWithoutNewLights(deviceId).Any();

        /// <summary>
        /// Gives a device's new lights to the layers that covered all it had.
        /// Lights that are gone leave those layers, which is how this knows not
        /// to do it again. The caller saves.
        /// </summary>
        /// <returns>Whether anything changed.</returns>
        public static bool AddNewLights(Guid deviceId)
        {
            lock (_convertLock)
            {
                var layers = LayersWithoutNewLights(deviceId).ToList();
                foreach (var layer in layers)
                {
                    var now = _newLights[deviceId].Now;
                    var kept = layer.deviceLeds.OrderBy(led => led.Key).Select(led => led.Value).Where(now.Contains);
                    layer.deviceLeds = kept.Union(now).Select((light, i) => (light, i)).ToDictionary(led => led.i, led => led.light);
                    layer.requestUpdate = true;
                }
                return layers.Count > 0;
            }
        }

        private static IEnumerable<Layer> LayersWithoutNewLights(Guid deviceId)
        {
            if (!_newLights.TryGetValue(deviceId, out var lights) || !lights.Earlier.Except(lights.Now).Any()) return [];
            return _layers.Values.Where(layer => layer.deviceGuid == deviceId && layer.deviceLeds != null && !lights.Earlier.Except(layer.deviceLeds.Values).Any());
        }

        /// <summary>
        /// Moves one device's layers and key positions from RGB.NET 3.2 light ids
        /// to 4.0 ones. Does nothing the second time. The caller saves.
        /// </summary>
        public static bool ConvertDevice(Guid deviceId, DeviceChange change)
        {
            lock (_convertLock)
            {
                if (IsConverted(deviceId)) return false;
                MoveLights(deviceId, change);
                _convertedDevices[deviceId] = 0;
                return true;
            }
        }

        /// <summary>Moves lights whether or not the device was converted before. The caller saves.</summary>
        /// <returns>Whether anything changed.</returns>
        public static bool MoveLights(Guid deviceId, DeviceChange change)
        {
            lock (_convertLock)
            {
                var newOrder = change.PanelOrder != null && !change.PanelOrder.SequenceEqual(GetPanelOrder(deviceId) ?? []);
                if (newOrder) _panelOrders[deviceId] = [.. change.PanelOrder];

                var moved = false;
                foreach (var layer in _layers.Values)
                {
                    if (layer.deviceGuid != deviceId || (change.Changed.Count == 0 && layer.deviceType == change.Type)) continue;
                    MoveLights(layer, change);
                    layer.requestUpdate = true;
                    moved = true;
                }
                moved |= MoveKeyPositions(deviceId, change);
                return moved || newOrder;
            }
        }

        private static void MoveLights(Layer layer, DeviceChange change)
        {
            layer.deviceType = change.Type;
            if (HasMovementKeys(layer, LedKeyHelper.DefaultKeys_ReactiveWeather)) return;
            layer.deviceLeds = layer.deviceLeds?.ToDictionary(led => led.Key, led => change.Changed.GetValueOrDefault(led.Value, led.Value));
        }

        private static bool HasMovementKeys(Layer layer, Dictionary<int, LedId> keys) =>
            layer.rootLayerType == LayerType.DynamicLayer && layer.layerTypeindex == (int)DynamicLayerType.ReactiveWeatherHighlight
            && layer.deviceType == RGBDeviceType.Keyboard && layer.deviceLeds?.Count == keys.Count && !layer.deviceLeds.Except(keys).Any();

        private static bool MoveKeyPositions(Guid deviceId, DeviceChange change)
        {
            if (change.Changed.Count == 0 || !_deviceLayouts.TryGetValue(deviceId, out var layout)) return false;

            // Renamed keys go in last, so they win over a stale key with the same id.
            var moved = layout.Where(key => !change.Changed.ContainsKey(key.Key)).ToDictionary(key => key.Key, key => key.Value);
            foreach (var (oldId, newId) in change.Changed)
                if (layout.TryGetValue(oldId, out var position))
                    moved[newId] = position;
            _deviceLayouts[deviceId] = moved;
            return true;
        }

        /// <summary>Forgets everything saved for a device. The caller saves.</summary>
        public static void RemoveDevice(Guid deviceId)
        {
            lock (_convertLock)
            {
                foreach (var layer in _layers.Values.Where(layer => layer.deviceGuid == deviceId).ToList())
                    _layers.TryRemove(layer.layerID, out _);
                _deviceLayouts.TryRemove(deviceId, out _);
                _deviceBrightness.TryRemove(deviceId, out _);
                _convertedDevices.TryRemove(deviceId, out _);
                _deviceChanges.TryRemove(deviceId, out _);
                _newLights.TryRemove(deviceId, out _);
                _panelOrders.TryRemove(deviceId, out _);
                lock (_disabledDevicesLock) _disabledDevices.Remove(deviceId);
            }
        }

        // Layers from older files that need the connected devices to find out
        // where they belong. They stay here until the devices are known.
        private static (ConcurrentDictionary<int, Layer> Layers, HashSet<Guid> Converted)? _waiting;

        /// <summary>Whether saved layers still have to be given to their devices. Until then no device gets default layers.</summary>
        public static bool IsWaitingForDevices => _waiting != null;

        public static bool LoadMappings()
        {
            if (!FileOperationsHelper.CheckLayerMappingsExist()) return false;

            var (tempLayers, tempDeviceLayouts, tempDeviceBrightness, tempDisabledDevices, tempConvertedDevices, tempPanelOrders) = FileOperationsHelper.LoadLayerMappings();
            if (tempLayers == null) return false;

            SanitizeLayerTypeIndexes(tempLayers);

            // Device layout overrides live in a separate top-level field in the
            // V3 file, so they come through as-is without going near the layer
            // migration path. Always replace wholesale — partial merges would
            // leak stale overrides from a prior session.
            ReplaceDeviceLayouts(tempDeviceLayouts);
            ReplaceDeviceBrightness(tempDeviceBrightness);
            ReplaceDisabledDevices(tempDisabledDevices);
            ReplaceConvertedDevices(tempConvertedDevices);
            ReplacePanelOrders(tempPanelOrders);

            if (tempLayers.Values.Any(layer => layer.layerVersion != AppSettings.currentMappingLayerVersion || layer.deviceGuid == Guid.Empty))
            {
                FileOperationsHelper.CreateLayersBackup();
                _layers.Clear();
                _waiting = (tempLayers, tempConvertedDevices.ToHashSet());
                if (RGBController.IsLoaded()) ImportWaitingLayers();
                return true;
            }

            _layers = tempLayers;

            // ConcurrentDictionary isn't ordered — LastOrDefault returns an
            // arbitrary entry, which lets the next AddLayer collide with an
            // existing id and silently drop the new layer via GetOrAdd.
            // Use the actual max so new ids always slot in above the loaded set.
            _layerAutoID = _layers.Keys.DefaultIfEmpty(0).Max();

            return true;
        }

        /// <summary>Gives layers from older files to their devices. Call it once the providers have loaded.</summary>
        public static void ImportWaitingLayers()
        {
            lock (_convertLock)
            {
                if (_waiting is not { } waiting) return;
                _waiting = null;
                ImportLocked(waiting.Layers, waiting.Converted, null);
            }
        }

        public static bool SaveMappings()
        {
            lock (_convertLock)
            {
                // The layers in memory are not complete yet.
                if (_waiting != null) return false;
                return FileOperationsHelper.SaveLayerMappings(_layers, _deviceLayouts, _deviceBrightness, GetAllDisabledDevices(), GetAllConvertedDevices(), _panelOrders);
            }
        }

        // For files from before MappingFileV3.MovementKeysByPlace. Only the
        // untouched old default changes. For keys people chose
        // themselves there is no way to tell whether the letter or the light was
        // meant, so those keep their lights.
        public static void RestoreMovementKeys(ConcurrentDictionary<int, Layer> layers)
        {
            foreach (var layer in layers.Values)
            {
                if (HasMovementKeys(layer, LedKeyHelper.OldDefaultKeys_ReactiveWeather_AZERTY))
                    layer.deviceLeds = new Dictionary<int, LedId>(LedKeyHelper.DefaultKeys_ReactiveWeather);
            }
        }

        // Resets any layer whose layerTypeindex this build doesn't recognise.
        // A layers.chromatics4 written by a newer Chromatics can carry layer
        // positions beyond this build's enums (the 4.3.3 focus-target dynamic
        // layers at positions 16 / 17 are the first case). Without the reset
        // the stored position flows into GameController's
        // (DynamicLayerType)layer.layerTypeindex cast and
        // LayerProcessorFactory throws "Unknown DynamicLayerType" on every
        // frame. Resetting to position 0 (None for dynamic layers) keeps the
        // rest of the file loadable and shows the layer as None in the
        // Mappings tab for the user to reassign.
        private static void SanitizeLayerTypeIndexes(ConcurrentDictionary<int, Layer> layers)
        {
            if (layers == null) return;
            foreach (var layer in layers.Values)
            {
                bool known = layer.rootLayerType switch
                {
                    LayerType.BaseLayer => Enum.IsDefined(typeof(BaseLayerType), layer.layerTypeindex),
                    LayerType.DynamicLayer => Enum.IsDefined(typeof(DynamicLayerType), layer.layerTypeindex),
                    LayerType.EffectLayer => Enum.IsDefined(typeof(EffectLayerType), layer.layerTypeindex),
                    _ => false
                };

                if (!known)
                {
                    Logger.WriteConsole(Enums.LoggerTypes.System,
                        $"Layer {layer.layerID} uses layer type {layer.layerTypeindex}, which this version of Chromatics doesn't support. The layer was reset to None.");
                    layer.layerTypeindex = 0;
                    layer.requestUpdate = true;
                }
            }
        }

        // Tests have no devices to import for.
        public static Func<IReadOnlyDictionary<Guid, RGBDeviceType>> LiveDeviceTypes { get; set; } = GetLiveDeviceTypes;

        public static IReadOnlyDictionary<Guid, RGBDeviceType> GetLiveDeviceTypes() =>
            RGBController.GetLiveDevices().ToDictionary(device => device.Key, device => device.Value.DeviceInfo.DeviceType);

        private static bool Has40Lights(Layer layer) => layer.lightIds == MappingFileV3.LightIds40;

        // A layer from 3.2 has the type 3.2 gave the device, which 4.0 may have changed.
        private static List<Guid> DevicesFor(RGBDeviceType type, bool has40Lights, IReadOnlyDictionary<Guid, RGBDeviceType> devices) =>
            devices.Where(device => (!has40Lights && _deviceChanges.TryGetValue(device.Key, out var change) ? change.OldType : device.Value) == type)
                .Select(device => device.Key).ToList();

        private static void GiveTo(Layer layer, Guid deviceId)
        {
            layer.deviceGuid = deviceId;
            if (!Has40Lights(layer) && _deviceChanges.TryGetValue(deviceId, out var change)) MoveLights(layer, change);
            layer.lightIds = null;
        }

        // Devices the file says nothing about keep their layers.
        private static bool ImportLocked(ConcurrentDictionary<int, Layer> layers, HashSet<Guid> convertedInFile, Action applyRest)
        {
            SanitizeLayerTypeIndexes(layers);

            var devices = LiveDeviceTypes();
            var inOrder = layers.OrderBy(layer => layer.Key).Select(layer => layer.Value).ToList();
            var oldLayers = inOrder.Where(layer => layer.layerVersion == "1").ToList();
            var withoutDevice = inOrder.Except(oldLayers).Where(layer => layer.deviceGuid == Guid.Empty).ToList();
            var withDevice = inOrder.Except(oldLayers).Except(withoutDevice).ToList();
            var imported = new List<Layer>();

            foreach (var group in oldLayers.GroupBy(layer => (layer.deviceType, Has40Lights(layer))))
            {
                var fitting = DevicesFor(group.Key.deviceType, group.Key.Item2, devices);
                if (fitting.Count == 0)
                {
                    Logger.WriteConsole(Enums.LoggerTypes.System, $"No available devices of type {group.Key.deviceType} to migrate layers.");
                    continue;
                }

                foreach (var layer in group)
                {
                    GiveTo(layer, fitting[0]);
                    layer.layerVersion = AppSettings.currentMappingLayerVersion;
                    imported.Add(layer);
                }
            }

            foreach (var group in withoutDevice.GroupBy(layer => (layer.deviceType, Has40Lights(layer))))
            {
                foreach (var (device, layersOfOne) in ShareOut(group, DevicesFor(group.Key.deviceType, group.Key.Item2, devices)))
                {
                    foreach (var layer in layersOfOne)
                    {
                        var copy = new Layer(layer.layerVersion, 0, layer.layerIndex, layer.rootLayerType, device, layer.deviceType,
                            layer.layerTypeindex, layer.zindex, layer.Enabled, new Dictionary<int, LedId>(layer.deviceLeds ?? []),
                            layer.allowBleed, layer.layerModes) { lightIds = layer.lightIds };
                        GiveTo(copy, device);
                        imported.Add(copy);
                    }
                }
            }

            foreach (var layer in withDevice)
            {
                if (!convertedInFile.Contains(layer.deviceGuid)) GiveTo(layer, layer.deviceGuid);
                layer.lightIds = null;
                imported.Add(layer);
            }

            if (imported.Count == 0) return false;
            applyRest?.Invoke();

            var covered = imported.Select(layer => layer.deviceGuid).ToHashSet();
            foreach (var layer in _layers.Values.Where(layer => covered.Contains(layer.deviceGuid)).ToList())
                _layers.TryRemove(layer.layerID, out _);

            // New ids, so the game loop clears what the replaced layers left on the devices.
            foreach (var layer in imported)
            {
                layer.sourceDevice = null;
                layer.layerID = ++_layerAutoID;
                layer.requestUpdate = true;
                _layers[layer.layerID] = layer;
            }

            // Every layer of a connected device now has 4.0 lights. Its key
            // positions came with the file and may still need converting.
            foreach (var (deviceId, change) in _deviceChanges)
            {
                if (!IsConverted(deviceId)) MoveKeyPositions(deviceId, change);
                _convertedDevices[deviceId] = 0;
            }

            foreach (var deviceId in _newLights.Keys) AddNewLights(deviceId);

            SaveMappings();
            return true;
        }

        // An export from two keyboards holds two sets of layers, and each
        // keyboard here gets one of them: its own if it is in the file.
        private static IEnumerable<(Guid Device, List<Layer> Layers)> ShareOut(IEnumerable<Layer> layers, List<Guid> devices)
        {
            var sets = layers.GroupBy(layer => layer.sourceDevice).ToDictionary(set => set.Key ?? Guid.Empty, set => OneOfEachPin(set));
            var others = sets.Where(set => !devices.Contains(set.Key)).Select(set => set.Value).ToList();
            if (others.Count == 0) others = [.. sets.Values];
            var next = 0;
            foreach (var device in devices)
                yield return (device, sets.TryGetValue(device, out var own) ? own : others[next++ % others.Count]);
        }

        // Exports from before schema 11 do not say which device a layer came
        // from, and a device can only have one base and one effect layer.
        private static List<Layer> OneOfEachPin(IEnumerable<Layer> layers)
        {
            var pinned = new HashSet<LayerType>();
            return layers.Where(layer => layer.rootLayerType == LayerType.DynamicLayer || pinned.Add(layer.rootLayerType)).ToList();
        }

        /// <summary>Imports layers and saves a backup of the current ones first.</summary>
        /// <returns>False if the file could not be read, has nothing for the connected devices, or the backup failed.</returns>
        public static bool ImportMappingsFromPath(string path)
        {
            var (loaded, loadedLayouts, loadedBrightness, loadedConverted) = FileOperationsHelper.ImportLayerMappingsFromPath(path);
            if (loaded is not { Count: > 0 }) return false;
            if (FileOperationsHelper.CheckLayerMappingsExist() && !FileOperationsHelper.CreateLayersBackup()) return false;

            lock (_convertLock)
            {
                var converted = loadedConverted.ToHashSet();
                return ImportLocked(loaded, converted, () =>
                {
                    // A connected device without positions in the file keeps its own.
                    var fromFile = loaded.Values.Select(layer => layer.deviceGuid)
                        .Where(id => id != Guid.Empty && !_deviceChanges.ContainsKey(id)).Union(loadedLayouts.Keys);
                    foreach (var id in fromFile)
                    {
                        if (loadedLayouts.TryGetValue(id, out var positions)) _deviceLayouts[id] = positions;
                        else _deviceLayouts.TryRemove(id, out _);
                        if (converted.Contains(id)) _convertedDevices[id] = 0;
                        else _convertedDevices.TryRemove(id, out _);
                    }
                    foreach (var (id, brightness) in loadedBrightness)
                    {
                        _deviceBrightness[id] = brightness;
                        RGBController.SetDeviceBrightness(id, brightness);
                    }
                });
            }
        }

        private static readonly DelayedSave _delayedSave = new(() => SaveMappings());

        /// <summary>Saves shortly, once the user stops changing things.</summary>
        public static void SaveSoon() => _delayedSave.Request();

        public static bool ExportMappingsToPath(string path)
        {
            FileOperationsHelper.ExportLayerMappingsToPath(_layers, path, _deviceLayouts, _deviceBrightness, GetAllConvertedDevices());
            return true;
        }

        public static bool IsPreview()
        {
            return _preview;
        }

        public static void SetPreview(bool value)
        {
            foreach (var layer in _layers)
            {
                layer.Value.requestUpdate = true;
            }
            
            _preview = value;
        }
    }

    // Per-key position override for non-keyboard virtual layouts. Stored per
    // device GUID in MappingLayers._deviceLayouts and persisted alongside the
    // layer dict in the MappingFileV3 wrapper.
    public class DeviceKeyPosition
    {
        public double X { get; set; }
        public double Y { get; set; }
    }

    // On-disk format for layers.chromatics4 starting at schemaVersion 3.
    // Previous versions serialized a bare ConcurrentDictionary<int, Layer>;
    // FileOperationsHelper.LoadLayerMappings sniffs the root shape and falls
    // back to that form when it's absent. Incremented whenever we add a new
    // top-level field that the legacy format can't represent. Class name
    // retained for source-history continuity — the schemaVersion field is
    // the source of truth for the on-disk shape.
    //   v3: layers + deviceLayouts
    //   v4: layers + deviceLayouts + deviceBrightness
    //   v5: + disabledDevices (set of GUIDs the user disabled in the
    //       Mapping tab; persisted across launches so the device stays
    //       detached from the surface until re-enabled)
    //   v6: no shape change. Marks files that can carry the focus-target
    //       dynamic layer positions (16 / 17) added in 4.3.3, paired with
    //       the SanitizeLayerTypeIndexes guard that resets unknown
    //       positions on load / import.
    //   v7: no shape change. Marks files that can carry the Casting
    //       Success / Status Inflicted effect layer values (5 / 6) added
    //       with the 4.3.x Effects-tab additions. Same
    //       SanitizeLayerTypeIndexes guard covers them.
    //   v8: no shape change. Marks files that can carry the Black layer
    //       positions (base 6 / dynamic 18) added in 4.3.28. Same
    //       SanitizeLayerTypeIndexes guard covers them.
    //   v9: + convertedDevices (devices whose light ids and device type are
    //       the RGB.NET 4.0 ones). 4.4 drops fields it does not
    //       know when it saves, so each converted device also has a marker in
    //       disabledDevices, which 4.4 keeps. Also panelOrders, and lightIds
    //       on exported layers. deviceLayouts keys are numbers, because 4.4
    //       refuses the whole file over a light name it does not know.
    //   v10: no shape change. In older files the default keys of a Reactive
    //       Weather layer on AZERTY are the letters W, A, S and D. From here
    //       on they are the movement keys, so loading leaves them alone.
    //   v11: + sourceDevice on exported layers, so an import can tell two
    //       devices of the same type apart. layers.chromatics4 never has it.
    public class MappingFileV3
    {
        public const int CurrentSchema = 11;

        /// <summary>The first schema whose movement keys are right on every keyboard layout.</summary>
        public const int MovementKeysByPlace = 10;

        /// <summary>The value of <see cref="Layer.lightIds"/> for a layer with RGB.NET 4.0 light ids.</summary>
        public const int LightIds40 = 4;

        /// <summary>Stands in for a converted device in <see cref="disabledDevices"/>.</summary>
        public static Guid MarkerFor(Guid deviceId) => Chromatics.Helpers.DeviceHelper.GenerateDeviceGuid("converted " + deviceId);

        public int schemaVersion { get; set; } = CurrentSchema;
        public ConcurrentDictionary<int, Layer> layers { get; set; } = new ConcurrentDictionary<int, Layer>();
        public Dictionary<Guid, Dictionary<int, DeviceKeyPosition>> deviceLayouts { get; set; }
            = new Dictionary<Guid, Dictionary<int, DeviceKeyPosition>>();
        public Dictionary<Guid, int> deviceBrightness { get; set; }
            = new Dictionary<Guid, int>();
        public List<Guid> disabledDevices { get; set; } = new List<Guid>();
        public List<Guid> convertedDevices { get; set; } = new List<Guid>();
        public bool ShouldSerializeconvertedDevices() => convertedDevices.Count > 0;
        public Dictionary<Guid, int[]> panelOrders { get; set; } = new Dictionary<Guid, int[]>();
        public bool ShouldSerializepanelOrders() => panelOrders.Count > 0;
    }

    public class Layer : IMappingLayer
    {
        public string layerVersion { get; set; }
        public int layerID { get; set; }
        public int layerIndex { get; set; }
        public LayerType rootLayerType { get; set; }
        public Guid deviceGuid { get; set; }
        public RGBDeviceType deviceType { get; set; }
        public bool Enabled { get; set; }
        public int zindex { get; set; }
        public bool allowBleed { get; set; }
        public int layerTypeindex { get; set; }
        public Dictionary<int, LedId> deviceLeds { get; set; }
        public LayerModes layerModes { get; set; }
        // Counted, because a request can arrive while the layer is being drawn.
        // Clearing a flag at the end of the frame would lose it.
        private int _requests;
        private int _handled;
        private int? _inFrame;

        public bool requestUpdate
        {
            get => Volatile.Read(ref _requests) != _handled;
            set
            {
                if (value) Interlocked.Increment(ref _requests);
                else _handled = _inFrame ?? Volatile.Read(ref _requests);
            }
        }

        public void BeginFrame() => _inFrame = Volatile.Read(ref _requests);

        /// <summary>Only set in exported files, which leave out the device a layer belongs to.</summary>
        public int? lightIds { get; set; }

        /// <summary>Only set in exported files, to tell the layers of two keyboards apart.</summary>
        public Guid? sourceDevice { get; set; }

        public Layer(string _layerVersion, int _id, int _index, LayerType _rootLayerType, Guid _deviceGuid, RGBDeviceType _deviceType, int _layerTypeIndex, int _zindex, bool _enabled, Dictionary<int, LedId> _deviceLeds, bool _allowBleed, LayerModes _mode)
        {
            layerVersion = _layerVersion;
            layerID = _id;
            layerIndex = _index;
            rootLayerType = _rootLayerType;
            deviceGuid = _deviceGuid;
            deviceType = _deviceType;
            layerTypeindex = _layerTypeIndex;
            zindex = _zindex;
            Enabled = _enabled;
            deviceLeds = _deviceLeds;
            allowBleed = _allowBleed;
            requestUpdate = false;
            layerModes = _mode;
        }
    }

}
