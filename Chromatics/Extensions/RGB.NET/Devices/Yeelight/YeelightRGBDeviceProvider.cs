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

        // Kept while the provider runs. A light that comes back after a power
        // cut can show our colours, and those are not the ones to put back. Null for
        // one that did not say.
        private readonly Dictionary<string, YeelightOriginalState> _originals = [];
        private readonly HashSet<string> _withoutMusic = [];

        // Never cleared. A light still counts what it got before we reconnected.
        private readonly Dictionary<string, YeelightCommandLimiter> _limiters = [];

        protected override bool IsAnyMissing => ClientDefinitions.Exists(d => !IsKeyOpen(d.Id));

        protected virtual TimeSpan Heartbeat => TimeSpan.FromSeconds(60);

        protected override void OnDisconnected()
        {
            _originals.Clear();
            _withoutMusic.Clear();
        }

        protected override async IAsyncEnumerable<YeelightDevice> OpenNewDevicesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            if (ClientDefinitions.Count == 0) yield break;

            await RefreshEndpointsAsync(cancellationToken).ConfigureAwait(false);
            foreach (var def in ClientDefinitions)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!IsKeyOpen(def.Id) && await OpenAsync(def, cancellationToken).ConfigureAwait(false) is { } device) yield return device;
            }
        }

        // Lights move to another address when their lease renews.
        protected virtual async Task RefreshEndpointsAsync(CancellationToken cancellationToken)
        {
            try
            {
                foreach (var found in await YeelightDiscovery.DiscoverAsync(TimeSpan.FromMilliseconds(2500), cancellationToken).ConfigureAwait(false))
                    foreach (var def in ClientDefinitions)
                        if (found.Endpoint != null && string.Equals(def.Id, found.Id, StringComparison.OrdinalIgnoreCase)) def.Endpoint = found.Endpoint;
            }
            catch (Exception ex)
            {
                ReportFailure("the search for lights failed", ex);
            }
        }

        private async Task<YeelightDevice> OpenAsync(YeelightClientDefinition def, CancellationToken cancellationToken)
        {
            if (def.Endpoint == null)
            {
                ReportMissing($"{def.Label} was not found on the network. Chromatics keeps looking for it.");
                return null;
            }

            if (!_limiters.TryGetValue(def.Id, out var limiter)) _limiters[def.Id] = limiter = new YeelightCommandLimiter(TimeProvider.System);
            var connection = new YeelightConnection(def.Endpoint, limiter);
            try
            {
                await connection.ConnectAsync(TimeSpan.FromSeconds(3), cancellationToken).ConfigureAwait(false);
                var original = await ReadOriginalStateAsync(def, connection, cancellationToken).ConfigureAwait(false);
                if (def.SupportsMusicMode) await TryEnterMusicModeAsync(def, connection).ConfigureAwait(false);

                // Faster than this shows no difference. Without Music Mode the
                // queue waits longer by itself.
                var loop = GetUpdateLoop();
                loop.MinUpdateInterval = TimeSpan.FromMilliseconds(35);
                loop.HeartbeatInterval = Heartbeat;

                var queue = new YeelightUpdateQueue(loop, def, connection, original);
                var device = new YeelightDevice(MakeId(def.Id), new YeelightDeviceInfo(def), queue, def, connection);
                queue.SetPace = device.SetPace;
                if (!PauseIfDisabled(device)) await device.WakeAsync().ConfigureAwait(false);
                return device;
            }
            catch (Exception ex)
            {
                connection.Dispose();
                if (ex is OperationCanceledException && cancellationToken.IsCancellationRequested) throw;
                ReportFailure($"failed to set up {def.Label}", ex);
                return null;
            }
        }

        private async Task<YeelightOriginalState> ReadOriginalStateAsync(YeelightClientDefinition def, YeelightConnection connection, CancellationToken cancellationToken)
        {
            if (_originals.TryGetValue(def.Id, out var known)) return known;

            var values = await connection.GetPropertiesAsync(YeelightOriginalState.Properties, TimeSpan.FromSeconds(1.5), cancellationToken).ConfigureAwait(false);
            var original = _originals[def.Id] = YeelightOriginalState.Parse(values, def.HasBackgroundLight);
            if (original == null)
                Core.Logger.WriteConsole(LoggerTypes.Devices, $"[Yeelight] {def.Label} did not say what it shows, so Chromatics cannot put that back later.", forwardToSentry: false);
            return original;
        }

        private async Task TryEnterMusicModeAsync(YeelightClientDefinition def, YeelightConnection connection)
        {
            if (FindLocalAddress(def.Endpoint.Address) is not { } localIp) return;

            bool ok = await connection.EnterMusicModeAsync(localIp, TimeSpan.FromMilliseconds(1500)).ConfigureAwait(false);
            if (!ok && _withoutMusic.Add(def.Id))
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
