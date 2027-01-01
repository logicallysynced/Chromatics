using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.LIFX.Protocol;
using Chromatics.Helpers;
using System;
using System.Collections.Generic;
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

        protected override TimeSpan RestorePacing => TimeSpan.FromMilliseconds(80);
        protected override TimeSpan RestoreLimit => TimeSpan.FromSeconds(3);

        protected override void OnConnecting()
        {
            _udp = new UdpClient(0) { EnableBroadcast = true };
            _source = (uint)Random.Shared.Next(2, int.MaxValue);
        }

        protected override void OnDisconnected()
        {
            _udp?.Dispose();
            _udp = null;
        }

        protected override async IAsyncEnumerable<LifxDevice> OpenNewDevicesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            if (ClientDefinitions.Count == 0) yield break;

            await RefreshEndpointsAsync().ConfigureAwait(false);
            foreach (var def in ClientDefinitions)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (await OpenAsync(def).ConfigureAwait(false) is { } device) yield return device;
            }
        }

        // Bulbs move to another address when their lease renews. One search up
        // front finds them all.
        private async Task RefreshEndpointsAsync()
        {
            try
            {
                foreach (var found in await LifxDiscovery.DiscoverAsync(TimeSpan.FromMilliseconds(2500)).ConfigureAwait(false))
                    foreach (var def in ClientDefinitions)
                        if (string.Equals(def.Mac, found.Mac, StringComparison.OrdinalIgnoreCase)) def.Endpoint = found.Endpoint;
            }
            catch (Exception ex)
            {
                ReportFailure("the search for bulbs failed", ex);
            }
        }

        private async Task<LifxDevice> OpenAsync(LifxClientDefinition def)
        {
            if (def.Endpoint == null)
            {
                Core.Logger.WriteConsole(LoggerTypes.Devices, $"[LIFX] {def.Label}: not reachable on the network — skipping. Will retry on next enable.");
                return null;
            }

            try
            {
                // Discovery can lose this reply, and a strip without a zone
                // count would show up as a single bulb.
                ushort liveZones = await LifxUpdateQueue.ProbeZoneCountAsync(def.Endpoint, def.Mac, TimeSpan.FromMilliseconds(800)).ConfigureAwait(false);
                if (liveZones > 0) def.ZoneCount = liveZones;

                // Faster than 20 a second overflows the packet queue of older bulbs.
                var loop = GetUpdateLoop();
                loop.MinUpdateInterval = TimeSpan.FromMilliseconds(50);

                var device = new LifxDevice(MakeId(def.Mac), new LifxDeviceInfo(def), new LifxUpdateQueue(loop, def, _udp, _source), def);
                var disabled = PauseIfDisabled(device);
                await device.CaptureOriginalStateAsync(turnOnIfOff: !disabled).ConfigureAwait(false);
                return device;
            }
            catch (Exception ex)
            {
                ReportFailure($"failed to set up {def.Label}", ex);
                return null;
            }
        }
    }
}
