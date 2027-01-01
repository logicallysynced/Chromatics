using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.Yeelight.Protocol;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices.Yeelight
{
    public class YeelightRGBDeviceProvider() : OwnDeviceProvider<YeelightDevice>("Yeelight")
    {
        /// <summary>The lights the user chose to control.</summary>
        public List<YeelightClientDefinition> ClientDefinitions { get; } = [];

        protected override async IAsyncEnumerable<YeelightDevice> OpenNewDevicesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            if (ClientDefinitions.Count == 0) yield break;

            await RefreshEndpointsAsync().ConfigureAwait(false);
            foreach (var def in ClientDefinitions)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (await OpenAsync(def).ConfigureAwait(false) is { } device) yield return device;
            }
        }

        // Lights move to another address when their lease renews.
        private async Task RefreshEndpointsAsync()
        {
            try
            {
                foreach (var found in await YeelightDiscovery.DiscoverAsync(TimeSpan.FromMilliseconds(2500)).ConfigureAwait(false))
                    foreach (var def in ClientDefinitions)
                        if (found.Endpoint != null && string.Equals(def.Id, found.Id, StringComparison.OrdinalIgnoreCase)) def.Endpoint = found.Endpoint;
            }
            catch (Exception ex)
            {
                ReportFailure("the search for lights failed", ex);
            }
        }

        private async Task<YeelightDevice> OpenAsync(YeelightClientDefinition def)
        {
            if (def.Endpoint == null)
            {
                Core.Logger.WriteConsole(LoggerTypes.Devices, $"[Yeelight] {def.Label}: not reachable on the network — skipping. Will retry on next enable.");
                return null;
            }

            var connection = new YeelightConnection(def.Endpoint);
            try
            {
                await connection.ConnectAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
                if (def.SupportsMusicMode) await TryEnterMusicModeAsync(def, connection).ConfigureAwait(false);

                // Faster than this shows no difference. Without Music Mode the
                // light accepts only 60 commands a minute.
                var loop = GetUpdateLoop();
                loop.MinUpdateInterval = TimeSpan.FromMilliseconds(35);
                loop.HeartbeatInterval = TimeSpan.FromSeconds(60);

                var device = new YeelightDevice(MakeId(def.Id), new YeelightDeviceInfo(def), new YeelightUpdateQueue(loop, def, connection), def, connection);
                PauseIfDisabled(device);
                return device;
            }
            catch (Exception ex)
            {
                connection.Dispose();
                ReportFailure($"failed to set up {def.Label}", ex);
                return null;
            }
        }

        private static async Task TryEnterMusicModeAsync(YeelightClientDefinition def, YeelightConnection connection)
        {
            if (FindLocalAddress(def.Endpoint.Address) is not { } localIp) return;

            bool ok = await connection.EnterMusicModeAsync(localIp, TimeSpan.FromMilliseconds(1500)).ConfigureAwait(false);
            if (!ok)
                Core.Logger.WriteConsole(LoggerTypes.Devices,
                    $"[Yeelight] {def.Label}: Music Mode handshake failed (firewall blocking reverse TCP?); falling back to outbound (rate-capped).",
                    forwardToSentry: false);
        }

        // Connecting a UDP socket sends nothing. It only asks Windows which of
        // our addresses reaches the light, which then connects back to it.
        private static IPAddress FindLocalAddress(IPAddress remote)
        {
            try
            {
                using var probe = new Socket(remote.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
                probe.Connect(remote, 55443);
                return (probe.LocalEndPoint as IPEndPoint)?.Address;
            }
            catch (SocketException)
            {
                return null;
            }
        }
    }
}
