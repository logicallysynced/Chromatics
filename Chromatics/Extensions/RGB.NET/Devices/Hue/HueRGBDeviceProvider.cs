using Chromatics.Core;
using Chromatics.Enums;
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

        protected override TimeSpan RestorePacing => TimeSpan.FromMilliseconds(200);

        protected override async IAsyncEnumerable<HueDevice> OpenNewDevicesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var definition in ClientDefinitions)
            {
                if (await ConnectAsync(definition).ConfigureAwait(false) is not var (bridge, lights, modelIds)) continue;

                foreach (var light in lights)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (await OpenAsync(bridge, light, modelIds).ConfigureAwait(false) is { } device) yield return device;
                }
            }
        }

        private async Task<(LocalHueApi Bridge, List<Light> Lights, Dictionary<Guid, string> ModelIds)?> ConnectAsync(HueClientDefinition definition)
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
                        Core.Logger.WriteConsole(LoggerTypes.Error, "[Hue] Button must be pressed on Hue Bridge. Please press the button and restart Chromatics.", forwardToSentry: false);
                        return null;
                    }

                    if (string.IsNullOrEmpty(settings.deviceHueBridgeClientKey)) return null;
                }

                var bridge = new LocalHueApi(definition.Ip, settings.deviceHueBridgeClientKey);
                var modelIds = await ReadModelIdsAsync(bridge).ConfigureAwait(false);
                var lights = (await bridge.Light.GetAllAsync().ConfigureAwait(false)).Data;
                Core.Logger.WriteConsole(LoggerTypes.Devices, $"Registered with the Hue Bridge at {definition.Ip}.");

                // An empty list is from before lights could be picked, and means all of them.
                var adopted = (settings.deviceHueAdoptedDevices ?? []).Select(a => a.LightId).ToHashSet();
                return (bridge, lights.Where(l => adopted.Count == 0 || adopted.Contains(l.Id)).ToList(), modelIds);
            }
            catch (Exception ex)
            {
                ReportFailure($"could not load the lights of the bridge at {definition.Ip}", ex);
                return null;
            }
        }

        // The model decides the layout and the colours a light can show. The
        // bridge keeps it on the device that owns the light. Without it the
        // light still works, with less accurate colours.
        private async Task<Dictionary<Guid, string>> ReadModelIdsAsync(LocalHueApi bridge)
        {
            try
            {
                return (await bridge.Device.GetAllAsync().ConfigureAwait(false)).Data.ToDictionary(d => d.Id, d => d.ProductData?.ModelId ?? "");
            }
            catch (Exception ex)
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
