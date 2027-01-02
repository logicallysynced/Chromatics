using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Models;
using HueApi;
using HueApi.ColorConverters.Original.Extensions;
using HueApi.Models;
using HueApi.Models.Requests;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Color = RGB.NET.Core.Color;

namespace Chromatics.Extensions.RGB.NET.Devices.Hue
{
    public class HueUpdateQueue : OwnUpdateQueue
    {
        #region Properties & Fields

        private readonly Light _light;
        private readonly LocalHueApi _client;
        // Hardware model id (e.g. "LCA001") used by HueColorConverter to pick the
        // correct gamut triangle when computing xy chromaticity from RGB. Default
        // gamut "LCT001" (used when this is empty) only matches first-gen A19
        // bulbs — modern wide-gamut lights (LCA series, light strips, etc.) get
        // visibly desaturated/wrong colors without their real model id.
        private readonly string _modelId;
        // Rate-limit error logs GLOBALLY across every HueUpdateQueue
        // instance. The bridge replies with HTML (e.g. an error page) when
        // we exceed its ~10 req/s budget; that breaks JSON parsing and
        // would otherwise spam Logger every tick. Per-bulb rate limiting
        // produced N logs per window on multi-bulb setups; making the
        // throttle static means the user sees at most one line per window
        // total, regardless of how many bulbs are connected.
        private static DateTime _lastJsonErrorLog = DateTime.MinValue;
        private static readonly System.Threading.Lock _errorLogLock = new();
        private static readonly TimeSpan ErrorLogInterval = TimeSpan.FromSeconds(15);

        // Bridge-side interpolation window between successive color updates.
        // Without this, every Update() snaps the bulb to the new color
        // instantly and rapid colour changes (Vegas effect, cutscene
        // animation, weather transitions) read as strobe-like pops on
        // bulbs that lack hardware fade. Hue Play has a built-in fade in
        // firmware so it looks fine without; software lights (LST, LCA,
        // E27 colour) need the bridge to do the interpolation for them.
        //
        // 150ms is 1.5x the per-bulb update interval (100ms — see
        // the provider) so successive frames overlap and the
        // bridge retargets mid-fade, producing a continuous gradient
        // rather than a fade-then-hold staircase. Going higher feels
        // laggy on dynamic effects; going lower stops smoothing rapid
        // changes since the fade completes between frames.
        private const int FadeDurationMs = 150;

        // A bulb without power answers every write with an error. After this many
        // in a row each colour is sent once, so it stays connected and does not
        // use up the requests of the other bulbs.
        private const int MaxRefusals = 3;
        private int _refusals;

        #endregion

        #region Constructors

        public HueUpdateQueue(DeviceUpdateLoop loop, Light light, string modelId, LocalHueApi client)
            : base(loop)
        {
            _client = client;
            // The provider has already enumerated lights asynchronously before
            // constructing us, so take the Light directly. The old shape blocked
            // on GetAllAsync().Result inside the constructor, which could deadlock
            // if the Hue bridge was unreachable.
            _light = light;
            _modelId = modelId ?? "";
        }

        #endregion

        #region Methods

        // Captured state from before Chromatics first painted the bulb.
        // We store the live Light object directly because Hue's CLIP v2
        // response types (Color, Dimming, On, ColorTemperature) implement
        // the same IUpdate* interfaces UpdateLight expects, so we can
        // round-trip them straight through without translating to and from
        // an intermediate struct. Restored on disable / dispose / per-
        // device disable in the Mapping tab so the user returns to
        // whatever they had pre-adoption.
        private Light _capturedLight;

        // Snapshot of the bulb's current state before we paint it.
        // Three GET attempts with backoff: a single failed GET at adoption
        // (bridge busy during the provider's burst of per-bulb calls) used
        // to leave _capturedLight null, which made the shutdown restore a
        // silent no-op for that bulb. Failures after the retries are logged
        // but non-fatal.
        public async Task CaptureOriginalStateAsync(CancellationToken ct = default)
        {
            if (_light == null || _client == null) return;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    var resp = await _client.Light.GetByIdAsync(_light.Id).ConfigureAwait(false);
                    if (resp?.Data is { Count: > 0 })
                    {
                        _capturedLight = resp.Data[0];
                        return;
                    }
                }
                catch (Exception ex)
                {
                    if (attempt == 2)
                    {
                        Logger.WriteConsole(LoggerTypes.Devices, $"[Hue] {_light?.Metadata?.Name ?? ""}: failed to capture original state ({ex.Message}).", forwardToSentry: false);
                        return;
                    }
                }
                await Task.Delay(300 * (attempt + 1), ct).ConfigureAwait(false);
            }
        }

        // Push the captured state back to the bulb. No-op when no state was
        // captured (offline at adoption time, etc.) — safer than guessing.
        // Two sequential updates: colour + brightness first, power as a
        // separate call so the bridge processes the visual change before
        // toggling on/off (a single combined update with on=false sometimes
        // skips the colour change entirely on certain firmware). Each PUT
        // retries up to three times: the bridge silently sheds CLIP v2
        // calls under load, and a single dropped PUT used to leave the bulb
        // at the last effect colour. A verify GET afterwards re-sends the
        // power state when the bridge accepted the PUT but didn't apply it.
        public async Task RestoreOriginalStateAsync(CancellationToken ct = default)
        {
            if (_light == null || _client == null || _capturedLight == null) return;
            try
            {
                var update = new UpdateLight
                {
                    Color = _capturedLight.Color,
                    Dimming = _capturedLight.Dimming,
                    ColorTemperature = _capturedLight.ColorTemperature,
                    Dynamics = new Dynamics { Duration = FadeDurationMs },
                };
                await PutWithRetryAsync(update, ct).ConfigureAwait(false);

                if (_capturedLight.On != null)
                {
                    await Task.Delay(100, ct).ConfigureAwait(false);
                    var powerUpdate = new UpdateLight
                    {
                        On = _capturedLight.On,
                        Dynamics = new Dynamics { Duration = FadeDurationMs },
                    };
                    await PutWithRetryAsync(powerUpdate, ct).ConfigureAwait(false);

                    // Verify + repair: read the light back and re-assert power
                    // if the bridge dropped the PUT after acknowledging it.
                    await Task.Delay(250, ct).ConfigureAwait(false);
                    try
                    {
                        var check = await _client.Light.GetByIdAsync(_light.Id).ConfigureAwait(false);
                        var liveOn = check?.Data is { Count: > 0 } ? check.Data[0].On?.IsOn : null;
                        if (liveOn != null && liveOn != _capturedLight.On.IsOn)
                        {
                            await PutWithRetryAsync(powerUpdate, ct).ConfigureAwait(false);
                        }
                    }
                    catch { /* verification is best-effort */ }
                }
            }
            catch (Exception ex)
            {
                Logger.WriteConsole(LoggerTypes.Devices, $"[Hue] {_light?.Metadata?.Name ?? ""}: failed to restore original state ({ex.Message}).", forwardToSentry: false);
            }
        }

        private async Task PutWithRetryAsync(UpdateLight update, CancellationToken ct)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    var response = await _client.Light.UpdateAsync(_light.Id, update).ConfigureAwait(false);

                    // One more try is enough here. A bulb without power would only hold up closing.
                    if (!response.HasErrors || attempt > 0) return;
                    await Task.Delay(250, ct).ConfigureAwait(false);
                }
                catch
                {
                    if (attempt == 2) throw;
                    await Task.Delay(250 * (attempt + 1), ct).ConfigureAwait(false);
                }
            }
        }

        /// <summary>Whether the bulb may still show an older colour, because it refused the last one.</summary>
        public bool IsRefusing => Volatile.Read(ref _refusals) > 0;

        /// <summary>Allows a few more tries.</summary>
        public void ForgetRefusals() => Volatile.Write(ref _refusals, 0);

        /// <summary>The brightness sliders in percent. The bridge takes brightness apart from the colour.</summary>
        public Func<double> SliderBrightness { get; set; } = () => 100;

        public LocalHueApi Bridge => _client;

        public Guid OwnerId => _light.Owner?.Rid ?? Guid.Empty;

        protected override bool Paint(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            var (_, color) = changed[0];
            try
            {
                var response = _client.Light.UpdateAsync(_light.Id, CreateUpdate(color)).GetAwaiter().GetResult();
                if (!response.HasErrors)
                {
                    _refusals = 0;
                    return true;
                }

                if (_refusals >= MaxRefusals) return true;
                if (++_refusals == 1)
                    Logger.WriteVerbose($"[Hue] {_light.Metadata?.Name}: the bridge refused a colour ({string.Join(", ", response.Errors.Select(error => error.Description))}).");
                return _refusals >= MaxRefusals;
            }
            catch (JsonException ex)
            {
                LogJsonError(ex.Message);
                return false;
            }
        }

        private UpdateLight CreateUpdate(Color color)
        {
            // -1 means no cap. Read every time, because the user can change it while we run.
            double cap = AppSettings.GetSettings().deviceHueBridgeBrightness;
            double brightness = (cap == -1 ? 100 : Math.Clamp(cap, 0, 100)) * SliderBrightness() / 100.0;
            var fade = new Dynamics { Duration = FadeDurationMs };

            // The bridge refuses a light that is on with no brightness.
            if (brightness <= 0 || (color.R == 0 && color.G == 0 && color.B == 0))
                return new UpdateLight { On = new On { IsOn = false }, Dynamics = fade };

            var update = new UpdateLight
            {
                On = new On { IsOn = true },
                Dynamics = fade,
                // It ignores anything below 1, and the light would keep its last brightness.
                Dimming = new Dimming { Brightness = Math.Clamp(brightness, 1.0, 100.0) },
            };

            var hueColor = new HueApi.ColorConverters.RGBColor(color.R, color.G, color.B);
            return string.IsNullOrEmpty(_modelId) ? update.SetColor(hueColor) : update.SetColor(hueColor, _modelId);
        }

        // Rate-limited error logging. The bridge can return HTML error
        // pages on every request when over its req/s budget; without
        // throttling we'd flood Logger with one line per tick (~20/sec).
        // Static + locked so every HueUpdateQueue instance shares the
        // same 15s window — a user with 4 bulbs shouldn't see 4 lines
        // per window.
        private static void LogJsonError(string message)
        {
            lock (_errorLogLock)
            {
                var now = DateTime.UtcNow;
                if (now - _lastJsonErrorLog < ErrorLogInterval) return;
                _lastJsonErrorLog = now;
                // A bridge answering with HTML instead of JSON means the address
                // now points at something else - a router page, a captive
                // portal, or a reassigned DHCP lease. That is the user's
                // network, so it stays out of Sentry (CHROMATICS-1J).
                Logger.WriteConsole(LoggerTypes.Error,
                    $"[Hue] JSON Exception (suppressed for {ErrorLogInterval.TotalSeconds:F0}s): {message}",
                    forwardToSentry: false);
            }
        }

        #endregion
    }
}
