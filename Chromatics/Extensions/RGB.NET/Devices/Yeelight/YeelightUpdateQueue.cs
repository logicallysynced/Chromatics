using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET.Devices.Yeelight.Protocol;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.Diagnostics;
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

        // Switching on and putting back both take several commands. Mixed up, the
        // light would end on the wrong colour.
        private readonly SemaphoreSlim _switching = new(1, 1);

        // Whether the light may show something else than the user last chose.
        private volatile bool _isTaken;

        // Latches after the first failed send is surfaced so a bulb that
        // stays unreachable doesn't repeat the device error every retry
        // interval. Cleared by the next successful send.
        private bool _sendFaultSurfaced;

        // Same-frame dedup so a static layer doesn't pelt the bulb with
        // identical set_rgb commands. Per-channel because main and bg
        // are independent destinations. The colour is at full brightness.
        private uint _lastSentRgbMain = uint.MaxValue;
        private int _lastSentBrightnessMain = -1;
        private uint _lastSentRgbBg = uint.MaxValue;
        private int _lastSentBrightnessBg = -1;

        // A frame sets a colour and a brightness for each light. Putting one
        // back takes a power command as well, and there has to be room for that.
        private readonly int _commandsPerFrame;
        private TimeSpan? _pace;
        #endregion

        #region Constructors

        /// <param name="original">What the light showed before Chromatics. Null if it did not tell.</param>
        public YeelightUpdateQueue(DeviceUpdateLoop loop, YeelightClientDefinition def, YeelightConnection connection, YeelightOriginalState original)
            : base(loop)
        {
            _def = def;
            _connection = connection;
            _original = original;
            _commandsPerFrame = (def.HasBackgroundLight ? 2 : 1) * (2 + 3);
            connection.WatchForLoss(OnLost);
        }

        #endregion

        #region Methods

        /// <summary>Sets how long to wait until the next frame.</summary>
        public Action<TimeSpan?> SetPace { get; set; } = _ => { };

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
            lock (_lock) WaitFor(TimeSpan.Zero, 0);
            RequestResend();
        }

        /// <summary>A light that is off refuses every colour, so the last one goes out again.</summary>
        public async Task SwitchOnAsync()
        {
            await _switching.WaitAsync().ConfigureAwait(false);
            try
            {
                if (IsSilent) return;

                _isTaken = true;
                await _connection.SetPowerAsync(true).ConfigureAwait(false);
                if (_def.HasBackgroundLight) await _connection.SetBackgroundPowerAsync(true).ConfigureAwait(false);
                ResetCache();
                RequestResend();
            }
            finally { _switching.Release(); }
        }

        /// <summary>
        /// Shows what the light showed before Chromatics, and switches it off if it
        /// was off. Does nothing to a light that is already put back, because the
        /// user can have chosen another colour since.
        /// </summary>
        public async Task RestoreAsync()
        {
            await _switching.WaitAsync().ConfigureAwait(false);
            try
            {
                if (_original == null || IsLost || !_isTaken) return;

                if (!await PutBackAsync(_original.Main, isBackground: false).ConfigureAwait(false)) return;
                if (_original.Background is { } background && !await PutBackAsync(background, isBackground: true).ConfigureAwait(false)) return;
                _isTaken = false;

                // The connection can close right after this, and a bulb may drop
                // what it has not read by then.
                await Task.Delay(100).ConfigureAwait(false);
            }
            finally { _switching.Release(); }
        }

        // False once the user turned the light on again, so Chromatics is painting.
        private async Task<bool> PutBackAsync(YeelightLightState state, bool isBackground)
        {
            if (!IsSilent) return false;
            await _connection.ShowAsync(state, isBackground).ConfigureAwait(false);

            if (!IsSilent) return false;
            if (!state.IsOn) await (isBackground ? _connection.SetBackgroundPowerAsync(false) : _connection.SetPowerAsync(false)).ConfigureAwait(false);
            return true;
        }

        protected override bool Paint(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            lock (_lock)
            {
                if (IsSilent) return true;
                var start = Stopwatch.GetTimestamp();

                // The light would ignore this frame. The newest colours go out once it listens again.
                if (_connection.GetDelay(_commandsPerFrame) is { Ticks: > 0 } delay)
                {
                    WaitFor(delay, start);
                    RequestResend();
                    return true;
                }

                _isTaken = true;

                // One colour per channel, the brightest if several LEDs share one.
                Color? mainColor = null;
                Color? bgColor = null;
                PickPerChannelColors(changed, ref mainColor, ref bgColor);

                if (mainColor is { } main) SendChannel(main, isBackground: false, ref _lastSentRgbMain, ref _lastSentBrightnessMain);
                if (bgColor is { } background) SendChannel(background, isBackground: true, ref _lastSentRgbBg, ref _lastSentBrightnessBg);
                WaitFor(_connection.GetDelay(_commandsPerFrame), start);
                return true;
            }
        }

        // RGB.NET counts from the start of the last frame, and not at all from a
        // change of the same value, which would only wake it.
        private void WaitFor(TimeSpan delay, long start)
        {
            TimeSpan? pace = delay > TimeSpan.Zero && !IsLost ? delay + Stopwatch.GetElapsedTime(start) : null;
            if (pace == _pace) return;
            _pace = pace;
            SetPace(pace);
        }

        // In Music Mode a light switches itself off after about five minutes
        // without a command. Repeating the last colour keeps it on. A colour
        // that did not arrive is unknown here and goes out again in full.
        protected override void KeepAlive()
        {
            uint last;
            int brightness;
            lock (_lock) (last, brightness) = (_lastSentRgbMain, _lastSentBrightnessMain);
            if (brightness < 0)
            {
                RequestResend();
                return;
            }

            // A light that was black from the start got no colour yet.
            var repeat = last == uint.MaxValue ? _connection.SetBrightnessAsync(brightness) : _connection.SetRgbAsync((byte)(last >> 16), (byte)(last >> 8), (byte)last);
            repeat.ContinueWith(t =>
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
            int max = Math.Max(r, Math.Max(g, b));
            int brightnessPct = Math.Max(1, (int)(max * 100.0 / 255.0));

            // At full brightness, so a colour that only fades is one command.
            // Black has no colour. The last one stays, at the lowest brightness.
            if (max > 0) (r, g, b) = (Scale(r, max), Scale(g, max), Scale(b, max));
            uint packed = max > 0 ? (uint)((r << 16) | (g << 8) | b) : lastSentRgb;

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

        private static byte Scale(int value, int max) => (byte)((value * 255 + max / 2) / max);

        #endregion
    }
}
