using Chromatics.Extensions.RGB.NET;
using Chromatics.Helpers;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System;
using System.Threading;

namespace Chromatics.Core
{
    // Blinks one light, above every layer and effect. They keep running
    // underneath, so taking the group away shows them again.
    public sealed class LightIdentifier : IDisposable
    {
        private static readonly TimeSpan HalfBlink = TimeSpan.FromMilliseconds(400);

        private readonly Lock _lock = new();
        private readonly RGBSurface _surface;
        private readonly Timer _timer;
        private EffectLedGroup _group;
        private SolidColorBrush _brush;
        private bool _isLit;

        public LightIdentifier(RGBSurface surface)
        {
            _surface = surface;
            _timer = new Timer(_ => Toggle());
        }

        /// <summary>Blinks this light instead of the one before. False if there is none.</summary>
        public bool Blink(Led led)
        {
            lock (_lock)
            {
                Stop();
                if (led == null) return false;

                _isLit = true;
                _brush = new SolidColorBrush(FlashColor());
                _group = new EffectLedGroup(_surface, [led]) { ZIndex = int.MaxValue, Brush = _brush };
                _timer.Change(HalfBlink, HalfBlink);
                return true;
            }
        }

        public void Stop()
        {
            lock (_lock)
            {
                _timer.Change(Timeout.Infinite, Timeout.Infinite);
                _group?.Detach();
                _group = null;
                _brush = null;
            }
        }

        internal void Toggle()
        {
            lock (_lock)
            {
                if (_brush == null) return;
                _isLit = !_isLit;
                _brush.Color = _isLit ? FlashColor() : Rgb.Of(0, 0, 0);
            }
        }

        private static Color FlashColor() => ColorHelper.ColorToRGBColor(RGBController.GetActivePalette().IdentifyFlash.Color);

        public void Dispose()
        {
            Stop();
            _timer.Dispose();
        }
    }
}
