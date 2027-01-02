using Avalonia.Threading;
using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions;
using Chromatics.Helpers;
using Chromatics.Layers;
using Chromatics.Localization;
using Chromatics.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;

namespace Chromatics.ViewModels.Mapping
{
    // Top-level VM for the Mapping tab. Sources of truth:
    //  - MappingLayers (static): persistent layer store. VMs read/write through
    //    its APIs so ops survive app restart.
    //  - AppSettings: keyboard layout. Layout changes get forwarded into the
    //    remap path so user key picks follow the printed label.
    public sealed partial class MappingViewModel : ObservableObject, IDisposable
    {
        public ObservableCollection<DeviceOptionItem> Devices { get; } = new();
        public ObservableCollection<LayerItemViewModel> Layers { get; } = new();
        public ObservableCollection<VirtualDeviceViewModel> VirtualDevices { get; } = new();

        [ObservableProperty] private DeviceOptionItem _selectedDevice;
        [ObservableProperty] private bool _isPreviewing;
        // Mirrors SelectedDevice - the view binds a ContentControl to this so
        // only the selected device's virtual keyboard is rendered.
        [ObservableProperty] private VirtualDeviceViewModel _selectedVirtualDevice;
        [ObservableProperty] private bool _isSelectedDeviceEnabled;
        // Drives the "no devices found" placeholder in the Mapping view - starts
        // true so the placeholder shows while RGBController is still enumerating.
        [ObservableProperty] private bool _noDevicesAvailable = true;

        private IReadOnlyDictionary<Guid, IRGBDevice> _connectedDevices;

        // Outlives the device's place in the list, which it loses while the
        // devices are released or its provider is off.
        private Guid? _wantedDevice;
        private bool _isRefreshingDevices;
        private readonly LightIdentifier _identifier = new(RGBController.GetLiveSurfaces());
        private readonly Dictionary<int, LedId> _pendingKeySelection = new();

        // Suppresses OnIsSelectedDeviceEnabledChanged while RefreshIsDeviceEnabled
        // is writing the actual state so we don't call Add/RemoveDevice during a read.
        private bool _suspendDeviceEnabledSync;

        // Selected (non-editing) layer whose keys are highlighted on the virtual
        // device. -1 = no selection; all layers shown.
        private int _selectedLayerIdForDisplay = -1;

        // Throttle flag: prevents flooding the UI thread with preview dispatches
        // when Surface_Updating fires faster than Avalonia can process them.
        private volatile bool _previewUpdatePending;

        // The view turns this off while nobody can see the preview.
        private volatile bool _isOnScreen = true;
        public bool IsOnScreen
        {
            get => _isOnScreen;
            set => _isOnScreen = value;
        }

        public MappingViewModel()
        {
            AppSettings.KeyboardLayoutChanged += OnKeyboardLayoutChanged;
            GameController.jobChanged += OnJobChanged;
            LocalizationService.Instance.PropertyChanged += OnLocalizationVersionChanged;

            RefreshRotatingTip();
        }

        // Rotating tips shown above the layer list. Source strings are kept
        // here as English keys so they round-trip through LocalizationService -
        // every entry must also be present in Chromatics/locale/en.json so
        // translate.py can fan it out to the other locales.
        private static readonly string[] _tipKeys = new[]
        {
            "Drag layers in the list to reorder how they stack — higher layers paint over lower ones.",
            "Each device has its own brightness slider — open the sun icon in the device toolbar.",
            "Disable the global brightness or per-device brightness slider to silence a device without removing its layers.",
            "Use the Highlight layer to keep important keys (skills, gauges) a single colour so they stand out from background effects.",
            "On non-keyboard devices, unlock the keys (padlock icon) to drag them into custom shapes — rings, crosses, anything.",
            "Click the reset (↺) icon to restore the default key positions for a non-keyboard device.",
            "Effect layers add temporary bursts of lighting on top of your base layer — they fire automatically for raid mechanics, weather changes, and other in-game events.",
            "Switch keyboard layout (QWERTY / QWERTZ / AZERTY) in Settings — your keybinds remap automatically.",
            "Use the Job Gauge layer types to mirror your in-game gauges directly onto your devices.",
            "Export your layer configuration from the Mapping tab to share it or back it up before experimenting.",
            "The Audio Visualizer base layer turns your devices into a music spectrum analyser — pulses to whatever's playing on your PC.",
            "The Reactive Weather base layer changes colour based on the in-game weather and time of day.",
            "Unsupported device? If you have OpenRGB installed and running, enable it in Settings → Device Providers — it covers many third-party devices.",
            "The Battle Stance dynamic layer reacts to whether you're in combat — great for ambient lighting cues.",
        };

        // Stored as the English key, not the resolved string, so the property
        // re-localises on every read. Without this, switching language while
        // the Mapping tab is showing a tip leaves the previously-rendered
        // English text in place until the next tab visit.
        private string _rotatingTipKey = string.Empty;

        public string RotatingTip =>
            string.IsNullOrEmpty(_rotatingTipKey)
                ? string.Empty
                : LocalizationService.Instance[_rotatingTipKey];

        // Track the previously shown index so the next rotation always lands
        // on a different tip - random-with-replacement on a small list lands
        // on the same string roughly every N visits, which is jarring.
        private static int _lastTipIndex = -1;
        private static readonly Random _tipRandom = new Random();

        public void RefreshRotatingTip()
        {
            if (_tipKeys.Length == 0) return;

            int idx;
            if (_tipKeys.Length == 1)
            {
                idx = 0;
            }
            else
            {
                do { idx = _tipRandom.Next(_tipKeys.Length); }
                while (idx == _lastTipIndex);
            }

            _lastTipIndex = idx;
            _rotatingTipKey = _tipKeys[idx];
            OnPropertyChanged(nameof(RotatingTip));
        }

        // Forwarded from LocalizationService.PropertyChanged in the ctor - when
        // the user switches language, re-render whatever tip is currently
        // showing. The property getter does the lookup against the new
        // language's translation table.
        private void OnLocalizationVersionChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(LocalizationService.Version))
            {
                OnPropertyChanged(nameof(RotatingTip));
                TranslateMouseLights();
            }
        }

        private void TranslateMouseLights()
        {
            foreach (var drawn in VirtualDevices)
            {
                if (_connectedDevices == null || !_connectedDevices.TryGetValue(drawn.DeviceId, out var device)) continue;
                if (!RazerMouseLights.IsRazerMouse(device)) continue;

                var names = RazerMouseLights.Names(device.DeviceInfo.Model);
                foreach (var keycap in drawn.Keycaps) keycap.Label = names.GetValueOrDefault(keycap.LedType, keycap.Label);
            }
        }

        public void Dispose()
        {
            AppSettings.KeyboardLayoutChanged -= OnKeyboardLayoutChanged;
            GameController.jobChanged -= OnJobChanged;
            LocalizationService.Instance.PropertyChanged -= OnLocalizationVersionChanged;
            RGBController.ClearAvaloniaPreviewCallback();
            StopIdentifying();
            CommitEditing();
            _identifier.Dispose();
        }

        // Also runs when a replugged device gets a new picture.
        partial void OnSelectedVirtualDeviceChanged(VirtualDeviceViewModel oldValue, VirtualDeviceViewModel newValue)
        {
            if (oldValue != null) oldValue.IsIdentifying = false;
            RefreshCanIdentify();
        }

        partial void OnSelectedDeviceChanged(DeviceOptionItem value)
        {
            if (value != null && !_isRefreshingDevices) _wantedDevice = value.DeviceId;
            SelectedVirtualDevice = value == null
                ? null
                : VirtualDevices.FirstOrDefault(v => v.DeviceId == value.DeviceId);
            _selectedLayerIdForDisplay = -1;
            RefreshLayers();
            RefreshIsDeviceEnabled();
            SyncKeycapEditBadges();
        }

        partial void OnIsPreviewingChanged(bool value)
        {
            MappingLayers.SetPreview(value);
            if (value)
            {
                RGBController.SetAvaloniaPreviewCallback(OnPreviewTick);
            }
            else
            {
                RGBController.ClearAvaloniaPreviewCallback();
                VisualiseLayers();
            }
        }

        public void StopIdentifying()
        {
            if (SelectedVirtualDevice != null) SelectedVirtualDevice.IsIdentifying = false;
        }

        private void RefreshCanIdentify()
        {
            if (SelectedVirtualDevice != null)
                SelectedVirtualDevice.CanIdentify = IsSelectedDeviceEnabled && SelectedDevice is { IsConnected: true };
        }

        private bool BlinkLight(Guid deviceId, LedId? ledId)
        {
            Led led = null;
            if (ledId != null && _connectedDevices != null && _connectedDevices.TryGetValue(deviceId, out var device))
                led = device.Leds.FirstOrDefault(l => l.Id == ledId);
            return _identifier.Blink(led);
        }

        partial void OnIsSelectedDeviceEnabledChanged(bool value)
        {
            RefreshCanIdentify();
            if (_suspendDeviceEnabledSync) return;
            if (_connectedDevices == null || SelectedDevice == null) return;
            if (!_connectedDevices.TryGetValue(SelectedDevice.DeviceId, out var device)) return;
            if (value)
                RGBController.AddDevice(device);
            else
                RGBController.RemoveDevice(device);
        }

        // Populate device list from the live RGB surface and add defaults for
        // any new device that doesn't yet have layers in persistence.
        public void RefreshDevices(IReadOnlyDictionary<Guid, IRGBDevice> connectedDevices)
        {
            if (connectedDevices == null) return;
            _isRefreshingDevices = true;
            try { UpdateDevices(connectedDevices); }
            finally { _isRefreshingDevices = false; }
        }

        private void UpdateDevices(IReadOnlyDictionary<Guid, IRGBDevice> connectedDevices)
        {
            var known = _connectedDevices;
            _connectedDevices = connectedDevices;

            var keep = new HashSet<Guid>(connectedDevices.Keys);

            for (int i = Devices.Count - 1; i >= 0; i--)
            {
                if (!keep.Contains(Devices[i].DeviceId)) Devices.RemoveAt(i);
            }
            for (int i = VirtualDevices.Count - 1; i >= 0; i--)
            {
                var id = VirtualDevices[i].DeviceId;
                if (!keep.Contains(id)) VirtualDevices.RemoveAt(i);
                // A replugged device can come back as a new object with other lights.
                else if (known?.GetValueOrDefault(id) is { } before && !ReferenceEquals(before, connectedDevices[id]))
                    VirtualDevices[i] = BuildVirtualDevice(id, connectedDevices[id]);
            }

            bool layersChanged = false;

            foreach (var kvp in connectedDevices.ToList())
            {
                var isConnected = kvp.Value.ConnectionState != DeviceConnectionState.Disconnected;
                if (Devices.FirstOrDefault(d => d.DeviceId == kvp.Key) is { } listed)
                {
                    listed.IsConnected = isConnected;
                }
                else
                {
                    var option = new DeviceOptionItem(kvp.Key, kvp.Value.DeviceInfo.DeviceName, kvp.Value.DeviceInfo.DeviceType) { IsConnected = isConnected };
                    Devices.Insert(Devices.Count(d => CompareDevices(d, option) < 0), option);

                    VirtualDevices.Add(BuildVirtualDevice(kvp.Key, kvp.Value));
                }

                // The saved layers of an older file are not with their devices yet.
                if (MappingLayers.IsWaitingForDevices) continue;

                // Only seed defaults if the device has NO layers at all. If any
                // were restored from persistence we leave them alone and just
                // top up any missing Base/Effect pins.
                bool hasAny = MappingLayers.GetLayers().Values.Any(l => l.deviceGuid == kvp.Key);
                if (!hasAny)
                {
                    CreateDefaultLayers(kvp.Key, kvp.Value);
                    layersChanged = true;
                }
                else
                {
                    int before = MappingLayers.CountLayers();
                    EnsureBaseAndEffectLayers(kvp.Key, kvp.Value.DeviceInfo.DeviceType);
                    if (MappingLayers.CountLayers() != before) layersChanged = true;
                }
            }

            // Persist default layers immediately so the file exists from first
            // boot - without this the layers.chromatics4 file only appears once
            // the user interacts with the Mapping tab.
            if (layersChanged)
                MappingLayers.SaveMappings();

            // The selected device can have left the list above, and the one the
            // user chose can be back. Without a valid item the ComboBox is blank.
            var wanted = Devices.FirstOrDefault(d => d.DeviceId == _wantedDevice);
            if (wanted != null) SelectedDevice = wanted;
            else if (SelectedDevice == null || !Devices.Contains(SelectedDevice))
                SelectedDevice = Devices.FirstOrDefault();
            _wantedDevice ??= SelectedDevice?.DeviceId;

            // If SelectedDevice was already set, partial-method didn't run;
            // sync the virtual-device pointer manually so a freshly-enumerated
            // device swaps its keyboard in without needing a dropdown change.
            if (SelectedDevice != null && (SelectedVirtualDevice == null || !VirtualDevices.Contains(SelectedVirtualDevice) ||
                SelectedVirtualDevice.DeviceId != SelectedDevice.DeviceId))
            {
                SelectedVirtualDevice = VirtualDevices.FirstOrDefault(v => v.DeviceId == SelectedDevice.DeviceId);
            }

            NoDevicesAvailable = Devices.Count == 0;

            // Device set may have changed while SelectedDevice held steady -
            // re-pull layers so newly-seeded rows appear in the list.
            RefreshLayers();
            RefreshIsDeviceEnabled();
        }

        // Devices arrive in any order, and the list should not change with it.
        private static int CompareDevices(DeviceOptionItem a, DeviceOptionItem b)
        {
            var byName = string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
            return byName != 0 ? byName : a.DeviceId.CompareTo(b.DeviceId);
        }

        // Full default stack for a first-seen device. Mirrors the old
        // Uc_Mappings.CreateDefaults: Base first, a suite of gameplay-focused
        // Dynamic layers on keyboards, Effect last.
        private static void CreateDefaultLayers(Guid deviceId, IRGBDevice device)
        {
            var deviceType = device.DeviceInfo.DeviceType;
            if (deviceType == RGBDeviceType.None || deviceType == RGBDeviceType.All) return;

            var baseKeys = new Dictionary<int, LedId>();
            int baseIdx = 0;
            foreach (var led in device.Leds)
                baseKeys[baseIdx++] = led.Id;

            int z = 1;

            MappingLayers.AddLayer(0, LayerType.BaseLayer, deviceId, deviceType,
                (int)BaseLayerType.ReactiveWeather, z++, true,
                new Dictionary<int, LedId>(baseKeys), false, LayerModes.None);

            if (deviceType == RGBDeviceType.Keyboard)
            {
                MappingLayers.AddLayer(MappingLayers.CountLayers(), LayerType.DynamicLayer, deviceId, deviceType,
                    (int)DynamicLayerType.ReactiveWeatherHighlight, z++, true,
                    new Dictionary<int, LedId>(LedKeyHelper.DefaultKeys_ReactiveWeather), true, LayerModes.Interpolate);

                MappingLayers.AddLayer(MappingLayers.CountLayers(), LayerType.DynamicLayer, deviceId, deviceType,
                    (int)DynamicLayerType.Keybinds, z++, true,
                    new Dictionary<int, LedId>(LedKeyHelper.DefaultKeys_Keybinds), true, LayerModes.Interpolate);

                MappingLayers.AddLayer(MappingLayers.CountLayers(), LayerType.DynamicLayer, deviceId, deviceType,
                    (int)DynamicLayerType.HPTracker, z++, true,
                    new Dictionary<int, LedId>(LedKeyHelper.DefaultKeys_HP), true, LayerModes.Interpolate);

                MappingLayers.AddLayer(MappingLayers.CountLayers(), LayerType.DynamicLayer, deviceId, deviceType,
                    (int)DynamicLayerType.MPTracker, z++, true,
                    new Dictionary<int, LedId>(LedKeyHelper.DefaultKeys_MP), true, LayerModes.Interpolate);

                MappingLayers.AddLayer(MappingLayers.CountLayers(), LayerType.DynamicLayer, deviceId, deviceType,
                    (int)DynamicLayerType.TargetHP, z++, true,
                    new Dictionary<int, LedId>(LedKeyHelper.DefaultKeys_TargetHP), true, LayerModes.Interpolate);

                MappingLayers.AddLayer(MappingLayers.CountLayers(), LayerType.DynamicLayer, deviceId, deviceType,
                    (int)DynamicLayerType.Castbar, z++, true,
                    new Dictionary<int, LedId>(LedKeyHelper.DefaultKeys_Castbar), true, LayerModes.Interpolate);

                MappingLayers.AddLayer(MappingLayers.CountLayers(), LayerType.DynamicLayer, deviceId, deviceType,
                    (int)DynamicLayerType.EnmityTracker, z++, true,
                    new Dictionary<int, LedId>(LedKeyHelper.DefaultKeys_Enmity), true, LayerModes.Interpolate);
            }

            MappingLayers.AddLayer(MappingLayers.CountLayers(), LayerType.EffectLayer, deviceId, deviceType,
                0, z, true, new Dictionary<int, LedId>(baseKeys), false, LayerModes.None);

            Logger.WriteConsole(LoggerTypes.System,
                $"Creating default layers for device {device.DeviceInfo.DeviceName} ({deviceType}). Key count: {baseKeys.Count}");
        }

        public void RefreshLayers()
        {
            int? editing = Layers.FirstOrDefault(l => l.IsEditing)?.LayerId;

            foreach (var item in Layers)
                item.Dispose();
            Layers.Clear();
            if (SelectedDevice == null)
            {
                StopEditing(editing);
                return;
            }

            // Descending zindex so Effect (highest z) sits at the top of the list
            // and Base (lowest z) at the bottom, matching the old Uc_Mappings layout.
            var deviceLayers = MappingLayers.GetLayers().Values
                .Where(l => l.deviceGuid == SelectedDevice.DeviceId)
                .OrderByDescending(l => l.zindex);

            foreach (var layer in deviceLayers)
            {
                var card = WrapLayer(layer);
                card.IsEditing = layer.layerID == editing;
                card.IsSelected = layer.layerID == _selectedLayerIdForDisplay;
                Layers.Add(card);
            }
            if (!Layers.Any(l => l.IsEditing)) StopEditing(editing);
            SyncKeycapEditBadges();

            if (!IsPreviewing) VisualiseLayers();
        }

        // Saves the picks of a layer that is no longer on screen.
        private void StopEditing(int? layerId)
        {
            if (layerId is { } id) CommitPendingKeySelection(id);
            _pendingKeySelection.Clear();
        }

        private void CommitEditing()
        {
            if (Layers.FirstOrDefault(l => l.IsEditing) is { } editing) CommitPendingKeySelection(editing.LayerId);
        }

        public int AddDynamicLayer()
        {
            if (SelectedDevice == null) return -1;
            return AddLayerInternal(LayerType.DynamicLayer, SelectedDevice.DeviceId, SelectedDevice.DeviceType);
        }

        // Moves the layer at `fromIndex` to `toIndex` in the visible (zindex-
        // ordered) list, then renumbers zindex so persistence reflects the
        // new stacking order. Base/Effect layers are pinned: they can't move,
        // and DynamicLayers can't cross over them into the pinned slots.
        public void MoveLayer(int fromIndex, int toIndex)
        {
            if (fromIndex < 0 || toIndex < 0) return;
            if (fromIndex >= Layers.Count || toIndex >= Layers.Count) return;
            if (fromIndex == toIndex) return;

            var moving = Layers[fromIndex];
            if (moving.RootLayerType != LayerType.DynamicLayer) return;

            int clamped = ClampToDynamicRange(toIndex);
            if (clamped == fromIndex) return;

            Layers.Move(fromIndex, clamped);
            RenumberZIndex();
            if (!IsPreviewing) VisualiseLayers();
        }

        public void RemoveLayer(int layerId)
        {
            var vm = Layers.FirstOrDefault(l => l.LayerId == layerId);
            if (vm == null) return;
            if (vm.RootLayerType != LayerType.DynamicLayer) return;

            if (_selectedLayerIdForDisplay == layerId) _selectedLayerIdForDisplay = -1;

            if (vm.IsEditing)
            {
                vm.IsEditing = false;
                _pendingKeySelection.Clear();
                SyncKeycapEditBadges();
            }

            vm.Dispose();
            Layers.Remove(vm);
            MappingLayers.RemoveLayer(layerId);
            MappingLayers.SaveMappings();
            RenumberZIndex();
            if (!IsPreviewing) VisualiseLayers();
        }

        // List slot 0 holds Effect (top); the final slot holds Base (bottom).
        // Dynamic drops must stay strictly inside that range.
        private int ClampToDynamicRange(int index)
        {
            int min = 0;
            int max = Layers.Count - 1;
            if (Layers.Count > 0 && Layers[0].RootLayerType == LayerType.EffectLayer) min = 1;
            if (Layers.Count > 0 && Layers[^1].RootLayerType == LayerType.BaseLayer) max = Layers.Count - 2;
            if (index < min) return min;
            if (index > max) return max;
            return index;
        }

        public int DuplicateLayer(int layerId)
        {
            var source = MappingLayers.GetLayer(layerId);
            if (source == null) return -1;
            if (source.rootLayerType != LayerType.DynamicLayer) return -1;

            var copiedLeds = source.deviceLeds != null
                ? new Dictionary<int, LedId>(source.deviceLeds)
                : new Dictionary<int, LedId>();

            int newZ = Layers.Count + 1;
            int newId = MappingLayers.AddLayer(
                MappingLayers.CountLayers(),
                source.rootLayerType,
                source.deviceGuid,
                source.deviceType,
                source.layerTypeindex,
                newZ,
                source.Enabled,
                copiedLeds,
                source.allowBleed,
                source.layerModes);

            var created = MappingLayers.GetLayer(newId);
            if (created != null && created.deviceGuid == SelectedDevice?.DeviceId)
                InsertDynamicBelowEffect(WrapLayer(created));

            MappingLayers.SaveMappings();
            return newId;
        }

        public void ApplyKeyboardLayoutChange(KeyboardLocalization from, KeyboardLocalization to, bool remapLayers = true)
        {
            // The picks are keys of the old layout until they are saved and moved.
            CommitEditing();
            if (remapLayers)
                MappingLayers.RemapLedIdsForLayoutChange(from, to);
            MappingLayers.SaveMappings();
            RebuildKeyboardVirtualDevices();
            UndoKeySelection();
            RefreshLayers();
        }

        private void RebuildKeyboardVirtualDevices()
        {
            if (_connectedDevices == null) return;
            for (int i = 0; i < VirtualDevices.Count; i++)
            {
                var vd = VirtualDevices[i];
                if (vd.DeviceType != RGBDeviceType.Keyboard) continue;
                if (_connectedDevices.TryGetValue(vd.DeviceId, out var device))
                    VirtualDevices[i] = BuildVirtualDevice(vd.DeviceId, device);
            }
            if (SelectedDevice != null)
                SelectedVirtualDevice = VirtualDevices.FirstOrDefault(v => v.DeviceId == SelectedDevice.DeviceId);
        }

        // Bound to the "Add Layer" button. Currently only DynamicLayer is user-
        // addable (Base/Effect are seeded per device in CreateDefaultLayers).
        [RelayCommand]
        private void AddSelectedLayer()
        {
            if (SelectedDevice == null) return;
            AddDynamicLayer();
        }

        // Shows imported layers, positions and brightness, and gives a device
        // the base and effect layer that the file did not have.
        public void ReloadAfterImport()
        {
            // The file decides which keys a layer has, not picks from before.
            foreach (var layer in Layers) layer.IsEditing = false;
            _pendingKeySelection.Clear();

            foreach (var device in VirtualDevices) device.ApplySaved();
            if (_connectedDevices != null) RefreshDevices(_connectedDevices);
            else RefreshLayers();
        }

        private void OnKeyboardLayoutChanged(object sender, KeyboardLayoutChangedEventArgs e)
            => ApplyKeyboardLayoutChange(e.OldLayout, e.NewLayout, e.RemapLayers);

        private int AddLayerInternal(LayerType layerType, Guid deviceId, RGBDeviceType deviceType)
        {
            int zIndex = Layers.Count + 1;
            int newId = MappingLayers.AddLayer(
                MappingLayers.CountLayers(),
                layerType,
                deviceId,
                deviceType,
                0,
                zIndex,
                false,
                new Dictionary<int, LedId>(),
                false,
                LayerModes.Interpolate);

            var layer = MappingLayers.GetLayer(newId);
            if (layer != null && deviceId == SelectedDevice?.DeviceId)
                InsertDynamicBelowEffect(WrapLayer(layer));

            MappingLayers.SaveMappings();
            return newId;
        }

        // New dynamics land at the top of the dynamic range - just below the
        // Effect pin when present, otherwise at index 0. Matches the old flow
        // where newly added layers got the highest zindex and surfaced on top.
        private void InsertDynamicBelowEffect(LayerItemViewModel vm)
        {
            int insertAt = Layers.Count > 0 && Layers[0].RootLayerType == LayerType.EffectLayer
                ? 1
                : 0;
            Layers.Insert(insertAt, vm);
            RenumberZIndex();
        }

        // Every device must carry exactly one BaseLayer (pinned to lowest z) and
        // one EffectLayer (pinned to highest z). Seed whichever is missing so
        // older mapping files - or builds that persisted without them - still
        // come up with the required structural layers.
        private static void EnsureBaseAndEffectLayers(Guid deviceId, RGBDeviceType deviceType)
        {
            var existing = MappingLayers.GetLayers().Values
                .Where(l => l.deviceGuid == deviceId)
                .ToList();

            bool hasBase = existing.Any(l => l.rootLayerType == LayerType.BaseLayer);
            bool hasEffect = existing.Any(l => l.rootLayerType == LayerType.EffectLayer);

            int maxZ = existing.Count == 0 ? 0 : existing.Max(l => l.zindex);

            if (!hasBase)
            {
                MappingLayers.AddLayer(0, LayerType.BaseLayer, deviceId, deviceType,
                    0, 1, true, new Dictionary<int, LedId>(), false, LayerModes.None);
            }

            if (!hasEffect)
            {
                int effectZ = Math.Max(maxZ + 1, 2);
                MappingLayers.AddLayer(MappingLayers.CountLayers(), LayerType.EffectLayer, deviceId, deviceType,
                    0, effectZ, true, new Dictionary<int, LedId>(), false, LayerModes.None);
            }
        }

        // Below this LED count, a "keyboard" is almost certainly a zone-lit
        // board (1-5 zone Razer / Logitech / Corsair models) rather than a
        // per-key board. Drawing the full QWERTY layout for those gives the
        // user 104 mappable keycaps with only a handful that actually paint
        // - confusing, and most user mappings silently no-op. Below the
        // threshold we drop to the same flat-grid renderer that mice,
        // headsets, Hue and LIFX use. 20 is above any reasonable zone count
        // (the densest zone keyboards top out around 12) and well below the
        // ~40 minimum a real per-key keyboard exposes (alphabet alone is 26).
        private const int ZoneKeyboardLedThreshold = 20;

        private VirtualDeviceViewModel BuildVirtualDevice(Guid deviceId, IRGBDevice device)
        {
            var available = new HashSet<LedId>(device.Leds.Select(l => l.Id));
            var settings = AppSettings.GetSettings();

            bool isKeyboard = device.DeviceInfo.DeviceType == RGBDeviceType.Keyboard;
            bool isPerKeyKeyboard = isKeyboard && available.Count >= ZoneKeyboardLedThreshold;

            VirtualDeviceViewModel vdvm;
            if (isPerKeyKeyboard)
            {
                var reported = (device.DeviceInfo as IKeyboardDeviceInfo)?.Layout ?? KeyboardLayoutType.Unknown;
                bool iso = KeyLocalization.IsIso(settings.keyboardShape, reported, settings.keyboardLayout);
                vdvm = VirtualDeviceViewModel.BuildForKeyboard(deviceId, device.DeviceInfo.DeviceName, settings.keyboardLayout, available, iso);
            }
            else
            {
                // HashSet<LedId> enumerates in hash order - that's why users saw
                // "Mouse 20, Mouse 5, Mouse 17" instead of Mouse 1..n. Sort by the
                // LedId enum value so per-device key groups (Mouse1..MouseN,
                // Custom1..CustomN) render in natural ascending order. Zone-lit
                // keyboards fall through here too: their LedIds (Keyboard_Custom1..N
                // or a handful of named keys) get the same flat grid render as
                // any non-keyboard device.
                var centres = LightPositions.Read(device);
                IReadOnlyDictionary<LedId, string> names = null;
                if (RazerMouseLights.IsRazerMouse(device))
                {
                    names = RazerMouseLights.Names(device.DeviceInfo.Model);
                    available.IntersectWith(names.Keys);
                    centres = centres.Where(c => available.Contains(c.Key)).ToDictionary();
                }

                var keys = available
                    .OrderBy(id => (int)id)
                    .Select(id => new KeyboardKey(names?[id] ?? id.ToString(), id))
                    .ToList();
                // For zone-lit keyboards, report LedMatrix as the VM's device
                // type so VirtualDeviceViewModel.Build()'s internal routing
                // chooses BuildNonKeyboardLayout (flat grid) instead of
                // BuildKeyboardLayout (full QWERTY), and so SupportsDragReposition
                // / RefreshVirtualDevicePositions treat the tiles as user-
                // repositionable like any other non-keyboard device. The
                // underlying RGB.NET device.DeviceInfo.DeviceType remains
                // Keyboard for everyone else (RGBController, MappingLayers,
                // LayerCopier, raid-effect device-type gates).
                var vmDeviceType = isKeyboard ? RGBDeviceType.LedMatrix : device.DeviceInfo.DeviceType;
                vdvm = VirtualDeviceViewModel.BuildFromKeys(deviceId, device.DeviceInfo.DeviceName, vmDeviceType, keys, available,
                                                            centres);
            }

            vdvm.SetPickKeyCallback(PickKey);
            vdvm.SetBlinkCallback(led => BlinkLight(deviceId, led));
            return vdvm;
        }

        private LayerItemViewModel WrapLayer(Layer layer)
        {
            return new LayerItemViewModel(
                layer,
                onEdit: id => ToggleEditing(id),
                onCopy: id => DuplicateLayer(id),
                onDelete: id => RemoveLayer(id),
                onClearKeys: ClearKeySelection,
                onReverseKeys: ReverseKeySelection,
                onUndoKeys: UndoKeySelection,
                onLayerStateChanged: () => { if (!IsPreviewing) VisualiseLayers(); });
        }

        // Flip the edit flag on the clicked layer, clearing it on every other
        // layer so only one card is highlighted at a time. Commits any
        // in-progress key selection from the previously-editing layer and loads
        // the new target's saved keys into _pendingKeySelection so virtual
        // keycap badges reflect the current mapped state immediately.
        private void ToggleEditing(int layerId)
        {
            var target = Layers.FirstOrDefault(l => l.LayerId == layerId);
            if (target == null) return;

            bool turningOn = !target.IsEditing;

            // Commit and clear any in-progress key selection before switching.
            var currentEditing = Layers.FirstOrDefault(l => l.IsEditing);
            if (currentEditing != null)
                CommitPendingKeySelection(currentEditing.LayerId);
            _pendingKeySelection.Clear();

            foreach (var l in Layers) l.IsEditing = false;

            if (turningOn)
            {
                target.IsEditing = true;
                var layer = MappingLayers.GetLayer(layerId);
                if (layer?.deviceLeds != null)
                {
                    foreach (var kvp in layer.deviceLeds)
                        _pendingKeySelection[kvp.Key] = kvp.Value;
                }
            }
            else
            {
                // Edit mode closed - repaint the static layer view so the
                // committed key selection shows immediately without preview.
                if (!IsPreviewing) VisualiseLayers();
            }

            SyncKeycapEditBadges();
        }

        private void RenumberZIndex()
        {
            // Top of the list = highest z (renders last, on top). Bottom = lowest
            // z (renders first). Assigning Count-i keeps the visual ordering and
            // the persisted zindex semantics in sync.
            for (int i = 0; i < Layers.Count; i++)
            {
                int z = Layers.Count - i;
                if (Layers[i].ZIndex != z) Layers[i].ZIndex = z;
            }
        }

        // Called by VirtualDeviceView when a keycap is clicked while any layer
        // is in edit mode. Toggles the led into/out of _pendingKeySelection and
        // shifts 1-based indices down when a middle entry is removed, mirroring
        // the old Uc_Mappings OnKeyCapPressed flow.
        public void PickKey(LedId ledId)
        {
            if (!Layers.Any(l => l.IsEditing)) return;

            if (_pendingKeySelection.ContainsValue(ledId))
            {
                var entry = _pendingKeySelection.First(kvp => kvp.Value == ledId);
                int removedKey = entry.Key;
                _pendingKeySelection.Remove(removedKey);
                var toShift = _pendingKeySelection
                    .Where(kvp => kvp.Key > removedKey)
                    .OrderBy(kvp => kvp.Key)
                    .ToList();
                foreach (var kvp in toShift)
                {
                    _pendingKeySelection.Remove(kvp.Key);
                    _pendingKeySelection[kvp.Key - 1] = kvp.Value;
                }
            }
            else
            {
                int nextIndex = _pendingKeySelection.Count == 0
                    ? 1
                    : _pendingKeySelection.Keys.Max() + 1;
                _pendingKeySelection[nextIndex] = ledId;
            }

            SyncKeycapEditBadges();
        }

        private void ClearKeySelection()
        {
            _pendingKeySelection.Clear();
            SyncKeycapEditBadges();
        }

        private void ReverseKeySelection()
        {
            if (_pendingKeySelection.Count == 0) return;
            var values = _pendingKeySelection
                .OrderBy(kvp => kvp.Key)
                .Select(kvp => kvp.Value)
                .ToList();
            values.Reverse();
            _pendingKeySelection.Clear();
            for (int i = 0; i < values.Count; i++)
                _pendingKeySelection[i + 1] = values[i];
            SyncKeycapEditBadges();
        }

        private void UndoKeySelection()
        {
            var editingLayer = Layers.FirstOrDefault(l => l.IsEditing);
            if (editingLayer == null) return;
            var layer = MappingLayers.GetLayer(editingLayer.LayerId);
            _pendingKeySelection.Clear();
            if (layer?.deviceLeds != null)
                foreach (var kvp in layer.deviceLeds)
                    _pendingKeySelection[kvp.Key] = kvp.Value;
            SyncKeycapEditBadges();
        }

        private void CommitPendingKeySelection(int layerId)
        {
            var layer = MappingLayers.GetLayer(layerId);
            if (layer == null) return;
            layer.deviceLeds = new Dictionary<int, LedId>(_pendingKeySelection);
            layer.requestUpdate = true;
            MappingLayers.UpdateLayer(layer);
            MappingLayers.SaveSoon();
        }

        // Writes IsEditing + EditIndex onto every keycap of the currently
        // displayed virtual device so the canvas reflects _pendingKeySelection.
        private void SyncKeycapEditBadges()
        {
            var device = SelectedVirtualDevice;
            if (device == null) return;
            // Older layers can hold lights that are no longer drawn. Number only
            // the ones on screen.
            var drawn = device.Keycaps.Select(k => k.LedType).ToHashSet();
            var ledToIndex = _pendingKeySelection.Where(kvp => drawn.Contains(kvp.Value)).OrderBy(kvp => kvp.Key)
                .Select((kvp, i) => (kvp.Value, Number: i + 1)).ToDictionary(k => k.Value, k => k.Number);
            bool anyEditing = Layers.Any(l => l.IsEditing);
            foreach (var keycap in device.Keycaps)
            {
                bool inSelection = false;
                int idx = 0;
                if (anyEditing) inSelection = ledToIndex.TryGetValue(keycap.LedType, out idx);
                keycap.IsEditing = inSelection;
                keycap.EditIndex = inSelection ? idx.ToString() : string.Empty;
            }
        }

        private void RefreshIsDeviceEnabled()
        {
            _suspendDeviceEnabledSync = true;
            try
            {
                if (_connectedDevices == null || SelectedDevice == null)
                {
                    IsSelectedDeviceEnabled = true;
                    return;
                }
                if (!_connectedDevices.TryGetValue(SelectedDevice.DeviceId, out var device))
                {
                    IsSelectedDeviceEnabled = true;
                    return;
                }
                var activeDevices = RGBController.GetActiveDevices();
                IsSelectedDeviceEnabled = activeDevices == null
                    || !activeDevices.TryGetValue(device, out bool active)
                    || active;
            }
            finally
            {
                _suspendDeviceEnabledSync = false;
                RefreshCanIdentify();
            }
        }

        // Paints each keycap with its layer's accent color when not in preview.
        // If a specific layer is selected for display, only that layer's keys
        // are highlighted - all others reset to DarkGray, giving the user a
        // clear picture of exactly which keys belong to that layer.
        public void VisualiseLayers()
        {
            var device = SelectedVirtualDevice;
            if (device == null) return;

            var keycapByLed = device.Keycaps
                .Where(k => !k.IsEditing)
                .ToDictionary(k => k.LedType, k => k);

            foreach (var keycap in keycapByLed.Values)
                keycap.FillColor = System.Drawing.Color.DarkGray;

            var layers = MappingLayers.GetLayers().Values
                .Where(l => l.deviceGuid == device.DeviceId)
                .OrderBy(l => l.zindex);

            if (_selectedLayerIdForDisplay >= 0)
            {
                // Selection mode: highlight only the selected layer's keys.
                var selLayer = MappingLayers.GetLayer(_selectedLayerIdForDisplay);
                if (selLayer?.deviceLeds != null)
                {
                    var selColor = (System.Drawing.Color)EnumExtensions
                        .GetAttribute<System.ComponentModel.DefaultValueAttribute>(selLayer.rootLayerType).Value;
                    foreach (var ledId in selLayer.deviceLeds.Values)
                    {
                        if (keycapByLed.TryGetValue(ledId, out var keycap))
                            keycap.FillColor = selColor;
                    }
                }
                return;
            }

            // Normal mode: paint all enabled layers in zindex order (ascending
            // so higher-z layers paint over lower-z, matching the render stack).
            foreach (var layer in layers)
            {
                if (layer.rootLayerType == LayerType.BaseLayer && !layer.Enabled) continue;
                if (!layer.Enabled || layer.rootLayerType == LayerType.EffectLayer) continue;
                if (layer.deviceLeds == null) continue;

                var highlight = (System.Drawing.Color)EnumExtensions
                    .GetAttribute<System.ComponentModel.DefaultValueAttribute>(layer.rootLayerType).Value;

                foreach (var ledId in layer.deviceLeds.Values)
                {
                    if (keycapByLed.TryGetValue(ledId, out var keycap))
                        keycap.FillColor = highlight;
                }
            }
        }

        // Reads live LED colors from the RGB surface and applies them to the
        // keycaps so the virtual device mirrors the hardware state.
        private void VisualisePreview()
        {
            var device = SelectedVirtualDevice;
            if (device == null) return;
            if (_connectedDevices == null || SelectedDevice == null) return;
            if (!_connectedDevices.TryGetValue(SelectedDevice.DeviceId, out var rgbDevice)) return;

            var keycapByLed = device.Keycaps
                .Where(k => !k.IsEditing)
                .ToDictionary(k => k.LedType, k => k);

            foreach (var led in rgbDevice.Leds)
            {
                if (!keycapByLed.TryGetValue(led.Id, out var keycap)) continue;
                keycap.FillColor = System.Drawing.Color.FromArgb(
                    (int)(led.Color.A * 255),
                    (int)(led.Color.R * 255),
                    (int)(led.Color.G * 255),
                    (int)(led.Color.B * 255));
            }
        }

        // Called from Surface_Updating (background thread). Throttled to one
        // pending UI dispatch at a time so rapid surface ticks don't queue up.
        private void OnPreviewTick()
        {
            if (_previewUpdatePending || !IsOnScreen) return;
            _previewUpdatePending = true;
            Dispatcher.UIThread.Post(() =>
            {
                _previewUpdatePending = false;
                if (IsPreviewing) VisualisePreview();
            }, DispatcherPriority.Background);
        }

        // Toggles the selected-for-display layer. Clicking the same layer again
        // deselects it (returning to the all-layers view).
        public void SelectLayer(int layerId)
        {
            // Negative id = forced deselect; positive = toggle.
            int newSelection = layerId < 0 ? -1
                : _selectedLayerIdForDisplay == layerId ? -1
                : layerId;

            foreach (var lvm in Layers)
                lvm.IsSelected = lvm.LayerId == newSelection;

            _selectedLayerIdForDisplay = newSelection;
            if (!IsPreviewing) VisualiseLayers();
        }

        // Clears the selected layer and returns to the all-layers view.
        // Called from the view when the user clicks in the empty list area.
        public void ClearLayerSelection()
        {
            if (_selectedLayerIdForDisplay < 0) return;
            foreach (var lvm in Layers) lvm.IsSelected = false;
            _selectedLayerIdForDisplay = -1;
            if (!IsPreviewing) VisualiseLayers();
        }

        private void OnJobChanged()
        {
            Dispatcher.UIThread.Post(() =>
            {
                foreach (var layer in Layers)
                    layer.RefreshHelpText();
            });
        }
    }
}
