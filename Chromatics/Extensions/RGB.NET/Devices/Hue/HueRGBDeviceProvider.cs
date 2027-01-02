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
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices.Hue
{
    public class HueRGBDeviceProvider() : OwnDeviceProvider<HueDevice>("Hue", CreateOptions())
    {
        /// <summary>The bridges to connect to.</summary>
        public List<HueClientDefinition> ClientDefinitions { get; } = [];

        private readonly Dictionary<HueClientDefinition, LocalHueApi> _bridges = [];
        private readonly HashSet<LocalHueApi> _silentBridges = [];
        private HashSet<Guid> _withoutPower = [];

        // To ask for bulbs that lost their power.
        protected override bool KeepsSearching => true;

        protected override bool IsAnswering(HueDevice device) => !_silentBridges.Contains(device.Bridge);

        protected override TimeSpan RestorePacing => TimeSpan.FromMilliseconds(200);
        protected override bool IsAnyMissing => ClientDefinitions.Exists(d => !_bridges.ContainsKey(d));

        protected override void OnDisconnected()
        {
            _bridges.Clear();
            _silentBridges.Clear();
            _withoutPower = [];
        }

        /// <summary>Opens the connection to a bridge. Tests put a simulated bridge here.</summary>
        protected virtual LocalHueApi CreateBridge(string ip, string key) => new(ip, key);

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
            _silentBridges.Clear();
            foreach (var bridge in _bridges.Values)
            {
                try
                {
                    foreach (var state in (await AskAsync(bridge.ZigbeeConnectivity.GetAllAsync(), cancellationToken).ConfigureAwait(false)).Data)
                        if (state.Status != ConnectivityStatus.connected && state.Owner != null) withoutPower.Add(state.Owner.Rid);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    _silentBridges.Add(bridge);
                    withoutPower.UnionWith(OpenDevices.Where(d => d.Bridge == bridge).Select(d => d.OwnerId).Where(_withoutPower.Contains));
                }
            }

            foreach (var device in OpenDevices)
                if ((_withoutPower.Contains(device.OwnerId) || device.IsRefusing) && !withoutPower.Contains(device.OwnerId) && IsAnswering(device)) device.Repaint();
            _withoutPower = withoutPower;
        }

        private async Task<(LocalHueApi Bridge, List<Light> Lights, Dictionary<Guid, string> ModelIds)?> ConnectAsync(HueClientDefinition definition, CancellationToken cancellationToken)
        {
            try
            {
                var settings = AppSettings.GetSettings();
                if (string.IsNullOrEmpty(settings.deviceHueBridgeClientKey))
                {
                    try
                    {
                        var registration = await LocalHueApi.RegisterAsync(definition.Ip, definition.AppKey, "RGB.NET").ConfigureAwait(false);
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
                return (bridge, lights.Where(l => adopted.Count == 0 || adopted.Contains(l.Id)).ToList(), modelIds);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                ReportFailure($"could not load the lights of the bridge at {definition.Ip}", ex);
                return null;
            }
        }

        // HueApi cannot cancel a request, and one to a bridge that is off takes minutes.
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
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                ReportFailure("could not read the models of the lights", ex);
                return [];
            }
        }

        private async Task<HueDevice> OpenAsync(LocalHueApi bridge, Light light, Dictionary<Guid, string> modelIds)
        {
            try
            {
                var modelId = light.Owner != null ? modelIds.GetValueOrDefault(light.Owner.Rid, "") : "";

                // The bridge takes about 10 requests a second. Above that it
                // answers with error pages.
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
