#nullable enable annotations

using Chromatics.Core;
using Chromatics.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Enumeration;
using Windows.Devices.Lights;

namespace Chromatics.Extensions.RGB.NET.Devices.DynamicLighting
{
    public class DynamicLightingRGBDeviceProvider() : OwnDeviceProvider<DynamicLightingDevice>("DynamicLighting")
    {
        private readonly HashSet<string> _skipped = new(StringComparer.OrdinalIgnoreCase);
        private readonly LostControlNotice _notice = new(TimeProvider.System);
        private IReadOnlyList<DeviceInformation> _present = [];
        private DeviceWatcher? _windowsWatcher;
        private bool _hasReportedNone;

        protected override void OnConnecting()
        {
            _skipped.Clear();
            _hasReportedNone = false;
            try
            {
                _windowsWatcher = DeviceInformation.CreateWatcher(LampArray.GetDeviceSelector());
                _windowsWatcher.Added += OnDeviceAdded;
                _windowsWatcher.Removed += OnDeviceRemoved;
                _windowsWatcher.Start();
            }
            catch (Exception ex)
            {
                Core.Logger.WriteConsole(LoggerTypes.Error, $"[DynamicLighting] Windows does not report new devices: {ex.Message}");
            }
        }

        protected override void OnDisconnected()
        {
            if (_windowsWatcher is not { } watcher) return;

            _windowsWatcher = null;
            watcher.Added -= OnDeviceAdded;
            watcher.Removed -= OnDeviceRemoved;
            try { watcher.Stop(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[DynamicLighting] watcher stop failed: {ex.Message}"); }
        }

        private void OnDeviceAdded(DeviceWatcher sender, DeviceInformation device) => DevicesMayHaveChanged();

        private void OnDeviceRemoved(DeviceWatcher sender, DeviceInformationUpdate device) => DevicesMayHaveChanged();

        protected override async ValueTask<IReadOnlyCollection<string>?> ListPresentAsync(CancellationToken cancellationToken)
        {
            _present = [.. await DeviceInformation.FindAllAsync(LampArray.GetDeviceSelector()).AsTask(cancellationToken).ConfigureAwait(false)];
            var paths = _present.Select(d => d.Id).ToList();

            // One that left and came back gets another chance.
            _skipped.IntersectWith(paths);
            return paths;
        }

        protected override async IAsyncEnumerable<DynamicLightingDevice> OpenNewDevicesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var info in _present)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_skipped.Contains(info.Id) || OpenDevices.Any(d => string.Equals(d.DevicePath, info.Id, StringComparison.OrdinalIgnoreCase))) continue;

                if (await OpenAsync(info).ConfigureAwait(false) is { } device) yield return device;
                else _skipped.Add(info.Id);
            }

            if (OpenDevices.Count == 0 && !_hasReportedNone)
                Core.Logger.WriteConsole(LoggerTypes.Devices,
                    "[DynamicLighting] No Dynamic Lighting devices detected. Compatible hardware (Razer, Logitech G LIGHTSYNC, ASUS ROG, HyperX, MSI, SteelSeries, HP/Omen) shows up here when its firmware enables the Dynamic Lighting HID profile and Settings -> Personalization -> Dynamic Lighting is turned on in Windows.",
                    forwardToSentry: false);
            _hasReportedNone = true;
        }

        private async Task<DynamicLightingDevice?> OpenAsync(DeviceInformation info)
        {
            try
            {
                var lampArray = await LampArray.FromIdAsync(info.Id).AsTask().ConfigureAwait(false);
                if (lampArray == null || lampArray.LampCount <= 0) return null;

                // Two providers that write to one device make it flicker.
                var settings = AppSettings.GetSettings();
                if (!settings.dynamicLightingBypassConflictCheck && DynamicLightingVendorOverlap.TryGetEnabledVendorOwner(lampArray.HardwareVendorId, settings) is { } vendor)
                {
                    Core.Logger.WriteConsole(LoggerTypes.Devices,
                        $"[DynamicLighting] Skipped '{info.Name}' (VID 0x{lampArray.HardwareVendorId:X4}); the {vendor} provider is enabled and owns this device. Settings -> Advanced controls this behaviour.",
                        forwardToSentry: false);
                    return null;
                }

                // Every Dynamic Lighting device on sale takes 30 frames a second.
                // The heartbeat notices when Windows hands the lights back to us.
                var loop = GetUpdateLoop();
                loop.MinUpdateInterval = TimeSpan.FromSeconds(1.0 / 30.0);
                loop.HeartbeatInterval = TimeSpan.FromSeconds(1);

                var def = new DynamicLightingClientDefinition(info.Id, info.Name, lampArray);
                var deviceInfo = new DynamicLightingDeviceInfo(def);

                // Not the Windows id, because that contains the USB port.
                var id = MakeId($"{lampArray.HardwareVendorId:X4}-{lampArray.HardwareProductId:X4} {deviceInfo.DeviceName}");
                var device = new DynamicLightingDevice(id, deviceInfo, new DynamicLightingUpdateQueue(loop, def, _notice), def);
                PauseIfDisabled(device);
                return device;
            }
            catch (Exception ex)
            {
                Core.Logger.WriteConsole(LoggerTypes.Error, $"[DynamicLighting] Failed to set up '{info.Name}': {ex.Message}", forwardToSentry: false);
                return null;
            }
        }
    }
}
