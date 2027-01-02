using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.Nanoleaf.Protocol;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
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

        /// <summary>How often to ask a controller whether it still takes frames.</summary>
        protected virtual TimeSpan CheckEvery => TimeSpan.FromSeconds(30);

        // Kept while the provider runs. Panels that come back after an outage can
        // still show our colours, and those are not the ones to put back.
        private readonly Dictionary<string, NanoleafState> _originals = [];

        protected override void OnDisconnected() => _originals.Clear();

        // One without a token has to be paired again first.
        protected override bool IsAnyMissing => ClientDefinitions.Exists(d => d.Endpoint != null && !string.IsNullOrEmpty(d.AuthToken) && !IsKeyOpen(d.Id));

        protected override async IAsyncEnumerable<NanoleafDevice> OpenNewDevicesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            var hasNewPanels = false;
            IReadOnlyList<IPEndPoint> found = null;
            foreach (var def in ClientDefinitions)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (IsKeyOpen(def.Id)) continue;

                var known = def.PanelOrder;
                var state = await ReadStateAsync(def, cancellationToken).ConfigureAwait(false);
                if (state == null && IsPaired(def))
                {
                    found ??= await FindControllersAsync(cancellationToken).ConfigureAwait(false);
                    state = await FindAgainAsync(def, found, cancellationToken).ConfigureAwait(false);
                }

                var device = await OpenAsync(def, state).ConfigureAwait(false);
                hasNewPanels |= !ReferenceEquals(known, def.PanelOrder);
                if (device != null) yield return device;
            }

            if (hasNewPanels) PersistPanelOrders();
        }

        private static bool IsPaired(NanoleafClientDefinition def) => def.Endpoint != null && !string.IsNullOrEmpty(def.AuthToken);

        private static async Task<NanoleafState> ReadStateAsync(NanoleafClientDefinition def, CancellationToken cancellationToken) =>
            IsPaired(def) ? await new NanoleafRestClient(def.Endpoint.Address.ToString(), def.Endpoint.Port, def.AuthToken).GetStateAsync(cancellationToken).ConfigureAwait(false) : null;

        /// <summary>The addresses of the controllers that answer on the network.</summary>
        protected virtual async Task<IReadOnlyList<IPEndPoint>> FindControllersAsync(CancellationToken cancellationToken) =>
            [.. (await NanoleafDiscovery.DiscoverAsync(TimeSpan.FromMilliseconds(2500), cancellationToken).ConfigureAwait(false)).Select(c => c.Endpoint)];

        // A router can give the controller another address. Only the one we are
        // paired with takes our token.
        private async Task<NanoleafState> FindAgainAsync(NanoleafClientDefinition def, IReadOnlyList<IPEndPoint> found, CancellationToken cancellationToken)
        {
            foreach (var endpoint in found)
            {
                if (endpoint.Equals(def.Endpoint) || ClientDefinitions.Exists(other => other != def && IsKeyOpen(other.Id) && endpoint.Equals(other.Endpoint))) continue;

                var state = await new NanoleafRestClient(endpoint.Address.ToString(), endpoint.Port, def.AuthToken).GetStateAsync(cancellationToken).ConfigureAwait(false);
                if (state == null) continue;

                Core.Logger.WriteConsole(LoggerTypes.Devices, $"[Nanoleaf] {def.Label} moved to {endpoint.Address}.", forwardToSentry: false);
                def.Endpoint = endpoint;
                SaveEndpoint(def);
                return state;
            }
            return null;
        }

        private static void SaveEndpoint(NanoleafClientDefinition def)
        {
            var settings = AppSettings.GetSettings();
            if (settings.deviceNanoleafAdoptedDevices?.Find(a => a.Id == def.Id) is not { } saved) return;

            (saved.LastIp, saved.Port) = (def.Endpoint.Address.ToString(), def.Endpoint.Port);
            AppSettings.SaveSettings(settings);
        }

        private async Task<NanoleafDevice> OpenAsync(NanoleafClientDefinition def, NanoleafState state)
        {
            if (!IsPaired(def))
            {
                ReportMissing($"{def.Label} is not paired. Pair it again from Settings.");
                return null;
            }

            try
            {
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
                        "Existing panels keep their layer assignments; assign any new panels from the Mappings tab.", forwardToSentry: false);

                if (!hadStoredOrder || addedIds.Count > 0) def.PanelOrder = [.. slots];
                def.PanelCount = liveIds.Count;
                if (!string.IsNullOrEmpty(state.Model)) def.Model = state.Model;
                if (!string.IsNullOrEmpty(state.FirmwareVersion)) def.Firmware = state.FirmwareVersion;

                var loop = GetUpdateLoop();
                loop.MinUpdateInterval = TimeSpan.FromSeconds(1.0 / Math.Clamp(UpdateRateHz, 1.0, 60.0));
                loop.HeartbeatInterval = TimeSpan.FromSeconds(1);

                if (!_originals.TryGetValue(def.Id, out var original)) _originals[def.Id] = original = state;
                var queue = new NanoleafUpdateQueue(loop, def, original, slots, liveIds) { CheckEvery = CheckEvery };
                var device = new NanoleafDevice(MakeId(def.Id), new NanoleafDeviceInfo(def), queue, livePanels, slots);
                if (!PauseIfDisabled(device)) await device.WakeAsync().ConfigureAwait(false);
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
