using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.LIFX.Protocol;
using Chromatics.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices.LIFX
{
    public class LifxRGBDeviceProvider() : OwnDeviceProvider<LifxDevice>("LIFX")
    {
        // One socket sends every colour. Discovery and reading the original
        // state use sockets of their own, so their replies do not mix.
        private UdpClient _udp;
        private uint _source;

        /// <summary>The bulbs the user chose to control.</summary>
        public List<LifxClientDefinition> ClientDefinitions { get; } = [];

        protected override bool IsAnyMissing => ClientDefinitions.Exists(d => !IsKeyOpen(d.Mac));

        // To notice a light that moved to another address. It sends no confirmation, so nothing else would.
        protected override bool KeepsSearching => OpenDevices.Count > 0;

        protected override TimeSpan RestorePacing => TimeSpan.FromMilliseconds(80);
        protected override TimeSpan RestoreLimit => TimeSpan.FromSeconds(3);

        /// <summary>How long a light that shows one colour waits until it is sent again.</summary>
        protected virtual TimeSpan Heartbeat => TimeSpan.FromSeconds(10);

        // A search of the whole network for lights that stay away. It gets rarer,
        // because one that is off at the wall can stay off for days.
        private const int RarestSearch = 10;
        private HashSet<string> _away = [];
        private int _searchesToSkip;
        private int _skipNext;

        protected override void OnConnecting()
        {
            _udp = new UdpClient(0) { EnableBroadcast = true };
            _source = (uint)Random.Shared.Next(2, int.MaxValue);
        }

        protected override void OnDisconnected()
        {
            _udp?.Dispose();
            _udp = null;
            _away = [];
            _searchesToSkip = _skipNext = 0;
        }

        protected override async Task CheckOpenDevicesAsync(CancellationToken cancellationToken)
        {
            var away = ClientDefinitions.Select(d => d.Mac).Where(mac => !IsKeyOpen(mac)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var answers = await Task.WhenAll(OpenDevices.Select(async d => (d.Mac, IsHere: await d.IsReachableAsync(cancellationToken).ConfigureAwait(false)))).ConfigureAwait(false);
            away.UnionWith(answers.Where(a => !a.IsHere).Select(a => a.Mac));

            var isNew = !away.IsSubsetOf(_away);
            _away = away;
            if (isNew) _searchesToSkip = _skipNext = 0;
            if (away.Count == 0 || _searchesToSkip-- > 0) return;

            _searchesToSkip = _skipNext;
            _skipNext = Math.Min(_skipNext * 2 + 1, RarestSearch - 1);
            await RefreshEndpointsAsync(cancellationToken).ConfigureAwait(false);
        }

        protected override async IAsyncEnumerable<LifxDevice> OpenNewDevicesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            if (ClientDefinitions.Count == 0) yield break;

            await Task.WhenAll(ClientDefinitions.Where(d => d.Endpoint != null && !IsKeyOpen(d.Mac) && LifxProductCatalog.CanHaveZones(d.ProductId))
                .Select(d => ReadZoneCountAsync(d, cancellationToken))).ConfigureAwait(false);

            foreach (var def in ClientDefinitions)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!IsKeyOpen(def.Mac) && await OpenAsync(def, cancellationToken).ConfigureAwait(false) is { } device) yield return device;
            }
        }

        // Discovery can lose this reply, and a strip without a zone count would
        // show up as a single bulb. Bulbs never answer, so they are not asked.
        private static async Task ReadZoneCountAsync(LifxClientDefinition def, CancellationToken cancellationToken)
        {
            var zones = await LifxUpdateQueue.ProbeZoneCountAsync(def.Endpoint, def.Mac, TimeSpan.FromMilliseconds(800), cancellationToken).ConfigureAwait(false);
            if (zones > 0) def.ZoneCount = zones;
        }

        // Bulbs move to another address when their lease renews. One search up
        // front finds them all.
        protected virtual async Task RefreshEndpointsAsync(CancellationToken cancellationToken)
        {
            try
            {
                foreach (var found in await LifxDiscovery.DiscoverAsync(TimeSpan.FromMilliseconds(2500), cancellationToken: cancellationToken).ConfigureAwait(false))
                    foreach (var def in ClientDefinitions)
                        if (string.Equals(def.Mac, found.Mac, StringComparison.OrdinalIgnoreCase)) def.Endpoint = found.Endpoint;
            }
            catch (Exception ex)
            {
                ReportFailure("the search for bulbs failed", ex);
            }
        }

        private async Task<LifxDevice> OpenAsync(LifxClientDefinition def, CancellationToken cancellationToken)
        {
            if (def.Endpoint == null)
            {
                ReportMissing($"{def.Label} was not found on the network. Chromatics keeps looking for it.");
                return null;
            }

            try
            {
                // Faster than 20 a second overflows the packet queue of older bulbs.
                var loop = GetUpdateLoop();
                loop.MinUpdateInterval = TimeSpan.FromMilliseconds(50);
                loop.HeartbeatInterval = Heartbeat;

                var device = new LifxDevice(MakeId(def.Mac), new LifxDeviceInfo(def), new LifxUpdateQueue(loop, def, _udp, _source), def);
                var disabled = PauseIfDisabled(device);
                if (await device.CaptureOriginalStateAsync(cancellationToken).ConfigureAwait(false))
                {
                    if (!disabled) await device.WakeAsync().ConfigureAwait(false);
                    return device;
                }

                cancellationToken.ThrowIfCancellationRequested();
                ReportMissing($"{def.Label} does not answer. Chromatics keeps looking for it.");
                return null;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                ReportFailure($"failed to set up {def.Label}", ex);
                return null;
            }
        }
    }
}
