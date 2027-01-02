using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.EVision.Protocol;
using HidSharp;
using System;
using System.Collections.Generic;
using System.Threading;

namespace Chromatics.Extensions.RGB.NET.Devices.EVision
{
    // Keyboards on the Sonix VS11K28A chip, sold by Glorious, Redragon, Tecware,
    // Womier and others. Every frame is written to the keyboard's flash memory,
    // which Settings explains in EVisionFlashHintDialog before the first use.
    public class EVisionRGBDeviceProvider(UsbBus bus = null) : UsbDeviceProvider<EVisionDevice>("EVision", bus)
    {
#pragma warning disable CS1998 // the base class searches asynchronously, USB does not need to
        protected override async IAsyncEnumerable<EVisionDevice> OpenNewUsbDevicesAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
#pragma warning restore CS1998
        {
            var candidates = EVisionDiscovery.Discover(Bus, TryUnreadableAgain);
            if (candidates.Count == 0 && IsFirstSearch)
                Core.Logger.WriteConsole(LoggerTypes.Devices,
                    "[EVision] No EVision-firmware keyboards detected on the USB bus. " +
                    "Plug the keyboard in directly (not through a hub that strips vendor-defined HID interfaces) " +
                    "and close any other lighting app holding the HID interface exclusively (OpenRGB, the vendor utility).",
                    forwardToSentry: false);

            foreach (var (hid, model) in candidates)
                if (!IsOpen(hid.DevicePath) && Open(hid, model) is { } device) yield return device;
        }

        private EVisionDevice Open(HidDevice hid, EVisionKeyboardModel model)
        {
            var name = model.DisplayName(hid.VendorID, hid.ProductID);
            HidStream stream = null;
            try
            {
                if (!hid.TryOpen(out stream))
                {
                    TryAgainLater();
                    if (IsFirstSearch)
                        Core.Logger.WriteConsole(LoggerTypes.Devices,
                            $"[EVision] Could not open {name} ({hid.VendorID:X4}:{hid.ProductID:X4}). " +
                            "Another app may be holding the HID interface (OpenRGB, the vendor utility).",
                            forwardToSentry: false);
                    return null;
                }

                // Each frame waits for nine answers, and the keyboard is slow
                // to give the first one while it prepares its flash.
                stream.ReadTimeout = 500;
                stream.WriteTimeout = 500;

                var def = new EVisionClientDefinition(hid.VendorID, hid.ProductID, model, UsbBus.ReadName(hid.GetManufacturer),
                    UsbBus.ReadName(hid.GetProductName), hid.DevicePath);

                var loop = GetUpdateLoop();
                loop.MinUpdateInterval = TimeSpan.FromSeconds(1.0 / UpdateRateHz());

                var device = new EVisionDevice(MakeId(def.VendorId, def.ProductId, def.Product), new EVisionDeviceInfo(def), new EVisionUpdateQueue(loop, def, stream), def, stream);
                PauseIfDisabled(device);
                Core.Logger.WriteVerbose($"[EVision] Opened {name} ({hid.VendorID:X4}:{hid.ProductID:X4}).");
                return device;
            }
            catch (Exception ex)
            {
                stream?.Dispose();
                ReportFailure($"Failed to set up {name}", ex);
                return null;
            }
        }

        // Ten a second keeps movement smooth and wears the flash a third as much
        // as 30 would. Changed by a setting without a control in the app.
        private static double UpdateRateHz()
        {
            var hz = AppSettings.GetSettings()?.eVisionUpdateRateHz ?? 10.0;
            return double.IsNaN(hz) || hz <= 0 ? 10.0 : Math.Clamp(hz, 1.0, 30.0);
        }
    }
}
