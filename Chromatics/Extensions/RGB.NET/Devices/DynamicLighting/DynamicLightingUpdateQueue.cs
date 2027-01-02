using Chromatics.Core;
using Chromatics.Enums;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using WinColor = Windows.UI.Color;

namespace Chromatics.Extensions.RGB.NET.Devices.DynamicLighting
{
    public class DynamicLightingUpdateQueue : OwnUpdateQueue
    {
        private static readonly WinColor _black = WinColor.FromArgb(255, 0, 0, 0);

        private readonly ILamps _lamps;
        private readonly LostControlNotice _notice;
        private readonly Lock _lock = new();

        // Reused, because frames come 30 times a second.
        private readonly int[] _indices;
        private readonly WinColor[] _colors;

        private Dictionary<LedId, int> _lampOfLed = [];
        private volatile bool _hasMissedFrames;

        public DynamicLightingUpdateQueue(DeviceUpdateLoop loop, DynamicLightingClientDefinition def, LostControlNotice notice)
            : base(loop)
        {
            _lamps = def.Lamps;
            _notice = notice;
            _indices = new int[_lamps.Count];
            _colors = new WinColor[_lamps.Count];
        }

        private bool IsOurs => _lamps.IsConnected && _lamps.IsEnabled;

        /// <summary>Called once the device knows which lamp belongs to which key.</summary>
        public void SetLedIndexMap(Dictionary<LedId, int> map)
        {
            lock (_lock) _lampOfLed = map;
        }

        // Windows cannot say what the lamps showed.
        protected override Task<bool> ShowOriginalAsync() => Task.Run(() =>
        {
            lock (_lock)
            {
                if (!IsSilent) return false;
                if (!IsOurs) return true;

                for (var i = 0; i < _indices.Length; i++) (_indices[i], _colors[i]) = (i, _black);
                try { _lamps.Show(_colors, _indices); }
                catch (COMException) { /* another app has them */ }
                return true;
            }
        });

        protected override bool Paint(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            lock (_lock)
            {
                if (IsSilent) return true;
                CheckControl();

                // Windows ignores or refuses colours while another app has the lamps.
                if (!IsOurs)
                {
                    _hasMissedFrames = true;
                    return true;
                }

                if (_hasMissedFrames)
                {
                    RepaintAll();
                    return true;
                }

                var count = 0;
                foreach (var (key, color) in changed)
                {
                    if (!_lampOfLed.TryGetValue(key, out var lamp)) continue;

                    ToRgb255(color, out var r, out var g, out var b);
                    (_indices[count], _colors[count]) = (lamp, WinColor.FromArgb(255, r, g, b));
                    count++;
                }
                if (count == 0) return true;

                // The call takes whole arrays. The rest repeats the first lamp, or
                // entries of an older frame would paint their old colours again.
                _indices.AsSpan(count).Fill(_indices[0]);
                _colors.AsSpan(count).Fill(_colors[0]);

                try { _lamps.Show(_colors, _indices); }
                catch (COMException)
                {
                    // Windows gave the lamps to another app in the middle of the frame.
                    _hasMissedFrames = true;
                }
                return true;
            }
        }

        // Nothing else would repaint a still colour once Windows lets us back in.
        protected override void KeepAlive()
        {
            CheckControl();
            if (_hasMissedFrames && IsOurs) RepaintAll();
        }

        private void CheckControl()
        {
            if (_lamps.IsConnected && _notice.Check(this, _lamps.IsEnabled))
                Logger.WriteConsole(LoggerTypes.Devices, "[DynamicLighting] Windows gave your lights to another app. To get them back, open Settings -> Personalization -> Dynamic Lighting -> Background light control in Windows and move Chromatics to the top.", forwardToSentry: false);
        }

        private void RepaintAll()
        {
            _hasMissedFrames = false;
            RequestResend();
        }
    }
}
