using Avalonia.Controls;
using Chromatics.Extensions.RGB.NET.Devices.Hue;
using Chromatics.Helpers;
using Chromatics.Models;
using Chromatics.Views;
using HueApi;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Chromatics.ViewModels
{
    /// <summary>The windows for choosing Hue lights. Settings and the first start share them.</summary>
    public static class HueSetup
    {
        public sealed record Choice(string Ip, string Key, List<HueAdoptedDevice> Lights);

        /// <summary>Pairs only when the saved key does not work, or the user wants another bridge.</summary>
        /// <param name="show">Shows a window and waits until it closes.</param>
        /// <returns>Null if the user cancelled.</returns>
        public static async Task<Choice> ChooseLightsAsync(SettingsModel settings, Func<Window, Task> show)
        {
            var (ip, key) = (settings.deviceHueBridgeIP, settings.deviceHueBridgeClientKey);
            bool isPaired = await IsPairedAsync(ip, key);

            // A saved list can hold the same light twice (CHROMATICS-1C).
            var adopted = (settings.deviceHueAdoptedDevices ?? []).GroupBy(d => d.LightId).ToDictionary(g => g.Key, g => g.Last());

            while (true)
            {
                if (!isPaired)
                {
                    var bridge = new HueBridgeDialog(ip);
                    await show(bridge);
                    if (!bridge.BridgeConfigured) return null;
                    (ip, key) = (bridge.BridgeIp, bridge.BridgeKey);
                }

                var lights = new HueAdoptionDialog(ip, key, adopted);
                await show(lights);
                if (lights.WantsOtherBridge)
                {
                    isPaired = false;
                    continue;
                }
                return lights is { Saved: true, SelectedDevices.Count: > 0 } ? new Choice(ip, key, lights.SelectedDevices) : null;
            }
        }

        private static async Task<bool> IsPairedAsync(string ip, string key)
        {
            if (string.IsNullOrEmpty(ip) || string.IsNullOrEmpty(key)) return false;
            try
            {
                var request = new LocalHueApi(ip, key).Light.GetAllAsync();
                request.OnLateFailure(_ => { });
                return (await request.WaitAsync(TimeSpan.FromSeconds(5))).Data is { Count: > 0 };
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
