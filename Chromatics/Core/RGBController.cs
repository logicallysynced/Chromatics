using Chromatics.Extensions.RGB.NET;
using Chromatics.Core.Providers;
using Chromatics.Extensions.RGB.NET.ColorCorrections;
using Chromatics.Extensions.RGB.NET.Devices;
using Chromatics.Helpers;
using Chromatics.Helpers.SavedDevices;
using Chromatics.Layers;
using Chromatics.Models;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace Chromatics.Core
{
    public static class RGBController
    {
        // Fires whenever a device is added or removed. The Avalonia Mapping view
        // subscribes to keep its device list and keycap layouts in sync.
        public static event EventHandler DeviceConnectionChanged;

        // Layers paint only the LEDs they change and count on the others keeping
        // their colour, and on transparent colours leaving a LED alone.
        private static readonly RGBSurface surface = new(
            new SurfaceOptions { ClearAfterCommit = false, CompositeOverBlack = false }, new ConsoleLoggerFactory());

        internal static DeviceHost Devices { get; } = CreateDeviceHost();

        /// <summary>Gives the devices to their own apps while FFXIV is not running, if the user wants that.</summary>
        public static DeviceControl Control { get; } = new(
            () => DeviceControl.IsIdle(_loaded, AppSettings.GetSettings().releaseDevicesWhenDisconnected, GameController.IsGameConnected(), GameController.IsGameRunning),
            released => Devices.SetReleasedAsync(released));

        private static bool _loaded;

        private static readonly System.Threading.Lock _devicesLock = new();
        private static Dictionary<Guid, IRGBDevice> _devices = new Dictionary<Guid, IRGBDevice>();

        private static readonly System.Threading.Lock _activeDevicesLock = new();
        private static Dictionary<IRGBDevice, bool> _activeDevices = new Dictionary<IRGBDevice, bool>();

        // Kept between connects, so a returning device has its brightness at once.
        // The global slider applies on top: 50% of 80% is 40%.
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, BrightnessCorrection> _perDeviceBrightness = new();

        private static readonly System.Threading.Lock _savedDevicesLock = new();
        private static DeviceUpgrade _savedDevices;

        // Tagged-effect tracking for animations that need targeted teardown
        // (e.g. when the user toggles "Startup Animation" off mid-cycle, we
        // need to stop ONLY the rainbow groups, not every running effect).
        // Keys are short, hardcoded category names ("startup", "title");
        // values are the EffectLedGroups that belong to that animation.
        private static readonly Dictionary<string, List<EffectLedGroup>> _taggedEffects = new();
        // Parallel index keyed by source device — lets the EffectLayer per-device
        // toggle attach/detach a single device's tagged group without disturbing
        // the rest of the rig. Populated by the deviceGuid-aware overload of
        // RegisterTaggedEffect; kept in sync by StopTaggedEffects /
        // DetachTaggedEffectForDevice.
        private static readonly Dictionary<string, Dictionary<Guid, EffectLedGroup>> _taggedEffectsByDevice = new();
        private static readonly System.Threading.Lock _taggedEffectsLock = new();

        // ConcurrentDictionary because the game-loop thread mutates this while
        // RaidEffectProcessor / GoldSaucerVegas read it from the RGB.NET timer
        // thread via surface.Updating.
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, EffectLedGroup[]> _layergroups
            = new System.Collections.Concurrent.ConcurrentDictionary<int, EffectLedGroup[]>();


        private static PaletteColorModel _colorPalette = new PaletteColorModel();

        private static EffectTypesModel _effects = new EffectTypesModel();

        private static readonly System.Threading.Lock _runningEffectsLock = new();
        private static List<EffectLedGroup> _runningEffects = new List<EffectLedGroup>();

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, bool> _baseLayerEffects = new();

        private static volatile bool _closing;
        private static readonly System.Threading.ManualResetEventSlim _setupIdle = new(true);

        private static TimerUpdateTrigger _timerUpdateTrigger;

        private const double IdleUpdateFrequency = 0.05; // 20 Hz

        // Sets the surface tick rate from live state: the idle rate applies
        // only while the setting is on AND the game is genuinely detached.
        // Derived from GameController.IsGameConnected rather than a flag the
        // callers pass, because RunStartupEffects (which used to pass
        // idle:true) also runs on device hot-plug and re-enable while the
        // game is connected - trusting the flag throttled mid-game. With
        // the setting off, idle is always false, so the configured rate
        // runs in every state.
        public static void ApplyUpdateRate()
        {
            if (_timerUpdateTrigger == null) return;

            var settings = AppSettings.GetSettings();
            bool idle = settings.idleRefreshWhenDisconnected && !GameController.IsGameConnected();
            _timerUpdateTrigger.Interval = TimeSpan.FromSeconds(idle ? IdleUpdateFrequency : settings.rgbRefreshRate);
        }

        // Called when the user flips the idle-refresh setting so the change
        // lands immediately instead of on the next connect or disconnect.
        public static void ReapplyIdleUpdateRate() => ApplyUpdateRate();

        public static void Setup()
        {
            _setupIdle.Reset();
            try
            {
                //Bind to console
                Logger.WriteConsole(Enums.LoggerTypes.Devices, @"Looking for RGB Devices..");

                var appSettings = AppSettings.GetSettings();

                // One after another, so devices with the same name are numbered in
                // the same order on every launch and keep their layers.
                foreach (var entry in DeviceProviders.All)
                {
                    if (_closing) break;
                    DeviceProviders.LoadIfEnabled(entry).Wait();
                }

                if (appSettings.rgbRefreshRate <= 0) appSettings.rgbRefreshRate = 0.05;

                _timerUpdateTrigger = new TimerUpdateTrigger(TimeSpan.FromSeconds(appSettings.rgbRefreshRate), loggerFactory: new ConsoleLoggerFactory());
                surface.AddUpdateTrigger(_timerUpdateTrigger);
                _timerUpdateTrigger.Start();

                surface.AlignDevices();
                surface.Updating += Surface_Updating;

                #if DEBUG
                    Logger.WriteConsole(Enums.LoggerTypes.Devices, $"{surface.Devices.Length} devices loaded.");
                #endif
                
                _loaded = true;
            }
            catch (Exception ex)
            {
                Logger.WriteConsole(Enums.LoggerTypes.Error, $"RGBController Setup Error: {ex.Message}");
            }
            finally
            {
                _setupIdle.Set();
            }
        }

        public static void RemoveDevice(IRGBDevice device)
        {
            if (device == null) return;

            var deviceGuid = GetDeviceGuid(device);
            if (deviceGuid != Guid.Empty)
                MappingLayers.SetDeviceDisabled(deviceGuid, true);

            // Taking it off the surface leaves a light on the last colour we sent.
            if (surface.Devices.Contains(device) && device is ISwitchableDevice switchable)
            {
                switchable.Pause();
                RunOnWorker(switchable.RestoreAsync);
            }

            Devices.SetDisabled(device, true);
            SetActive(device, false);
        }

        public static void AddDevice(IRGBDevice device)
        {
            if (device == null) return;

            var deviceGuid = GetDeviceGuid(device);
            if (deviceGuid != Guid.Empty)
                MappingLayers.SetDeviceDisabled(deviceGuid, false);

            if (!surface.Devices.Contains(device))
            {
                Devices.SetDisabled(device, false);

                // Before the flush below, or a queue that is still paused drops
                // that frame and the light keeps its restored colour.
                (device as ISwitchableDevice)?.Resume();

                JoinRunningEffects(device, deviceGuid);
                try { surface.Update(UpdateFlags.FlushLeds); }
                catch (Exception ex) { Debug.WriteLine(ex); }

                // After the flush, so a light wakes up already showing our colours.
                if (device is ISwitchableDevice switchable)
                    RunOnWorker(switchable.WakeAsync);
            }

            SetActive(device, true);
        }

        private static void SetActive(IRGBDevice device, bool active)
        {
            lock (_activeDevicesLock) _activeDevices[device] = active;
        }

        // Effects and layers collect their LEDs when they start, so a device that
        // comes later has to be added to them.
        private static void JoinRunningEffects(IRGBDevice device, Guid deviceGuid)
        {
            if (deviceGuid == Guid.Empty) return;

            SyncTaggedEffectsForDevice(deviceGuid);

            foreach (var layer in MappingLayers.GetLayers().Values)
                if (layer.deviceGuid == deviceGuid) layer.requestUpdate = true;
        }

        // These talk to the light over the network, so the UI does not wait.
        private static void RunOnWorker(Func<Task> work) => Task.Run(async () =>
        {
            try { await work(); }
            catch (Exception ex) { Debug.WriteLine(ex); }
        });

        // Reverse lookup from IRGBDevice to the Chromatics-managed GUID. Used by
        // tagged-effect builders (RunStartupEffects, BuildTitleScreenAnimation)
        // that iterate surface.Devices and need to consult the per-device
        // EffectLayer toggle. Returns Guid.Empty when the device hasn't yet been
        // registered through DevicesChanged.Added — caller treats Empty as "no
        // toggle known, paint as normal".
        public static Guid GetDeviceGuid(IRGBDevice device)
        {
            if (device == null) return Guid.Empty;
            lock (_devicesLock)
            {
                foreach (var kvp in _devices)
                {
                    if (ReferenceEquals(kvp.Value, device))
                        return kvp.Key;
                }
            }
            return Guid.Empty;
        }

        private static void AttachBrightness(IRGBDevice device, Guid deviceGuid)
        {
            var correction = _perDeviceBrightness.GetOrAdd(deviceGuid, _ => new BrightnessCorrection());
            correction.BrightnessPercent = MappingLayers.GetDeviceBrightness(deviceGuid);

            BrightnessCorrection[] wanted = [BrightnessCorrection.Global, correction];
            var current = device.ColorCorrections.OfType<BrightnessCorrection>().ToList();
            foreach (var missing in wanted.Except(current)) device.ColorCorrections.Add(missing);
            foreach (var old in current.Except(wanted)) device.ColorCorrections.Remove(old);
        }

        // Pushes a new per-device brightness value to the active correction.
        // Called by MappingLayers.SetDeviceBrightness after persisting; the
        // next render frame picks up the new value via _brightnessPercent.
        public static void SetDeviceBrightness(Guid deviceGuid, int value)
        {
            if (_perDeviceBrightness.TryGetValue(deviceGuid, out var correction))
                correction.BrightnessPercent = value;
        }

        private static DeviceHost CreateDeviceHost()
        {
            var host = new DeviceHost(surface, PrepareDevice, device => MappingLayers.IsDeviceDisabled(GetDeviceGuid(device)));
            host.Added += OnDeviceAdded;
            host.Lost += _ => DeviceConnectionChanged?.Invoke(null, EventArgs.Empty);
            host.Returned += _ => DeviceConnectionChanged?.Invoke(null, EventArgs.Empty);
            host.Removed += OnDeviceRemoved;
            return host;
        }

        // Runs before the device is drawn for the first time.
        private static void PrepareDevice(IRGBDevice device)
        {
            var guid = Identify(device);
            AttachBrightness(device, guid);

            // Without a LED no layer can paint the device.
            DefaultLayoutInference.Apply(device);

            // Logitech puts every key in one row, and effects that read key
            // positions come out as stripes.
            LogitechLayoutFixup.Apply(device);
        }

        private static Guid Identify(IRGBDevice device)
        {
            var guid = GetSavedId(device);
            lock (_devicesLock) _devices[guid] = device;
            return guid;
        }

        /// <summary>The id a device's layers and settings are saved under. Works before the device is added.</summary>
        public static Guid GetSavedId(IRGBDevice device) =>
            SavedDevices().Add(FoundDevices.Describe(device), [.. device.Leds.Select(led => led.Id)]);

        // Needs the user's layers, which load before the first device.
        private static DeviceUpgrade SavedDevices()
        {
            lock (_savedDevicesLock) return _savedDevices ??= new DeviceUpgrade(Logger.LogFiles());
        }

        /// <summary>Reads the saved devices again for the next device that is found.</summary>
        public static void ForgetSavedDevices()
        {
            lock (_savedDevicesLock) _savedDevices = null;
        }

        /// <summary>Whether to ask which device some saved layers belong to. Only once, and only after every provider has loaded.</summary>
        public static bool ShouldMatchDevices => _loaded && SavedDevices().ShouldAsk;

        public static IReadOnlyList<DeviceQuestion> GetDeviceQuestions() => SavedDevices().Questions();

        public static void MatchDevicesLater() => SavedDevices().AskLater();

        /// <summary>Flashes a device white, so the user can see which one it is.</summary>
        /// <param name="hardwareId">As in <see cref="GetDeviceQuestions"/>.</param>
        public static async Task FlashAsync(string hardwareId)
        {
            if (SavedDevices().IdOf(hardwareId) is not { } guid) return;
            IRGBDevice device;
            lock (_devicesLock) _devices.TryGetValue(guid, out device);
            if (device == null) return;

            var brush = new SolidColorBrush(Rgb.Of(255, 255, 255));
            var group = new EffectLedGroup(surface, device.Leds) { ZIndex = int.MaxValue, Brush = brush };
            try
            {
                for (int i = 0; i < 6; i++)
                {
                    brush.Color = i % 2 == 0 ? Rgb.Of(255, 255, 255) : Rgb.Of(0, 0, 0);
                    await Task.Delay(250);
                }
            }
            finally { group.Detach(); }
        }

        /// <summary>Gives saved layers to the devices the user chose.</summary>
        /// <param name="answers">Saved id to hardware id, as the window returns them.</param>
        public static void MatchDevices(IReadOnlyDictionary<Guid, string> answers)
        {
            var layersBefore = MappingLayers.GetLayers().Values.Select(layer => (layer.layerID, layer.deviceGuid)).ToList();
            foreach (var move in SavedDevices().Answer(answers))
            {
                // Its own layers are gone now, and nothing else lets go of their lights.
                foreach (var (layerId, _) in layersBefore.Where(layer => layer.deviceGuid == move.From)) RemoveLayerGroup(layerId);

                IRGBDevice device;
                lock (_devicesLock)
                {
                    if (!_devices.Remove(move.From, out device)) continue;
                    _devices[move.To] = device;
                }

                foreach (var tag in new[] { "startup", "title" }) SyncTaggedEffectForDevice(tag, move.From, device, effectsEnabled: false, buildIfEnabled: null);
                AttachBrightness(device, move.To);

                if (MappingLayers.IsDeviceDisabled(move.To)) RemoveDevice(device);
                else
                {
                    AddDevice(device);
                    JoinRunningEffects(device, move.To);
                }
            }
            DeviceConnectionChanged?.Invoke(null, EventArgs.Empty);
        }

        private static void OnDeviceAdded(IRGBDevice device)
        {
            var guid = GetDeviceGuid(device);
            var disabled = MappingLayers.IsDeviceDisabled(guid);
            SetActive(device, !disabled);

            WarnLimitedDevice(device);
            surface.AlignDevices();
            if (!disabled) JoinRunningEffects(device, guid);
            DeviceConnectionChanged?.Invoke(null, EventArgs.Empty);
        }

        private static void OnDeviceRemoved(IRGBDevice device)
        {
            List<Guid> guids;
            lock (_devicesLock)
            {
                guids = _devices.Where(d => ReferenceEquals(d.Value, device)).Select(d => d.Key).ToList();
                foreach (var guid in guids) _devices.Remove(guid);
            }

            // It can come back as a new object with the same id, which would
            // count as animated while the animation holds the old lights.
            foreach (var guid in guids)
                foreach (var tag in new[] { "startup", "title" })
                    if (TakeTaggedEffect(tag, guid) is { } effect) Stop(effect);

            lock (_activeDevicesLock) _activeDevices.Remove(device);
            surface.AlignDevices();
            DeviceConnectionChanged?.Invoke(null, EventArgs.Empty);
        }

        public static void Unload()
        {
            // The window can close while launch is still loading. Closing the
            // providers also cancels the one that is starting.
            _closing = true;
            try { Devices.CloseAsync(TimeSpan.FromSeconds(30)).Wait(); }
            catch (Exception ex)
            {
                Logger.WriteConsole(Enums.LoggerTypes.Error, $"Could not close every device: {ex.GetBaseException().Message}");
            }
            _setupIdle.Wait(TimeSpan.FromSeconds(5));

            try
            {
                _timerUpdateTrigger?.Dispose();
                _timerUpdateTrigger = null;
                surface.Updating -= Surface_Updating;
                surface.Dispose();
            }
            catch (Exception ex)
            {
                Logger.WriteConsole(Enums.LoggerTypes.Error, $"RGBController Unload Error: {ex.Message}");
            }
            finally
            {
                _loaded = false;
            }
        }

        // Effects that need the position of each LED look wrong on devices
        // without per-LED control. Nobody can tell that from a bug without a hint.
        private static readonly Dictionary<string, string> _limitedDeviceTypeWarnings = new(StringComparer.Ordinal)
        {
            ["LogitechZoneRGBDevice"]      = "is using zone-based lighting (the SDK limits this model to a small number of zones); radial effects (CircularPulse, BPMRipple, AudioVisualizer) will look like horizontal stripes rather than circles",
            ["LogitechPerDeviceRGBDevice"] = "is using single-colour lighting (the SDK exposes one zone for the whole device); radial and per-key effects will paint a single uniform colour",
        };

        private static void WarnLimitedDevice(IRGBDevice device)
        {
            if (_limitedDeviceTypeWarnings.TryGetValue(device.GetType().Name, out var description))
                Logger.WriteConsole(Enums.LoggerTypes.Devices, $"[Devices] '{device.DeviceInfo.DeviceName}' {description}.", forwardToSentry: false);
        }

        public static bool IsLoaded()
        {
            return _loaded;
        }

        public static PaletteColorModel GetActivePalette()
        {
            return _colorPalette;
        }

        public static bool LoadColorPalette()
        {
            if (FileOperationsHelper.LoadColorMappings() is not { } palette) return false;
            _colorPalette = palette;
            return true;
        }

        public static bool SaveColorPalette()
        {
            FileOperationsHelper.SaveColorMappings(_colorPalette);
            ApplyPalette();
            return true;
        }

        private static readonly Helpers.DelayedSave _delayedPaletteSave = new(() => FileOperationsHelper.SaveColorMappings(_colorPalette));

        /// <summary>Shows a changed colour at once and saves it when the user stops dragging.</summary>
        public static void PaletteChanged()
        {
            ApplyPalette();
            _delayedPaletteSave.Request();
        }

        private static void ApplyPalette()
        {
            foreach (var layer in MappingLayers.GetLayers())
                layer.Value.requestUpdate = true;
        }

        public static bool ImportColorPalette(string path)
        {
            var colorPalette = FileOperationsHelper.ImportColorMappingsFromPath(path);
            if (colorPalette == null) return false;

            _colorPalette = colorPalette;
            SaveColorPalette();
            return true;
        }

        public static bool ExportColorPalette(string path)
        {
            FileOperationsHelper.ExportColorMappingsToPath(_colorPalette, path);
            return true;
        }

        public static EffectTypesModel GetEffectsSettings()
        {
            return _effects;
        }

        public static bool LoadEffectsSettings()
        {
            if (FileOperationsHelper.LoadEffectSettings() is not { } effects) return false;
            _effects = effects;
            return true;
        }

        public static bool SaveEffectsSettings()
        {
            FileOperationsHelper.SaveEffectSettings(_effects);
            return true;
        }

        // Reconciles a single device's contribution to any currently-active
        // tagged effect (startup animation, title screen) with the device's
        // EffectLayer toggle state. Per-device — does NOT touch other devices'
        // groups, so toggling one device does not disturb the rest of the
        // rig's animation phase.
        //
        //   - Effects toggled OFF for the device: detach + remove its group
        //     from the tagged-effect tracking. Other devices' groups keep
        //     painting at their current phase.
        //   - Effects toggled ON for the device: build a new group for just
        //     this device using the current animation's gradient/decorator
        //     setup, attach it, and register under the existing tag. Joins
        //     mid-animation; the new group inherits the global gradient
        //     phase (MoveGradientDecorator advances over time, doesn't
        //     restart on re-attach).
        public static void SyncTaggedEffectsForDevice(Guid deviceGuid)
        {
            if (deviceGuid == Guid.Empty) return;
            bool effectsEnabled = MappingLayers.IsDeviceEffectsEnabled(deviceGuid);

            // Resolve the IRGBDevice for this guid — needed when (re)building.
            IRGBDevice device;
            lock (_devicesLock) { _devices.TryGetValue(deviceGuid, out device); }
            if (device == null) return;

            // Nothing is running if every device had its effects off.
            if (effectsEnabled && _loaded && !GameController.IsGameConnected() && !HasActiveTaggedEffect("startup")) RunStartupEffects();
            if (effectsEnabled && GameController.IsOnTitle && !HasActiveTaggedEffect("title")) GameController.BuildTitleScreenAnimation();

            SyncTaggedEffectForDevice("startup", deviceGuid, device, effectsEnabled,
                                      buildIfEnabled: () => BuildStartupEffectForDevice(device, deviceGuid));
            SyncTaggedEffectForDevice("title", deviceGuid, device, effectsEnabled,
                                      buildIfEnabled: () => BuildTitleEffectForDevice(device, deviceGuid));
        }

        private static void SyncTaggedEffectForDevice(string tag, Guid deviceGuid, IRGBDevice device,
                                                      bool effectsEnabled, Action buildIfEnabled)
        {
            if (!HasActiveTaggedEffect(tag)) return;

            EffectLedGroup existing = null;
            lock (_taggedEffectsLock)
            {
                if (_taggedEffectsByDevice.TryGetValue(tag, out var byDevice))
                    byDevice.TryGetValue(deviceGuid, out existing);
            }

            if (!effectsEnabled && existing != null)
            {
                // Effects just turned OFF for this device — detach its group
                // without disturbing groups on other devices.
                if (TakeTaggedEffect(tag, deviceGuid) is { } stopped) StopAndClear([stopped]);
            }
            else if (effectsEnabled && existing == null)
            {
                // Effects just turned ON for this device — build + register a
                // fresh group. Inherits the global animation phase from the
                // shared MoveGradientDecorator (if any).
                buildIfEnabled?.Invoke();
            }
        }

        private static EffectLedGroup TakeTaggedEffect(string tag, Guid deviceGuid)
        {
            EffectLedGroup group;
            lock (_taggedEffectsLock)
            {
                if (!_taggedEffectsByDevice.TryGetValue(tag, out var byDevice) || !byDevice.Remove(deviceGuid, out group)) return null;
                if (_taggedEffects.TryGetValue(tag, out var groups)) groups.Remove(group);
            }
            lock (_runningEffectsLock) _runningEffects.Remove(group);
            return group;
        }

        // Builds the startup-rainbow ledgroup for a single device. Mirrors
        // the per-device branch of RunStartupEffects so a hot-toggle of
        // EffectLayer can attach just this device without rebuilding others.
        private static void BuildStartupEffectForDevice(IRGBDevice device, Guid deviceGuid)
        {
            if (!_effects.effect_startupanimation) return;

            var move = GradientMotion.PerSecond(surface, 100);
            var gradient = new RainbowGradient();
            var ledgroup = new EffectLedGroup(surface, device.Leds);
            ledgroup.ZIndex = EffectZIndex.StartupAnimation;
            gradient.AddDecorator(move);

            if (device.DeviceInfo.DeviceType == RGBDeviceType.Keyboard)
                ledgroup.Brush = GradientBrush.Conical(gradient);
            else
                ledgroup.Brush = GradientBrush.Linear(gradient);

            RegisterTaggedEffect("startup", deviceGuid, ledgroup);
        }

        // Builds the title-screen starfield ledgroup for a single device.
        // Defers to GameController for the construction details since the
        // colour palette + decorator config live there.
        private static void BuildTitleEffectForDevice(IRGBDevice device, Guid deviceGuid)
            => GameController.BuildTitleEffectForDeviceInternal(device, deviceGuid);

        public static void RunStartupEffects()
        {
            // Re-evaluate the surface tick rate. ApplyUpdateRate reads the
            // live connection state, so this is a no-op when the game is
            // already attached (device re-enable / hot-plug mid-game) and
            // only idles when genuinely disconnected with the setting on.
            ApplyUpdateRate();
            Control.Update();

            if (!_effects.effect_startupanimation) return;

            // Idempotent: clear any prior startup groups so a re-call (e.g.
            // user toggles startup off then on while game still
            // disconnected) doesn't stack duplicates.
            StopTaggedEffects("startup");

            var devices = surface.Devices;

            var move = GradientMotion.PerSecond(surface, 100);

            foreach (var device in devices)
            {
                // Per-device "all effects off" gate from the EffectLayer
                // checkbox on the Mappings tab. If the user has unticked
                // effects for this device, skip its startup-animation
                // ledgroup so the rainbow doesn't paint there.
                var deviceGuid = GetDeviceGuid(device);
                if (deviceGuid != Guid.Empty
                    && !MappingLayers.IsDeviceEffectsEnabled(deviceGuid))
                    continue;

                var gradient = new RainbowGradient();
                var ledgroup = new EffectLedGroup(surface, device.Leds);

                ledgroup.ZIndex = EffectZIndex.StartupAnimation;
                gradient.AddDecorator(move);

                if (device.DeviceInfo.DeviceType == RGBDeviceType.Keyboard)
                {
                    ledgroup.Brush = GradientBrush.Conical(gradient);
                }
                else
                {
                    ledgroup.Brush = GradientBrush.Linear(gradient);
                }


                RegisterTaggedEffect("startup", deviceGuid, ledgroup);
            }
        }

        public static void StopEffects(bool gameFirstConnected = false)
        {
            if (gameFirstConnected)
            {
                // Game just attached (gameConnected is already true here),
                // so this restores the configured rate.
                ApplyUpdateRate();
                Control.Update();
            }

            List<EffectLedGroup> snapshot;
            lock (_runningEffectsLock)
            {
                snapshot = new List<EffectLedGroup>(_runningEffects);
                _runningEffects.Clear();
            }

            foreach (var effects in snapshot)
            {
                foreach (var decorator in effects.Decorators)
                {
                    decorator.IsEnabled = false;
                }

                effects.RemoveAllDecorators();
                effects.Detach();
            }

            // Clear all tagged-effect lists too. The groups they pointed at
            // are now detached (above), so any future StopTaggedEffects(tag)
            // would no-op anyway — but keeping the dict in sync prevents
            // stale references piling up across StopEffects() calls.
            lock (_taggedEffectsLock)
            {
                foreach (var groups in _taggedEffects.Values) groups.Clear();
                _taggedEffectsByDevice.Clear();
            }
        }

        // Register an EffectLedGroup as part of a named animation category, so
        // a later StopTaggedEffects(tag) can detach JUST that animation's
        // groups without touching unrelated running effects (raid overlays,
        // weather, etc.). The group is also added to the global
        // _runningEffects list so existing teardown paths still see it.
        public static void RegisterTaggedEffect(string tag, EffectLedGroup group)
            => RegisterTaggedEffect(tag, Guid.Empty, group);

        // Variant that records the source device GUID alongside the group so
        // the per-device EffectLayer toggle can attach/detach a single
        // device's contribution to a tagged animation (startup rainbow, title
        // starfield) without restarting the whole animation across the rig.
        public static void RegisterTaggedEffect(string tag, Guid deviceGuid, EffectLedGroup group)
        {
            if (group == null || string.IsNullOrEmpty(tag)) return;
            lock (_taggedEffectsLock)
            {
                if (!_taggedEffects.TryGetValue(tag, out var groups))
                    _taggedEffects[tag] = groups = new List<EffectLedGroup>();
                groups.Add(group);

                if (deviceGuid != Guid.Empty)
                {
                    if (!_taggedEffectsByDevice.TryGetValue(tag, out var byDevice))
                        _taggedEffectsByDevice[tag] = byDevice = new Dictionary<Guid, EffectLedGroup>();
                    byDevice[deviceGuid] = group;
                }
            }
            lock (_runningEffectsLock)
                _runningEffects.Add(group);
        }

        // Tear down ONLY the groups registered under `tag` — used when the
        // user disables Startup Animation / Title Screen via the Effects
        // tab and we need to stop the effects mid-cycle without
        // killing other running effects on the surface.
        //
        // The lights go black. A light keeps its last colour otherwise, which
        // looks like a frozen animation until something else paints it.

        // Returns true if at least one ledgroup is currently registered under
        // the given tag. Cheap to call from the DevicesChanged hot path —
        // single dict lookup under the same lock the writers use.
        public static bool HasActiveTaggedEffect(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return false;
            lock (_taggedEffectsLock)
            {
                return _taggedEffects.TryGetValue(tag, out var groups) && groups.Count > 0;
            }
        }

        public static void StopTaggedEffects(string tag)
        {
            List<EffectLedGroup> snapshot;
            lock (_taggedEffectsLock)
            {
                if (!_taggedEffects.TryGetValue(tag, out var groups) || groups.Count == 0) return;
                snapshot = new List<EffectLedGroup>(groups);
                groups.Clear();
                if (_taggedEffectsByDevice.TryGetValue(tag, out var byDevice))
                    byDevice.Clear();
            }

            lock (_runningEffectsLock)
            {
                foreach (var g in snapshot)
                    _runningEffects.Remove(g);
            }

            StopAndClear(snapshot);
        }

        // Some decorators run with the surface and would go on without their group.
        private static void Stop(EffectLedGroup group)
        {
            foreach (var decorator in group.Decorators) decorator.IsEnabled = false;
            group.RemoveAllDecorators();
            group.Detach();
        }

        // Painting between frames is not enough: a frame that is being drawn
        // can still put the effect back. Layers draw after Updating, so the
        // ones on the same lights stay visible.
        private static void StopAndClear(IReadOnlyList<EffectLedGroup> groups)
        {
            foreach (var group in groups) Stop(group);

            if (surface == null) return;

            surface.Updating += PaintBlack;
            try { surface.Update(); }
            catch (Exception ex) { Debug.WriteLine(ex); }
            finally { surface.Updating -= PaintBlack; }

            void PaintBlack(object sender, SurfaceUpdateEventArgs e)
            {
                foreach (var led in groups.SelectMany(group => group.Leds)) led.Color = Rgb.Of(0, 0, 0);
            }
        }

        /// <summary>Whether an effect has taken the place of this device's background.</summary>
        public static bool IsBaseLayerEffectRunning(Guid deviceGuid) => _baseLayerEffects.ContainsKey(deviceGuid);

        public static void SetBaseLayerEffect(Guid deviceGuid, bool running)
        {
            if (running) _baseLayerEffects[deviceGuid] = true;
            else _baseLayerEffects.TryRemove(deviceGuid, out _);
        }

        // Registration API for the effect processors (ReactiveWeather,
        // RaidEffect, CutsceneAnimation), which run on the game-loop thread.
        // Every mutation of _runningEffects goes through _runningEffectsLock
        // here - handing out the live list let those processors race the
        // locked Clear() in StopEffects on the UI and thread-pool
        // sides, which can corrupt List<T> internals.
        public static void AddRunningEffect(EffectLedGroup group)
        {
            if (group == null) return;
            lock (_runningEffectsLock)
            {
                if (!_runningEffects.Contains(group))
                    _runningEffects.Add(group);
            }
        }

        public static void RemoveRunningEffect(EffectLedGroup group)
        {
            if (group == null) return;
            lock (_runningEffectsLock)
                _runningEffects.Remove(group);
        }

        public static RGBSurface GetLiveSurfaces()
        {
            return surface;
        }

        public static Dictionary<Guid, IRGBDevice> GetLiveDevices()
        {
            lock (_devicesLock)
                return new Dictionary<Guid, IRGBDevice>(_devices);
        }

        public static IRGBDevice GetLiveDevice(Guid deviceGuid)
        {
            lock (_devicesLock)
                return _devices.GetValueOrDefault(deviceGuid);
        }

        public static Dictionary<IRGBDevice, bool> GetActiveDevices()
        {
            lock (_activeDevicesLock)
                return new Dictionary<IRGBDevice, bool>(_activeDevices);
        }

        public static System.Collections.Concurrent.ConcurrentDictionary<int, EffectLedGroup[]> GetLiveLayerGroups()
        {
            return _layergroups;
        }

        // Appends a group to a layer's live-group registration without
        // displacing groups other processors registered under the same id.
        // The effect-layer processors each own one group per layerID, and
        // the requestUpdate / type-switch cleanup in GameController detaches
        // all of them through this one registry entry.
        public static void RegisterLiveLayerGroup(int layerID, EffectLedGroup group)
        {
            if (group == null) return;
            _layergroups.AddOrUpdate(layerID,
                _ => new[] { group },
                (_, existing) =>
                {
                    if (Array.IndexOf(existing, group) >= 0) return existing;
                    var next = new EffectLedGroup[existing.Length + 1];
                    existing.CopyTo(next, 0);
                    next[existing.Length] = group;
                    return next;
                });
        }

        public static void UnregisterLiveLayerGroup(int layerID, EffectLedGroup group)
        {
            while (_layergroups.TryGetValue(layerID, out var existing) && Array.IndexOf(existing, group) >= 0)
                if (_layergroups.TryUpdate(layerID, Array.FindAll(existing, g => g != group), existing)) return;
        }

        public static void RemoveLayerGroup(int targetId)
        {
            // Remove before detaching so the timer-thread readers never see a
            // half-detached group set.
            if (_layergroups.TryRemove(targetId, out var removedGroups))
            {
                foreach (var layer in removedGroups)
                {
                    layer.RemoveAllDecorators();
                    layer.Detach();

                    lock (_runningEffectsLock)
                        _runningEffects.Remove(layer);
                }
            }
        }

        public static void ResetLayerGroups()
        {
            foreach (var layergroup in _layergroups)
            {
                foreach (var layer in layergroup.Value)
                {
                    layer.RemoveAllDecorators();
                    layer.Detach();
                }
            }

            foreach (var mapping in MappingLayers.GetLayers())
            {
                mapping.Value.requestUpdate = true;
            }

            lock (_runningEffectsLock)
                _runningEffects.Clear();
            _layergroups.Clear();
        }

        // Avalonia MappingViewModel registers here when preview is active.
        // Fired on every RGB surface update tick (background thread) —
        // the callback must marshal to the UI thread itself.
        private static Action _avaloniaPreviewCallback;

        public static void SetAvaloniaPreviewCallback(Action callback)
            => _avaloniaPreviewCallback = callback;

        public static void ClearAvaloniaPreviewCallback()
            => _avaloniaPreviewCallback = null;

        private static void Surface_Updating(object sender, SurfaceUpdateEventArgs args)
        {
            if (!_loaded) return;

            if (MappingLayers.IsPreview())
            {
                _avaloniaPreviewCallback?.Invoke();
            }
        }
    }
}
