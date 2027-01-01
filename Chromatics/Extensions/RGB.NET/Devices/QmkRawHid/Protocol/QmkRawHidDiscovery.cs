using Chromatics.Core;
using Chromatics.Enums;
using HidSharp;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Extensions.RGB.NET.Devices.QmkRawHid.Protocol
{
    /// <summary>
    /// Finds keyboards with the QMK Raw HID interface and asks each one which
    /// protocol it speaks.
    /// </summary>
    internal static class QmkRawHidDiscovery
    {
        public enum ProtocolSupport
        {
            None,
            ViaOnly,
            OpenRgbQmk,
        }

        public sealed record Candidate(HidDevice Hid, ProtocolSupport Protocol, int LedCount, byte MatrixColumns, byte MatrixRows,
            string FirmwareDeviceName, int InputReportByteLength, int OutputReportByteLength);

        /// <param name="wanted">Which devices to ask. Asking opens a keyboard for a moment, so leave out the ones in use.</param>
        /// <param name="isQuiet">For searches that repeat. Leaves out what the first one already said.</param>
        /// <param name="onSilent">Called for each keyboard that could not be opened or did not answer.</param>
        public static IReadOnlyList<Candidate> Discover(UsbBus bus, Func<HidDevice, bool> wanted = null, bool isQuiet = false, Action onSilent = null)
        {
            IReadOnlyList<HidDevice> all;
            try { all = bus.List(); }
            catch (Exception ex)
            {
                if (!isQuiet) Logger.WriteConsole(LoggerTypes.Devices, $"[QMK] HID enumeration failed: {ex.Message}", forwardToSentry: false);
                return [];
            }

            var results = new List<Candidate>();
            foreach (var hid in all)
            {
                if (wanted != null && !wanted(hid)) continue;
                if (!bus.TryReadCapabilities(hid, out var caps)) continue;
                if (caps.UsagePage != QmkRawHidConstants.RawHidUsagePage || caps.Usage != QmkRawHidConstants.RawHidUsage) continue;

                var name = $"{UsbBus.ReadName(hid.GetProductName)} ({hid.VendorID:X4}:{hid.ProductID:X4}, reports of {caps.InputReportByteLength} and {caps.OutputReportByteLength} bytes)";
                var found = Ask(hid, caps.InputReportByteLength, caps.OutputReportByteLength, out var problem, out var isOpen);
                if (found != null)
                {
                    Logger.WriteVerbose($"[QMK] {name}: {found.Protocol}, {found.LedCount} LEDs.");
                    results.Add(found);
                    continue;
                }

                onSilent?.Invoke();
                if (!isQuiet && isOpen)
                    Logger.WriteConsole(LoggerTypes.Devices,
                        $"[QMK] {name} did not answer as VIA or OpenRGB-QMK: {problem} " +
                        "If you build the firmware yourself, its RAW_EPSIZE has to be the same everywhere. Add OPT_DEFS += -DRAW_EPSIZE=64 to rules.mk.",
                        forwardToSentry: false);
                else if (!isQuiet)
                    Logger.WriteConsole(LoggerTypes.Devices, $"[QMK] {name} could not be opened. {problem}", forwardToSentry: false);
            }

            return [.. results.OrderBy(c => c.Hid.VendorID).ThenBy(c => c.Hid.ProductID)];
        }

        // Both protocols use command 1 for their version. Only OpenRGB-QMK ends
        // the answer with an end mark.
        private static Candidate Ask(HidDevice hid, int inputLength, int outputLength, out string problem, out bool isOpen)
        {
            problem = null;
            isOpen = false;
            try
            {
                if (inputLength <= 1 || outputLength <= 1)
                {
                    problem = "Its report sizes cannot be used.";
                    return null;
                }
                if (!hid.TryOpen(out HidStream stream))
                {
                    problem = "Another app such as VIA, Vial or OpenRGB may be using it.";
                    return null;
                }

                isOpen = true;
                using (stream)
                {
                    var link = new QmkRawHidLink(stream, inputLength, outputLength);
                    var version = link.Ask(1, OpenRgbQmkProtocol.BuildGetProtocolVersion);
                    if (version[^1] != OpenRgbQmkProtocol.Response_EndOfMessage || OpenRgbQmkProtocol.TryParseProtocolVersion(version) == 0)
                    {
                        if (ViaProtocol.TryParseProtocolVersion(version) > 0)
                            return new Candidate(hid, ProtocolSupport.ViaOnly, 1, 0, 0, "", inputLength, outputLength);
                        problem = "Its version is missing.";
                        return null;
                    }

                    // Without the LED count the keys would get other ids and lose
                    // their layers, so a keyboard that does not say is asked again later.
                    var info = link.Ask(1, OpenRgbQmkProtocol.BuildGetDeviceInfo);
                    OpenRgbQmkProtocol.TryParseDeviceInfo(info, out var ledCount, out var matrixSize, out var product, out _);

                    // The firmware only gives columns times rows.
                    var columns = (byte)Math.Round(Math.Sqrt(matrixSize));
                    var rows = columns == 0 ? (byte)0 : (byte)((matrixSize + columns - 1) / columns);
                    return new Candidate(hid, ProtocolSupport.OpenRgbQmk, ledCount, columns, rows, product, inputLength, outputLength);
                }
            }
            catch (Exception ex)
            {
                problem = ex.Message;
                return null;
            }
        }
    }
}
