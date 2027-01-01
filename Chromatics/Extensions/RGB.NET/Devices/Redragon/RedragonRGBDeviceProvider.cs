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
    public class RedragonRGBDeviceProvider() : UsbDeviceProvider<RedragonDevice>("Redragon")
    {
#pragma warning disable CS1998 // the base class searches asynchronously, USB does not need to
        protected override async IAsyncEnumerable<RedragonDevice> OpenNewUsbDevicesAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
#pragma warning restore CS1998
        {
            var candidates = RedragonDiscovery.Discover();
            if (candidates.Count == 0 && IsFirstSearch)
                Core.Logger.WriteConsole(LoggerTypes.Devices,
                    "[Redragon] No Redragon mice detected on the USB bus. " +
                    "Make sure your mouse is plugged in directly (not through a hub that strips vendor-defined HID interfaces) " +
                    "and that no other lighting app (OpenRGB, Razer Synapse, the Redragon utility) is holding the HID interface exclusively.",
                    forwardToSentry: false);

            foreach (var candidate in candidates)
                if (!IsOpen(candidate.Hid.DevicePath) && Open(candidate) is { } device) yield return device;
        }

        private RedragonDevice Open(RedragonDiscovery.Candidate c)
        {
            var name = c.Model.DisplayName(c.Hid.ProductID);
            try
            {
                if (!c.Hid.TryOpen(out HidStream stream))
                {
                    if (IsFirstSearch)
                        Core.Logger.WriteConsole(LoggerTypes.Devices,
                            $"[Redragon] Could not open {name} ({c.Hid.VendorID:X4}:{c.Hid.ProductID:X4}). " +
                            "Another app may be holding the HID interface exclusively (OpenRGB, Redragon's own utility).",
                            forwardToSentry: false);
                    return null;
                }

                var def = new RedragonClientDefinition(c.Hid.VendorID, c.Hid.ProductID, c.Model, c.Manufacturer,
                    string.IsNullOrEmpty(c.Product) ? name : c.Product, c.Hid.DevicePath);

                var loop = GetUpdateLoop();
                loop.MinUpdateInterval = TimeSpan.FromSeconds(1.0 / UpdateRateHz());

                var device = new RedragonDevice(MakeId(def.VendorId, def.ProductId, def.Product), new RedragonDeviceInfo(def), new RedragonUpdateQueue(loop, def, stream), def, stream);
                PauseIfDisabled(device);
                return device;
            }
            catch (Exception ex)
            {
                Core.Logger.WriteConsole(LoggerTypes.Error, $"[Redragon] Failed to set up {name}: {ex.Message}", forwardToSentry: false);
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
