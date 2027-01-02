#nullable enable annotations

using Chromatics.Core;
using Chromatics.Enums;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices.DynamicLighting
{
    /// <param name="windows">Where the devices come from. This PC if left out.</param>
    /// <param name="findOwner">The name of the Chromatics provider that already paints the device with this USB vendor and product id, or null.</param>
    public class DynamicLightingRGBDeviceProvider(WindowsLamps? windows = null, Func<int, int, string?>? findOwner = null)
        : OwnDeviceProvider<DynamicLightingDevice>("DynamicLighting", CreateOptions(windows ??= new WindowsLamps()))
    {
        private readonly WindowsLamps _windows = windows!;
        private readonly Func<int, int, string?> _findOwner = findOwner ?? FindOwner;
        private readonly LostControlNotice _notice = new(TimeProvider.System);

        // So that searches do not have to open a device to know whose it is.
        private readonly Dictionary<string, (int Vendor, int Product)> _usbIds = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _withoutLamps = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _skipped = new(StringComparer.OrdinalIgnoreCase);
        private IReadOnlyList<(string Id, string Name)> _present = [];

        protected override void OnConnecting()
        {
            _windows.Changed += DevicesMayHaveChanged;
            _windows.StartWatching();
        }

        protected override void OnDisconnected()
        {
            _windows.StopWatching();
            _windows.Changed -= DevicesMayHaveChanged;
        }

        protected override async ValueTask<IReadOnlyCollection<string>?> ListPresentAsync(CancellationToken cancellationToken)
        {
            _present = await _windows.ListAsync(cancellationToken).ConfigureAwait(false);

            // Two providers that write to one device make it flicker.
            return [.. _present.Where(d => !_usbIds.TryGetValue(d.Id, out var usb) || _findOwner(usb.Vendor, usb.Product) == null).Select(d => d.Id)];
        }

        protected override async IAsyncEnumerable<DynamicLightingDevice> OpenNewDevicesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var (id, name) in _present)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (OpenDevices.Any(d => string.Equals(d.DevicePath, id, StringComparison.OrdinalIgnoreCase))) continue;
                if (_withoutLamps.Contains(id)) continue;
                if (_usbIds.TryGetValue(id, out var usb) && IsOwned(id, name, usb.Vendor, usb.Product)) continue;

                if (await OpenAsync(id, name).ConfigureAwait(false) is { } device) yield return device;
            }

            if (OpenDevices.Count == 0)
                ReportMissing("No Dynamic Lighting devices detected. Compatible hardware (Razer, Logitech G LIGHTSYNC, ASUS ROG, HyperX, MSI, SteelSeries, HP/Omen) shows up here when its firmware enables the Dynamic Lighting HID profile and Settings -> Personalization -> Dynamic Lighting is turned on in Windows.");
        }

        private async Task<DynamicLightingDevice?> OpenAsync(string path, string name)
        {
            try
            {
                if (await _windows.OpenAsync(path).ConfigureAwait(false) is not { } lamps)
                {
                    TryAgainLater();
                    return null;
                }
                _usbIds[path] = (lamps.VendorId, lamps.ProductId);
                if (lamps.Count <= 0)
                {
                    _withoutLamps.Add(path);
                    return null;
                }
                if (IsOwned(path, name, lamps.VendorId, lamps.ProductId)) return null;

                // Every Dynamic Lighting device on sale takes 30 frames a second.
                // The heartbeat notices when Windows hands the lights back to us.
                var loop = GetUpdateLoop();
                loop.MinUpdateInterval = TimeSpan.FromSeconds(1.0 / 30.0);
                loop.HeartbeatInterval = TimeSpan.FromSeconds(1);

                var def = new DynamicLightingClientDefinition(path, name, lamps);
                var info = new DynamicLightingDeviceInfo(def);

                // Not the Windows id, because that contains the USB port.
                var id = MakeId($"{lamps.VendorId:X4}-{lamps.ProductId:X4} {info.DeviceName}");
                var device = new DynamicLightingDevice(id, info, new DynamicLightingUpdateQueue(loop, def, _notice), def);
                PauseIfDisabled(device);
                return device;
            }
            catch (Exception ex)
            {
                ReportFailure($"Failed to set up '{name}'", ex);
                return null;
            }
        }

        private bool IsOwned(string path, string name, int vendorId, int productId)
        {
            if (_findOwner(vendorId, productId) is not { } owner)
            {
                _skipped.Remove(path);
                return false;
            }

            if (_skipped.Add(path))
                Core.Logger.WriteConsole(LoggerTypes.Devices,
                    $"[DynamicLighting] Skipped '{name}' (VID 0x{vendorId:X4}); the {owner} provider is enabled and owns this device. Settings -> Advanced controls this behaviour.",
                    forwardToSentry: false);
            return true;
        }

        private static RGBDeviceProviderOptions CreateOptions(WindowsLamps windows) =>
            new() { Watch = { Debounce = windows.SettleTime, FallbackPollInterval = windows.RetryInterval } };

        private static string? FindOwner(int vendorId, int productId)
        {
            var settings = AppSettings.GetSettings();
            return settings.dynamicLightingBypassConflictCheck ? null : DynamicLightingVendorOverlap.TryGetOwner(vendorId, productId, settings);
        }
    }
}
