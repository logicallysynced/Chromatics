using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Helpers;
using HueApi;
using HueApi.Models;
using HueApi.Models.Exceptions;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices.Hue
{
    public class HueRGBDeviceProvider() : OwnDeviceProvider<HueDevice>("Hue", CreateOptions())
    {
        /// <summary>The bridges to connect to.</summary>
        public List<HueClientDefinition> ClientDefinitions { get; } = [];

        private readonly Dictionary<HueClientDefinition, HueBridge> _bridges = [];

        // Philips refuses an address that asks too often.
        private static readonly TimeSpan _searchPause = TimeSpan.FromMinutes(10);
        private DateTime _nextBridgeSearch;
        private HashSet<Guid> _withoutPower = [];

        // To ask for bulbs that lost their power.
        protected override bool KeepsSearching => true;

        protected override bool IsAnswering(HueDevice device) => !device.Bridge.IsSilent;

        // A bulb gives up after the first request without an answer, so the log says why.
        protected override TimeSpan RestoreLimit => RequestTimeout + TimeSpan.FromSeconds(2);

        /// <summary>How long the bridge gets to answer one request.</summary>
        protected virtual TimeSpan RequestTimeout => TimeSpan.FromSeconds(5);

        protected override TimeSpan RestorePacing => TimeSpan.FromMilliseconds(200);
        protected override bool IsAnyMissing => ClientDefinitions.Exists(d => !_bridges.ContainsKey(d));

        protected override void OnDisconnected()
        {
            _bridges.Clear();
            _withoutPower = [];
            _nextBridgeSearch = default;
        }

        /// <summary>Opens the connection to a bridge. Tests put a simulated bridge here.</summary>
        protected virtual LocalHueApi CreateBridge(string ip, string key) => new(ip, key, new HttpClient(new HttpClientHandler
        {
            // A bridge signs its own certificate.
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
        }) { Timeout = RequestTimeout });

        /// <summary>The addresses of the bridges on the network, as Philips knows them.</summary>
        protected virtual async Task<IReadOnlyList<string>> FindBridgesAsync(CancellationToken cancellationToken) =>
            [.. (await HueBridgeDiscovery.DiscoverAsync(cancellationToken).ConfigureAwait(false)).Select(b => b.InternalIp)];

        protected override async IAsyncEnumerable<HueDevice> OpenNewDevicesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var definition in ClientDefinitions)
            {
                if (_bridges.ContainsKey(definition)) continue;
                if (await ConnectAsync(definition, cancellationToken).ConfigureAwait(false) is not var (bridge, lights, modelIds)) continue;

                _bridges[definition] = bridge;

                foreach (var light in lights)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (await OpenAsync(bridge, light, modelIds).ConfigureAwait(false) is { } device) yield return device;
                }
            }
        }

        // A bulb that was switched off at the wall comes back in its own colour,
        // and the bridge does not send it ours again.
        protected override async Task CheckOpenDevicesAsync(CancellationToken cancellationToken)
        {
            var withoutPower = new HashSet<Guid>();
            foreach (var (definition, bridge) in _bridges)
            {
                if (bridge.IsSilent && await FindAgainAsync(definition, cancellationToken).ConfigureAwait(false) is { } moved) bridge.Api = moved;
                try
                {
                    foreach (var state in (await AskAsync(bridge.Api.ZigbeeConnectivity.GetAllAsync(), cancellationToken).ConfigureAwait(false)).Data)
                        if (state.Status != ConnectivityStatus.connected && state.Owner != null) withoutPower.Add(state.Owner.Rid);
                    bridge.IsSilent = false;
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    bridge.IsSilent = true;
                    withoutPower.UnionWith(OpenDevices.Where(d => d.Bridge == bridge).Select(d => d.OwnerId).Where(_withoutPower.Contains));
                }
            }

            foreach (var device in OpenDevices)
                if ((_withoutPower.Contains(device.OwnerId) || device.IsRefusing) && !withoutPower.Contains(device.OwnerId) && IsAnswering(device)) device.Repaint();
            _withoutPower = withoutPower;
        }

        private async Task<(HueBridge Bridge, List<Light> Lights, Dictionary<Guid, string> ModelIds)?> ConnectAsync(HueClientDefinition definition, CancellationToken cancellationToken)
        {
            try
            {
                var settings = AppSettings.GetSettings();
                if (string.IsNullOrEmpty(settings.deviceHueBridgeClientKey))
                {
                    try
                    {
                        var registration = await AskAsync(LocalHueApi.RegisterAsync(definition.Ip, definition.AppKey, "RGB.NET", cancellationToken: cancellationToken), cancellationToken).ConfigureAwait(false);
                        if (registration == null) return null;
                        settings.deviceHueBridgeClientKey = registration.Username;
                        AppSettings.SaveSettings(settings);
                    }
                    catch (LinkButtonNotPressedException)
                    {
                        ReportMissing("Press the button on the Hue Bridge to let Chromatics in.");
                        return null;
                    }

                    if (string.IsNullOrEmpty(settings.deviceHueBridgeClientKey)) return null;
                }

                var bridge = CreateBridge(definition.Ip, settings.deviceHueBridgeClientKey);
                var modelIds = await ReadModelIdsAsync(bridge, cancellationToken).ConfigureAwait(false);
                var lights = (await AskAsync(bridge.Light.GetAllAsync(), cancellationToken).ConfigureAwait(false)).Data;
                Core.Logger.WriteConsole(LoggerTypes.Devices, $"Registered with the Hue Bridge at {definition.Ip}.", forwardToSentry: false);

                // An empty list is from before lights could be picked, and means all of them.
                var adopted = (settings.deviceHueAdoptedDevices ?? []).Select(a => a.LightId).ToHashSet();
                return (new HueBridge(bridge), lights.Where(l => adopted.Count == 0 || adopted.Contains(l.Id)).ToList(), modelIds);
            }
            catch (UnauthorizedAccessException)
            {
                ReportMissing("The Hue Bridge no longer accepts Chromatics. Pair it again in Settings.");
                return null;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                if (await FindAgainAsync(definition, cancellationToken).ConfigureAwait(false) != null)
                    return await ConnectAsync(definition, cancellationToken).ConfigureAwait(false);

                ReportFailure($"could not load the lights of the bridge at {definition.Ip}", ex);
                return null;
            }
        }

        // A router can give the bridge another address. Saves the new one, if a
        // bridge there knows our key.
        private async Task<LocalHueApi> FindAgainAsync(HueClientDefinition definition, CancellationToken cancellationToken)
        {
            var settings = AppSettings.GetSettings();
            if (DateTime.UtcNow < _nextBridgeSearch || string.IsNullOrEmpty(settings.deviceHueBridgeClientKey)) return null;
            _nextBridgeSearch = DateTime.UtcNow + _searchPause;

            foreach (var ip in await FindBridgesAsync(cancellationToken).ConfigureAwait(false))
            {
                if (ip == definition.Ip) continue;
                try
                {
                    var bridge = CreateBridge(ip, settings.deviceHueBridgeClientKey);
                    if ((await AskAsync(bridge.Light.GetAllAsync(), cancellationToken).ConfigureAwait(false)).Data is not { Count: > 0 }) continue;

                    Core.Logger.WriteConsole(LoggerTypes.Devices, $"[Hue] The bridge moved from {definition.Ip} to {ip}.", forwardToSentry: false);
                    settings.deviceHueBridgeIP = definition.Ip = ip;
                    AppSettings.SaveSettings(settings);
                    return bridge;
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    System.Diagnostics.Debug.WriteLine($"[Hue] not our bridge: {ex.Message}");
                }
            }
            return null;
        }

        // HueApi cannot cancel a request.
        private static async Task<T> AskAsync<T>(Task<T> request, CancellationToken cancellationToken)
        {
            request.OnLateFailure(ex => System.Diagnostics.Debug.WriteLine($"[Hue] late answer: {ex.Message}"));
            return await request.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken).ConfigureAwait(false);
        }

        // The model decides the layout and the colours a light can show. The
        // bridge keeps it on the device that owns the light. Without it the
        // light still works, with less accurate colours.
        private async Task<Dictionary<Guid, string>> ReadModelIdsAsync(LocalHueApi bridge, CancellationToken cancellationToken)
        {
            try
            {
                return (await AskAsync(bridge.Device.GetAllAsync(), cancellationToken).ConfigureAwait(false)).Data.ToDictionary(d => d.Id, d => d.ProductData?.ModelId ?? "");
            }
            catch (Exception ex) when (ex is not UnauthorizedAccessException && !cancellationToken.IsCancellationRequested)
            {
                ReportFailure("could not read the models of the lights", ex);
                return [];
            }
        }

        private async Task<HueDevice> OpenAsync(HueBridge bridge, Light light, Dictionary<Guid, string> modelIds)
        {
            try
            {
                var modelId = light.Owner != null ? modelIds.GetValueOrDefault(light.Owner.Rid, "") : "";

                var loop = GetUpdateLoop();
                loop.MinUpdateInterval = TimeSpan.FromMilliseconds(100);
                loop.RetryDelay = TimeSpan.FromMilliseconds(500);

                var device = new HueDevice(MakeId(light.Id.ToString()), new HueDeviceInfo(light, modelId), new HueUpdateQueue(loop, light, modelId, bridge));
                PauseIfDisabled(device);
                await device.CaptureOriginalStateAsync().ConfigureAwait(false);
                return device;
            }
            catch (Exception ex)
            {
                ReportFailure($"failed to set up light {light.Id}", ex);
                return null;
            }
        }

        // A busy bridge refuses a few requests in a row without being gone.
        private static RGBDeviceProviderOptions CreateOptions() => new() { Watch = { FailuresUntilDisconnected = 10 } };
    }
}
