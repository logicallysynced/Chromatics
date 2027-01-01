using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.Yeelight.Protocol;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.Threading;
using System.Threading.Tasks;
using Color = RGB.NET.Core.Color;

namespace Chromatics.Extensions.RGB.NET.Devices.Yeelight
{
    public class YeelightUpdateQueue : OwnUpdateQueue
    {
        #region Properties & Fields

        private readonly YeelightClientDefinition _def;
        private readonly YeelightConnection _connection;
        private readonly YeelightOriginalState _original;
        private readonly Lock _lock = new();

        // Latches after the first failed send is surfaced so a bulb that
        // stays unreachable doesn't repeat the device error every retry
        // interval. Cleared by the next successful send.
        private bool _sendFaultSurfaced;

        // Same-frame dedup so a static layer doesn't pelt the bulb with
        // identical set_rgb commands. Per-channel because main and bg
        // are independent destinations.
        private uint _lastSentRgbMain = uint.MaxValue;
        private int _lastSentBrightnessMain = -1;
        private uint _lastSentRgbBg = uint.MaxValue;
        private int _lastSentBrightnessBg = -1;
        #endregion

        #region Constructors

        /// <param name="original">What the light showed before Chromatics. Null if it did not tell.</param>
        public YeelightUpdateQueue(DeviceUpdateLoop loop, YeelightClientDefinition def, YeelightConnection connection, YeelightOriginalState original)
            : base(loop)
        {
            _def = def;
            _connection = connection;
            _original = original;
            connection.WatchForLoss(OnLost);
        }

        #endregion

        #region Methods

        protected override void ResetCache()
        {
            lock (_lock)
            {
                _lastSentRgbMain = uint.MaxValue;
                _lastSentBrightnessMain = -1;
                _lastSentRgbBg = uint.MaxValue;
                _lastSentBrightnessBg = -1;
            }
        }

        // The resend fails, and that is how RGB.NET learns that the light is
        // gone. The provider then opens it again once it answers.
        private void OnLost()
        {
            LoseConnection();
            RequestResend();
        }

        /// <summary>A light that is off refuses every colour, so the last one goes out again.</summary>
        public async Task SwitchOnAsync()
        {
            if (IsSilent) return;

            await _connection.SetPowerAsync(true).ConfigureAwait(false);
            if (_def.HasBackgroundLight) await _connection.SetBackgroundPowerAsync(true).ConfigureAwait(false);
            ResetCache();
            RequestResend();
        }

        /// <summary>Shows what the light showed before Chromatics, and switches it off if it was off.</summary>
        public async Task RestoreAsync()
        {
            if (_original == null || IsLost) return;

            await _connection.ShowAsync(_original.Main, isBackground: false).ConfigureAwait(false);
            if (!_original.Main.IsOn) await _connection.SetPowerAsync(false).ConfigureAwait(false);

            if (_original.Background is { } background)
            {
                await _connection.ShowAsync(background, isBackground: true).ConfigureAwait(false);
                if (!background.IsOn) await _connection.SetBackgroundPowerAsync(false).ConfigureAwait(false);
            }

            // The connection can close right after this, and a bulb may drop
            // what it has not read by then.
            await Task.Delay(100).ConfigureAwait(false);
        }

        protected override bool Paint(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            lock (_lock)
            {
                if (IsSilent) return true;

                // One colour per channel, the brightest if several LEDs share one.
                Color? mainColor = null;
                Color? bgColor = null;
                PickPerChannelColors(changed, ref mainColor, ref bgColor);

                if (mainColor is { } main) SendChannel(main, isBackground: false, ref _lastSentRgbMain, ref _lastSentBrightnessMain);
                if (bgColor is { } background) SendChannel(background, isBackground: true, ref _lastSentRgbBg, ref _lastSentBrightnessBg);
                return true;
            }
        }

        // In Music Mode a light switches itself off after about five minutes
        // without a command. Repeating the last colour keeps it on. A colour
        // that did not arrive is unknown here and goes out again in full.
        protected override void KeepAlive()
        {
            uint last;
            lock (_lock) last = _lastSentRgbMain;
            if (last == uint.MaxValue)
            {
                RequestResend();
                return;
            }

            _connection.SetRgbAsync((byte)(last >> 16), (byte)(last >> 8), (byte)last).ContinueWith(t =>
            {
                if (t.IsCompletedSuccessfully)
                    lock (_lock) _sendFaultSurfaced = false;
                else
                    SurfaceSendFault(t.Exception);
            }, TaskContinuationOptions.ExecuteSynchronously);
        }

        // Split the data set into a main-channel and bg-channel representative
        // colour. Brightest LED in each bucket wins so multiple Chromatics
        // LEDs mapped to one channel still produce a sensible single value.
        // Updates `mainColor` and `bgColor` by reference; either or both may
        // remain null if the corresponding bucket was empty.
        private static void PickPerChannelColors(
            ReadOnlySpan<LedUpdate<LedId>> changed,
            ref Color? mainColor, ref Color? bgColor)
        {
            double bestMainL = -1;
            double bestBgL = -1;
            for (int i = 0; i < changed.Length; i++)
            {
                var entry = changed[i];
                double l = entry.Color.R + entry.Color.G + entry.Color.B;

                if (entry.Key == YeelightDevice.BackgroundLight)
                {
                    if (l > bestBgL) { bestBgL = l; bgColor = entry.Color; }
                }
                else
                {
                    if (l > bestMainL) { bestMainL = l; mainColor = entry.Color; }
                }
            }
        }

        // Surfaces a failed send through the provider error path, at most
        // once per outage so a bulb that stays unreachable doesn't repeat
        // the error every retry interval.
        private void SurfaceSendFault(AggregateException ex)
        {
            OnLost();
            lock (_lock)
            {
                if (_sendFaultSurfaced) return;
                _sendFaultSurfaced = true;
            }
            if (ex != null)
                Logger.WriteConsole(LoggerTypes.Devices, $"[Yeelight] {_def.Label} does not answer: {(ex.InnerException ?? ex).Message}", forwardToSentry: false);
        }

        // Send one channel (main or bg).
        //
        // Dedup state is only updated on successful I/O: the ContinueWith
        // continuations write the new value on success, or reset the cached
        // value on failure so the next frame retries. Both paths surface
        // exceptions in the console without blocking.
        private void SendChannel(Color color, bool isBackground,
                                 ref uint lastSentRgb, ref int lastSentBrightness)
        {
            ToRgb255(color, out byte r, out byte g, out byte b);
            uint packed = (uint)((r << 16) | (g << 8) | b);
            int brightnessPct = Math.Max(1, (int)(Math.Max(r, Math.Max(g, b)) * 100.0 / 255.0));

            bool changedRgb = packed != lastSentRgb;
            bool changedBright = brightnessPct != lastSentBrightness;

            if (changedRgb)
            {
                Task rgbTask = isBackground
                    ? _connection.SetBackgroundRgbAsync(r, g, b)
                    : _connection.SetRgbAsync(r, g, b);
                uint capturedPacked = packed;
                rgbTask.ContinueWith(t =>
                {
                    if (t.IsCompletedSuccessfully)
                    {
                        lock (_lock)
                        {
                            if (isBackground) _lastSentRgbBg    = capturedPacked;
                            else              _lastSentRgbMain   = capturedPacked;
                            _sendFaultSurfaced = false;
                        }
                    }
                    else
                    {
                        // Reset so the next frame retries rather than silently
                        // skipping a colour the bulb never received.
                        lock (_lock)
                        {
                            if (isBackground) _lastSentRgbBg    = uint.MaxValue;
                            else              _lastSentRgbMain   = uint.MaxValue;
                        }
                        SurfaceSendFault(t.Exception);
                    }
                }, TaskContinuationOptions.ExecuteSynchronously);
            }
            if (changedBright)
            {
                Task brightTask = isBackground
                    ? _connection.SetBackgroundBrightnessAsync(brightnessPct)
                    : _connection.SetBrightnessAsync(brightnessPct);
                int capturedBrightness = brightnessPct;
                brightTask.ContinueWith(t =>
                {
                    if (t.IsCompletedSuccessfully)
                    {
                        lock (_lock)
                        {
                            if (isBackground) _lastSentBrightnessBg   = capturedBrightness;
                            else              _lastSentBrightnessMain  = capturedBrightness;
                            _sendFaultSurfaced = false;
                        }
                    }
                    else
                    {
                        lock (_lock)
                        {
                            if (isBackground) _lastSentBrightnessBg   = -1;
                            else              _lastSentBrightnessMain  = -1;
                        }
                        SurfaceSendFault(t.Exception);
                    }
                }, TaskContinuationOptions.ExecuteSynchronously);
            }
        }

        #endregion
    }
}
