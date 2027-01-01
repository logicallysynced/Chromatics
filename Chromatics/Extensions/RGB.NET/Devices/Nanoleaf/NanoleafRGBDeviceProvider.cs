using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.Nanoleaf.Protocol;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices.Nanoleaf
{
    public class NanoleafRGBDeviceProvider() : OwnDeviceProvider<NanoleafDevice>("Nanoleaf")
    {
        /// <summary>Frames a second for every controller, from the hidden nanoleafUpdateRateHz setting.</summary>
        public double UpdateRateHz { get; init; } = 20.0;

        /// <summary>The controllers the user paired.</summary>
        public List<NanoleafClientDefinition> ClientDefinitions { get; } = [];

        protected override TimeSpan RestorePacing => TimeSpan.FromMilliseconds(200);

        // One without a token has to be paired again first.
        protected override bool IsAnyMissing => ClientDefinitions.Exists(d => d.Endpoint != null && !string.IsNullOrEmpty(d.AuthToken) && !IsKeyOpen(d.Id));

        protected override async IAsyncEnumerable<NanoleafDevice> OpenNewDevicesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            var hasNewPanels = false;
            foreach (var def in ClientDefinitions)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (IsKeyOpen(def.Id)) continue;

                var known = def.PanelOrder;
                var device = await OpenAsync(def).ConfigureAwait(false);
                hasNewPanels |= !ReferenceEquals(known, def.PanelOrder);
                if (device != null) yield return device;
            }

            if (hasNewPanels) PersistPanelOrders();
        }

        private async Task<NanoleafDevice> OpenAsync(NanoleafClientDefinition def)
        {
            if (def.Endpoint == null || string.IsNullOrEmpty(def.AuthToken))
            {
                ReportMissing($"{def.Label} is not paired. Pair it again from Settings.");
                return null;
            }

            try
            {
                var rest = new NanoleafRestClient(def.Endpoint.Address.ToString(), def.Endpoint.Port, def.AuthToken);
                var state = await rest.GetStateAsync().ConfigureAwait(false);
                if (state == null)
                {
                    ReportMissing($"{def.Label} does not answer. Chromatics keeps looking for it.");
                    return null;
                }

                // Known panels keep their slot, even while they are off the
                // wall, so their layers survive a change to it. New ones go last.
                var livePanels = state.Panels.OrderBy(p => p.PanelId).ToList();
                var liveIds = new HashSet<int>(livePanels.Select(p => p.PanelId));
                bool hadStoredOrder = def.PanelOrder is { Count: > 0 };
                var (slots, addedIds, missingIds) = NanoleafPanelSlots.Resolve(def.PanelOrder, liveIds);

                if (hadStoredOrder && (addedIds.Count > 0 || missingIds.Count > 0))
                    Core.Logger.WriteConsole(LoggerTypes.Devices,
                        $"[Nanoleaf] {def.Label}: panel layout changed since last session ({addedIds.Count} added, {missingIds.Count} missing). " +
                        "Existing panels keep their layer assignments; assign any new panels from the Mappings tab.");

                if (!hadStoredOrder || addedIds.Count > 0) def.PanelOrder = [.. slots];
                def.PanelCount = liveIds.Count;
                if (!string.IsNullOrEmpty(state.Model)) def.Model = state.Model;
                if (!string.IsNullOrEmpty(state.FirmwareVersion)) def.Firmware = state.FirmwareVersion;

                var loop = GetUpdateLoop();
                loop.MinUpdateInterval = TimeSpan.FromSeconds(1.0 / Math.Clamp(UpdateRateHz, 1.0, 60.0));
                loop.HeartbeatInterval = TimeSpan.FromSeconds(1);

                var queue = new NanoleafUpdateQueue(loop, def, slots, liveIds);
                var device = new NanoleafDevice(MakeId(def.Id), new NanoleafDeviceInfo(def), queue, livePanels, slots);
                var disabled = PauseIfDisabled(device);
                await device.CaptureAndStartAsync(turnOnIfOff: !disabled).ConfigureAwait(false);
                return device;
            }
            catch (Exception ex)
            {
                ReportFailure($"failed to set up {def.Label}", ex);
                return null;
            }
        }

        // Write resolved slot tables back to settings so the next launch
        // starts from the same panelId-to-LedId map. Matched by controller
        // Id; best-effort - a failed save just means re-resolving next time.
        private void PersistPanelOrders()
        {
            try
            {
                var cur = AppSettings.GetSettings();
                if (cur.deviceNanoleafAdoptedDevices == null) return;

                bool touched = false;
                foreach (var def in ClientDefinitions)
                {
                    var match = cur.deviceNanoleafAdoptedDevices.Find(a => a.Id == def.Id);
                    if (match == null) continue;
                    match.PanelOrder = new List<int>(def.PanelOrder);
                    match.PanelCount = def.PanelCount;
                    touched = true;
                }

                if (touched) AppSettings.SaveSettings(cur);
            }
            catch (Exception ex)
            {
                Core.Logger.WriteConsole(LoggerTypes.Devices, $"[Nanoleaf] could not persist panel layout: {ex.Message}", forwardToSentry: false);
            }
        }
    }
}
