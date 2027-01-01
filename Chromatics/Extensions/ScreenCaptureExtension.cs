using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

namespace Chromatics.Extensions
{
    /// <summary>
    /// Samples the FFXIV game window on a background thread and produces a
    /// horizontal colour breakdown for ambient base-layer lighting.
    /// Falls back to the primary monitor when FFXIV is not running.
    /// </summary>
    public sealed class ScreenCaptureExtension : IDisposable
    {
        // Pixels whose R, G AND B are all below this threshold are treated as
        // near-black (UI overlays, letterboxes) and excluded from the average.
        private const int DarkPixelLimit = 30;

        // Sample every Nth pixel in each direction — balances accuracy vs speed.
        private const int PixelSampleStride = 8;

        // Number of horizontal colour bands sampled left→right across the frame.
        // 16 gives roughly one sample per keyboard column on a full-size layout.
        public const int HorizontalSampleCount = 16;

        private const int RefreshIntervalMs = 200;
        private const string FfxivWindowClass = "FFXIVGAME";

        private readonly Func<ScreenColor> _capture;
        private readonly int _idleMs;
        private readonly Lock _lock = new();
        private bool _isRunning;
        private bool _disposed;
        private long _lastAskedMs;
        private ScreenColor _latest;

        public ScreenCaptureExtension() : this(CaptureOnce, TimeSpan.FromSeconds(5)) { }

        /// <summary>For tests, which must not read the screen.</summary>
        public ScreenCaptureExtension(Func<ScreenColor> capture, TimeSpan idle)
        {
            _capture = capture;
            _idleMs = (int)idle.TotalMilliseconds;
        }

        // ── Win32 ──────────────────────────────────────────────────────────

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);
        private const int SM_CXSCREEN = 0;
        private const int SM_CYSCREEN = 1;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        // ── Lifecycle ──────────────────────────────────────────────────────

        /// <summary>
        /// The latest sample, or null before the first one. Asking starts the
        /// capture, and it ends by itself when nobody has asked for a while. So
        /// several layers can share it, and none has to say that it is done.
        /// </summary>
        public ScreenColor GetScreenColours()
        {
            lock (_lock)
            {
                if (_disposed) return null;

                _lastAskedMs = Environment.TickCount64;
                if (!_isRunning)
                {
                    _isRunning = true;
                    new Thread(CaptureLoop) { IsBackground = true, Name = "ScreenCaptureExtension" }.Start();
                }

                return _latest;
            }
        }

        public void Dispose()
        {
            lock (_lock) _disposed = true;
        }

        // ── Capture loop ───────────────────────────────────────────────────

        private void CaptureLoop()
        {
            while (true)
            {
                ScreenColor sample = null;
                try
                {
                    sample = _capture();
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"ScreenCaptureExtension analyze failed: {ex.Message}");
                }

                lock (_lock)
                {
                    if (sample != null) _latest = sample;
                    if (_disposed || Environment.TickCount64 - _lastAskedMs > _idleMs)
                    {
                        _latest = null;
                        _isRunning = false;
                        return;
                    }
                }

                Thread.Sleep(RefreshIntervalMs);
            }
        }

        private static ScreenColor CaptureOnce()
        {
            var (bmp, isGameWindow) = CaptureTarget();
            if (bmp == null) return null;

            using (bmp)
            {
                var (main, columns) = SampleBitmap(bmp, HorizontalSampleCount);
                return new ScreenColor
                {
                    MainColor         = main,
                    HorizontalSamples = columns,
                    GameWindowActive  = isGameWindow,
                };
            }
        }

        // ── Window / screen capture ────────────────────────────────────────

        private static (Bitmap bmp, bool isGame) CaptureTarget()
        {
            var hwnd = FindWindow(FfxivWindowClass, null);
            if (hwnd != IntPtr.Zero && GetClientRect(hwnd, out var cr))
            {
                int w = cr.Right  - cr.Left;
                int h = cr.Bottom - cr.Top;
                if (w > 0 && h > 0)
                {
                    var origin = new POINT { X = 0, Y = 0 };
                    ClientToScreen(hwnd, ref origin);
                    var bmp = new Bitmap(w, h);
                    try
                    {
                        using var g = Graphics.FromImage(bmp);
                        g.CopyFromScreen(origin.X, origin.Y, 0, 0, new Size(w, h));
                        return (bmp, true);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"ScreenCaptureExtension screenshot failed: {ex.Message}");
                        bmp.Dispose();
                    }
                }
            }

            // Fall back to primary monitor
            int sw = GetSystemMetrics(SM_CXSCREEN);
            int sh = GetSystemMetrics(SM_CYSCREEN);
            if (sw <= 0 || sh <= 0) return (null, false);

            var fallback = new Bitmap(sw, sh);
            try
            {
                using var g = Graphics.FromImage(fallback);
                g.CopyFromScreen(0, 0, 0, 0, new Size(sw, sh));
                return (fallback, false);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"ScreenCaptureExtension screenshot failed: {ex.Message}");
                fallback.Dispose();
                return (null, false);
            }
        }

        // ── Pixel sampling ─────────────────────────────────────────────────

        // One LockBits pass over the full bitmap; computes the overall average
        // colour AND per-column averages for the horizontal gradient in a single
        // sweep so we only pay the lock/unlock cost once per frame.
        private static unsafe (Color main, Color[] columns) SampleBitmap(Bitmap bmp, int columnCount)
        {
            var data = bmp.LockBits(
                new Rectangle(0, 0, bmp.Width, bmp.Height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppArgb);

            try
            {
                int w           = data.Width;
                int h           = data.Height;
                int stride      = data.Stride;
                int colWidth    = Math.Max(1, w / columnCount);

                var colR   = new long[columnCount];
                var colG   = new long[columnCount];
                var colB   = new long[columnCount];
                var colCnt = new int[columnCount];
                long totR = 0, totG = 0, totB = 0;
                int  totCnt = 0;

                byte* scan0 = (byte*)data.Scan0;

                for (int row = 0; row < h; row += PixelSampleStride)
                {
                    byte* rowPtr = scan0 + row * stride;
                    for (int col = 0; col < w; col += PixelSampleStride)
                    {
                        // Format32bppArgb layout per pixel: B G R A
                        byte* px = rowPtr + col * 4;
                        byte b = px[0], g = px[1], r = px[2];

                        if (r < DarkPixelLimit && g < DarkPixelLimit && b < DarkPixelLimit)
                            continue;

                        int seg = Math.Min(col / colWidth, columnCount - 1);
                        colR[seg] += r; colG[seg] += g; colB[seg] += b;
                        colCnt[seg]++;
                        totR += r; totG += g; totB += b;
                        totCnt++;
                    }
                }

                var columns = new Color[columnCount];
                for (int i = 0; i < columnCount; i++)
                {
                    int c = colCnt[i];
                    columns[i] = c > 0
                        ? BoostSaturation(Color.FromArgb((int)(colR[i] / c), (int)(colG[i] / c), (int)(colB[i] / c)), 2.0f)
                        : Color.Black;
                }

                var main = totCnt > 0
                    ? BoostSaturation(Color.FromArgb((int)(totR / totCnt), (int)(totG / totCnt), (int)(totB / totCnt)), 2.0f)
                    : Color.Black;

                return (main, columns);
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }

        // ── Colour helpers ─────────────────────────────────────────────────

        // Converts RGB to HSL, multiplies S by boost (clamped to 1), returns RGB.
        // Achromatic colours (S == 0) pass through unchanged.
        private static Color BoostSaturation(Color color, float boost)
        {
            float r = color.R / 255f, g = color.G / 255f, b = color.B / 255f;
            float max = MathF.Max(r, MathF.Max(g, b));
            float min = MathF.Min(r, MathF.Min(g, b));
            float delta = max - min;
            float l = (max + min) / 2f;

            if (delta < 0.001f) return color;

            float s = Math.Min(1f, (l < 0.5f ? delta / (max + min) : delta / (2f - max - min)) * boost);

            float h;
            if (max == r)      h = (g - b) / delta + (g < b ? 6f : 0f);
            else if (max == g) h = (b - r) / delta + 2f;
            else               h = (r - g) / delta + 4f;
            h /= 6f;

            float q = l < 0.5f ? l * (1f + s) : l + s - l * s;
            float p = 2f * l - q;

            int nr = (int)(HueToRgb(p, q, h + 1f / 3f) * 255f + 0.5f);
            int ng = (int)(HueToRgb(p, q, h)           * 255f + 0.5f);
            int nb = (int)(HueToRgb(p, q, h - 1f / 3f) * 255f + 0.5f);
            return Color.FromArgb(Math.Clamp(nr, 0, 255), Math.Clamp(ng, 0, 255), Math.Clamp(nb, 0, 255));
        }

        private static float HueToRgb(float p, float q, float t)
        {
            if (t < 0f) t += 1f;
            if (t > 1f) t -= 1f;
            if (t < 1f / 6f) return p + (q - p) * 6f * t;
            if (t < 1f / 2f) return q;
            if (t < 2f / 3f) return p + (q - p) * (2f / 3f - t) * 6f;
            return p;
        }

        // ── Result type ────────────────────────────────────────────────────

        public sealed class ScreenColor
        {
            /// <summary>Average of all non-dark pixels across the whole frame.</summary>
            public Color MainColor { get; set; }

            /// <summary>
            /// Left-to-right horizontal colour samples (length == HorizontalSampleCount).
            /// Index 0 = left edge, last index = right edge.
            /// </summary>
            public Color[] HorizontalSamples { get; set; }

            /// <summary>True when the source was the FFXIV window; false for the fallback monitor capture.</summary>
            public bool GameWindowActive { get; set; }
        }
    }
}
