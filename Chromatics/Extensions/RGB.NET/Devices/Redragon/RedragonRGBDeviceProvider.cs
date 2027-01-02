using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.Redragon.Protocol;
using HidSharp;
using System;
using System.Collections.Generic;
using System.Threading;

namespace Chromatics.Extensions.RGB.NET.Devices.Redragon
{
    // Redragon mice that share one HID protocol, the one OpenRGB documented.
    public class RedragonRGBDeviceProvider(UsbBus bus = null) : UsbDeviceProvider<RedragonDevice>("Redragon", bus)
    {
#pragma warning disable CS1998 // the base class searches asynchronously, USB does not need to
        protected override async IAsyncEnumerable<RedragonDevice> OpenNewUsbDevicesAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
#pragma warning restore CS1998
        {
            var candidates = RedragonDiscovery.Discover(Bus, TryUnreadableAgain);
            if (candidates.Count == 0 && IsFirstSearch)
                Core.Logger.WriteConsole(LoggerTypes.Devices,
                    "[Redragon] No Redragon mice detected on the USB bus. " +
                    "Make sure your mouse is plugged in directly (not through a hub that strips vendor-defined HID interfaces) " +
                    "and that no other lighting app (OpenRGB, Razer Synapse, the Redragon utility) is holding the HID interface exclusively.",
                    forwardToSentry: false);

            foreach (var (hid, model) in candidates)
                if (!IsOpen(hid.DevicePath) && Open(hid, model) is { } device) yield return device;
        }

        private RedragonDevice Open(HidDevice hid, RedragonMouseModel model)
        {
            var name = model.DisplayName(hid.ProductID);
            HidStream stream = null;
            try
            {
                if (!hid.TryOpen(out stream))
                {
                    TryAgainLater();
                    if (IsFirstSearch)
                        Core.Logger.WriteConsole(LoggerTypes.Devices,
                            $"[Redragon] Could not open {name} ({hid.VendorID:X4}:{hid.ProductID:X4}). " +
                            "Another app may be holding the HID interface exclusively (OpenRGB, Redragon's own utility).",
                            forwardToSentry: false);
                    return null;
                }

                var def = new RedragonClientDefinition(hid.VendorID, hid.ProductID, model, UsbBus.ReadName(hid.GetManufacturer),
                    UsbBus.ReadName(hid.GetProductName), hid.DevicePath);

                var loop = GetUpdateLoop();
                loop.MinUpdateInterval = TimeSpan.FromSeconds(1.0 / UpdateRateHz());

                var device = new RedragonDevice(MakeId(def.VendorId, def.ProductId, def.Product), new RedragonDeviceInfo(def), new RedragonUpdateQueue(loop, def, stream), def, stream);
                PauseIfDisabled(device);
                Core.Logger.WriteVerbose($"[Redragon] Opened {name} ({hid.VendorID:X4}:{hid.ProductID:X4}).");
                return device;
            }
            catch (Exception ex)
            {
                stream?.Dispose();
                ReportFailure($"Failed to set up {name}", ex);
                return null;
            }
        }

        // The mouse dims for a moment on every frame, which shows as flicker at
        // 30 a second. Changed by a setting without a control in the app.
        private static double UpdateRateHz()
        {
            var hz = AppSettings.GetSettings()?.redragonUpdateRateHz ?? 15.0;
            return double.IsNaN(hz) || hz <= 0 ? 15.0 : Math.Clamp(hz, 1.0, 30.0);
        }
    }
}
