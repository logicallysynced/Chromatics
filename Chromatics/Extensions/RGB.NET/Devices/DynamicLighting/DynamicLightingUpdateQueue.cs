using Chromatics.Core;
using Chromatics.Enums;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.Collections.Generic;
using System.Threading;
using Windows.Devices.Lights;
using Color = RGB.NET.Core.Color;
using WinColor = Windows.UI.Color;

namespace Chromatics.Extensions.RGB.NET.Devices.DynamicLighting
{
    public class DynamicLightingUpdateQueue : OwnUpdateQueue
    {
        #region Properties & Fields

        private readonly DynamicLightingClientDefinition _def;
        private readonly LostControlNotice _notice;
        private readonly Lock _lock = new();
        // LedId → lamp index, set by DynamicLightingDevice after layout
        // construction. Not built here because the device is the only
        // place that knows about VirtualKey-based semantic mapping.
        private Dictionary<LedId, int> _ledIndexByLedId = new();

        // Per-lamp colour cache. Skips redundant SetSingleColor calls
        // when nothing changed for a lamp this frame.
        private byte[] _lampBytes;
        private int _lampCount;

        private bool _sendAll = true;
        private volatile bool _hasMissedFrames;

        // Reusable buffers for SetColorsForIndices to avoid per-frame
        // allocations on the update thread.
        private int[] _dirtyIndicesBuffer;
        private WinColor[] _dirtyColorsBuffer;

        #endregion

        #region Constructors

        public DynamicLightingUpdateQueue(DeviceUpdateLoop loop, DynamicLightingClientDefinition def, LostControlNotice notice)
            : base(loop)
        {
            _def = def;
            _notice = notice;
            _lampCount = def.LampArray?.LampCount ?? 0;
            _lampBytes = new byte[Math.Max(_lampCount, 1) * 3];
            _dirtyIndicesBuffer = new int[Math.Max(_lampCount, 1)];
            _dirtyColorsBuffer = new WinColor[Math.Max(_lampCount, 1)];
        }

        #endregion

        #region Lifecycle

        // Called by DynamicLightingDevice once layout has been built.
        // We don't construct the map here because the device is the only
        // layer that knows about VirtualKey-based semantic mapping vs
        // Custom1..N fallback.
        public void SetLedIndexMap(Dictionary<LedId, int> map)
        {
            lock (_lock)
            {
                _ledIndexByLedId = map ?? new Dictionary<LedId, int>();
            }
        }

        #endregion

        #region Update

        protected override bool Paint(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            lock (_lock)
            {
                if (IsSilent) return true;

                var lampArray = _def.LampArray;
                if (lampArray == null) return true;
                CheckControl();

                // Skip the entire frame when the OS has yielded our
                // device to a higher-priority owner (a foreground app
                // with the lighting AppExtension, or system overrides).
                // Without the IsEnabled gate every paint frame would
                // throw an unhandled COMException since the WinRT
                // surface refuses writes when our app isn't the
                // currently-allowed lighting client.
                //
                // IsConnected reports whether the underlying USB / BT
                // device is physically present; IsEnabled reports
                // whether Windows is currently letting us write to
                // it (foreground / background priority gate).
                if (!lampArray.IsConnected || !lampArray.IsEnabled)
                {
                    _hasMissedFrames = true;
                    return true;
                }

                if (_hasMissedFrames)
                {
                    RepaintAll();
                    return true;
                }

                try
                {
                    int dirtyCount = 0;
                    foreach (var (key, color) in changed)
                    {
                        if (!TryResolveLampIndex(key, out int idx)) continue;
                        if (idx < 0 || idx >= _lampCount) continue;

                        ToRgb255(color, out byte r, out byte g, out byte b);
                        int off = idx * 3;
                        if (!_sendAll && _lampBytes[off] == r && _lampBytes[off + 1] == g && _lampBytes[off + 2] == b) continue;

                        _lampBytes[off]     = r;
                        _lampBytes[off + 1] = g;
                        _lampBytes[off + 2] = b;

                        _dirtyIndicesBuffer[dirtyCount] = idx;
                        // WinRT Color.FromArgb takes (a, r, g, b) — alpha 255 since
                        // LampArray ignores alpha but the API still requires it.
                        _dirtyColorsBuffer[dirtyCount] = WinColor.FromArgb(255, r, g, b);
                        dirtyCount++;
                    }

                    if (dirtyCount == 0) return true;

                    // SetColorsForIndices applies all changed lamps in one
                    // WinRT call. Cheaper than N SetSingleColor calls
                    // (one IPC trip vs N), and the WinRT layer batches
                    // the underlying HID multi-update reports for us.
                    // The pre-allocated buffers are passed whole to avoid a
                    // per-frame slice allocation, so the tail beyond
                    // dirtyCount is padded with copies of entry 0. Leaving
                    // stale entries there instead would repaint a lamp with
                    // an OLDER colour whenever its position in the dirty
                    // ordering drops between frames.
                    for (int i = dirtyCount; i < _lampCount; i++)
                    {
                        _dirtyIndicesBuffer[i] = _dirtyIndicesBuffer[0];
                        _dirtyColorsBuffer[i] = _dirtyColorsBuffer[0];
                    }
                    lampArray.SetColorsForIndices(_dirtyColorsBuffer, _dirtyIndicesBuffer);
                    _sendAll = false;
                    return true;
                }
                catch (System.Runtime.InteropServices.COMException)
                {
                    // Windows handed the lights to another app mid-frame.
                    _hasMissedFrames = true;
                    return true;
                }
            }
        }

        // Nothing else would repaint a still colour once Windows lets us back in.
        protected override void KeepAlive()
        {
            CheckControl();
            if (_hasMissedFrames && _def.LampArray is { IsConnected: true, IsEnabled: true }) RepaintAll();
        }

        private void CheckControl()
        {
            if (_def.LampArray is { IsConnected: true } lampArray && _notice.Check(this, lampArray.IsEnabled))
                Logger.WriteConsole(LoggerTypes.Devices, "[DynamicLighting] Windows gave your lights to another app. To get them back, open Settings -> Personalization -> Dynamic Lighting -> Background light control in Windows and move Chromatics to the top.", forwardToSentry: false);
        }

        private void RepaintAll()
        {
            _hasMissedFrames = false;
            lock (_lock) _sendAll = true;
            RequestResend();
        }

        private bool TryResolveLampIndex(LedId key, out int idx)
        {
            return _ledIndexByLedId.TryGetValue(key, out idx);
        }

        #endregion
    }
}
