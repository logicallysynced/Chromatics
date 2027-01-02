using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.Alienware.Protocol;
using Chromatics.Helpers;
using HidSharp;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Chromatics.Extensions.RGB.NET.Devices.Alienware
{
    public class AlienwareRGBDeviceProvider(UsbBus bus = null) : UsbDeviceProvider<AlienwareDevice>("Alienware", bus)
    {
        /// <summary>The lighting interfaces the user chose to control.</summary>
        public List<AlienwareClientDefinition> ClientDefinitions { get; } = [];

        private readonly HashSet<string> _openable = new(StringComparer.OrdinalIgnoreCase);

#pragma warning disable CS1998 // the base class searches asynchronously, USB does not need to
        protected override async IAsyncEnumerable<AlienwareDevice> OpenNewUsbDevicesAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
#pragma warning restore CS1998
        {
            if (ClientDefinitions.Count == 0) yield break;

            var hidDevices = ListHidDevices();
            var interfaces = hidDevices.ConvertAll(Describe);
            var matches = AlienwareDeviceMatcher.Match(ClientDefinitions, interfaces);
            var nameCounts = new Dictionary<string, int>();

            for (int i = 0; i < ClientDefinitions.Count; i++)
            {
                var def = ClientDefinitions[i];
                string name = new AlienwareDeviceInfo(def).DeviceName;
                int earlierWithSameName = nameCounts.GetValueOrDefault(name);

                if (matches[i] < 0)
                {
                    // Older builds opened this interface and gave it an id, so
                    // it still counts. Otherwise the real keyboard behind it
                    // changes id and loses its layers.
                    int other = interfaces.FindIndex(x => AlienwareDeviceMatcher.SamePath(def.DevicePath, x.Path));
                    if (other >= 0)
                    {
                        if (CanOpen(hidDevices[other])) nameCounts[name] = earlierWithSameName + 1;
                        if (IsFirstSearch) Core.Logger.WriteVerbose($"[Alienware] Skipped a saved {def.Product} entry that is not a lighting interface.");
                    }
                    else if (IsFirstSearch)
                        Core.Logger.WriteConsole(LoggerTypes.Devices,
                            $"[Alienware] {def.Product}: no AlienFX lighting interface found on this PC right now. Chromatics uses it once it appears.",
                            forwardToSentry: false);
                    continue;
                }

                var hid = hidDevices[matches[i]];
                if (IsOlderAlienFx(hid, def))
                {
                    // Counts for the same reason.
                    nameCounts[name] = earlierWithSameName + 1;
                    ReportMissing($"{def.Product} uses an older version of AlienFX that Chromatics can't control.");
                    continue;
                }
                if (OpenDevices.FirstOrDefault(d => AlienwareDeviceMatcher.SamePath(d.DevicePath, hid.DevicePath)) is { } open)
                {
                    nameCounts[name] = Math.Max(earlierWithSameName, open.DeviceInfo.EarlierWithSameName) + 1;
                    continue;
                }

                // One that was plugged in later must not take the name of one that is already here.
                while (OpenDevices.Any(d => d.DeviceInfo.DeviceName == name && d.DeviceInfo.EarlierWithSameName == earlierWithSameName)) earlierWithSameName++;
                if (Open(hid, def, earlierWithSameName) is not { } device) continue;

                nameCounts[name] = earlierWithSameName + 1;
                yield return device;
            }
        }

        private AlienwareDevice Open(HidDevice hid, AlienwareClientDefinition def, int earlierWithSameName)
        {
            HidStream stream = null;
            IHidControl control = null;
            try
            {
                if (!hid.TryOpen(out stream))
                {
                    TryAgainLater();
                    if (IsFirstSearch) ReportBlocked(def);
                    return null;
                }

                // The hardware takes 30 frames a second. Above that its
                // firmware drops commands without an error.
                var loop = GetUpdateLoop();
                loop.MinUpdateInterval = TimeSpan.FromSeconds(1.0 / 30.0);

                if (def.ApiVersion == AlienwareApiVersion.ZoneV4)
                {
                    control = Bus.OpenControl(hid);
                    if (control == null) Core.Logger.WriteVerbose($"[Alienware] {def.Product}: no access to the control endpoint, so colours go out the other way.");
                }

                var info = new AlienwareDeviceInfo(def, earlierWithSameName);
                var device = new AlienwareDevice(MakeId(def.VendorId, def.ProductId, info.IdentityName), info, new AlienwareUpdateQueue(loop, def, stream, control), def, stream, control, hid.DevicePath);
                PauseIfDisabled(device);
                Core.Logger.WriteVerbose($"[Alienware] Opened {def.Product} ({def.ApiVersion}, {def.LightCount} addressable lights).");
                return device;
            }
            catch (Exception ex)
            {
                control?.Dispose();
                stream?.Dispose();
                ReportFailure($"failed to set up {def.Product}", ex);
                return null;
            }
        }

        private static void ReportBlocked(AlienwareClientDefinition def)
        {
            var device = $"[Alienware] Could not open {def.Product} ({def.VendorId:X4}:{def.ProductId:X4}).";
            Core.Logger.WriteConsole(LoggerTypes.Error, DetectAwccConflict() is { } process
                ? $"{device} Alienware Command Center ({process}) is currently running and holds the AlienFX HID interface exclusively. Quit AWCC from the system tray (right-click the AWCC icon → Exit). Chromatics then picks the device up within a minute."
                : $"{device} Another app may be holding the AlienFX HID interface exclusively. Common culprits: Alienware Command Center (AWCC), AlienFX Tools (T-Troll), and the older AlienFX Editor. Close any of these. Chromatics then picks the device up within a minute.",
                forwardToSentry: false);
        }

        // Returns the friendly process name of a running Alienware Command
        // Center component if one is detected, or null if none are running.
        // AWCC ships as a multi-process suite - the main UI is `AWCC.exe`,
        // the background lighting service is `AlienFXService.exe` /
        // `LightingService.exe` depending on AWCC version, and the
        // legacy editor is `AlienFXEditor.exe`. Any of these holding the
        // HID interface is enough to lock us out.
        private static readonly string[] _awccProcessNames =
        {
            "AWCC",
            "AlienFXService",
            "LightingService",
            "AlienFXEditor",
            "AlienFusionUpdate",
            "AlienwareCommandCenter",
        };

        private static string DetectAwccConflict()
        {
            try
            {
                foreach (var name in _awccProcessNames)
                {
                    var procs = System.Diagnostics.Process.GetProcessesByName(name);
                    if (procs.Length == 0) continue;
                    foreach (var p in procs) try { p.Dispose(); } catch { /* ignore */ }
                    return $"{name}.exe";
                }
            }
            catch { /* process enumeration is best-effort */ }
            return null;
        }

        private List<HidDevice> ListHidDevices()
        {
            try { return [.. Bus.List()]; }
            catch { return []; }
        }

        private bool IsOlderAlienFx(HidDevice hid, AlienwareClientDefinition def) =>
            def.ApiVersion == AlienwareApiVersion.ZoneV4
            && Bus.TryReadCapabilities(hid, out var caps)
            && AlienwareInterfaceCheck.IsOlderAlienFx(caps.OutputReportByteLength);

        private AlienwareDeviceMatcher.HidInterface Describe(HidDevice hid)
        {
            try
            {
                return new(hid.VendorID, hid.ProductID, hid.DevicePath, AlienwareDiscovery.IsLightingInterface(Bus, hid, TryUnreadableAgain));
            }
            catch { return default; }
        }

        // Opening an interface can disturb the app that uses it, so a success is
        // remembered. One that is blocked now can open later, and then it counts.
        private bool CanOpen(HidDevice hid)
        {
            if (_openable.Contains(hid.DevicePath)) return true;
            try
            {
                if (!hid.TryOpen(out HidStream stream)) return false;
                stream.Dispose();
                return _openable.Add(hid.DevicePath);
            }
            catch { return false; }
        }
    }
}
