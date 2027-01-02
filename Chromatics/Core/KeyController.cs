using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Chromatics.Core
{
    /// <summary>
    /// Tracks Ctrl, Shift and Alt with a global keyboard hook, so the state is
    /// known while the game has focus.
    /// </summary>
    public static class KeyController
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_QUIT        = 0x0012;
        private const int WM_KEYDOWN     = 0x0100;
        private const int WM_KEYUP       = 0x0101;
        private const int WM_SYSKEYDOWN  = 0x0104;
        private const int WM_SYSKEYUP    = 0x0105;
        private const int VK_LSHIFT      = 0xA0;
        private const int VK_RSHIFT      = 0xA1;
        private const int VK_LCONTROL    = 0xA2;
        private const int VK_RCONTROL    = 0xA3;
        private const int VK_LMENU       = 0xA4;  // left Alt
        private const int VK_RMENU       = 0xA5;  // right Alt
        private const int VK_SHIFT       = 0x10;  // either Shift, for state reads
        private const int VK_CONTROL     = 0x11;
        private const int VK_MENU        = 0x12;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern int GetMessage(out Message message, IntPtr window, uint first, uint last);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PeekMessage(out Message message, IntPtr window, uint first, uint last, uint remove);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostThreadMessage(uint thread, uint message, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct Message
        {
            public IntPtr Window;
            public uint Id;
            public IntPtr WParam;
            public IntPtr LParam;
            public uint Time;
            public int X;
            public int Y;
        }

        // Long enough for every program with a hook to have seen a key.
        private static readonly TimeSpan _blindAfter = TimeSpan.FromMilliseconds(500);

        // A field, because the garbage collector would free the delegate otherwise.
        private static readonly LowLevelKeyboardProc _hookCallback = HookCallback;
        private static readonly Lock _gate = new();
        private static Thread _thread;
        private static uint _threadId;
        private static volatile IntPtr _hookId = IntPtr.Zero;

        // One bit for each side, so that letting go of one Shift leaves the other held.
        private static volatile int _held;
        private static long _mismatchSince;
        private static long _staleSince;
        private static readonly Lock _heldLock = new();

        /// <summary>Installs the keyboard hook. Can be called on any thread.</summary>
        /// <remarks>
        /// Windows calls the hook through the message loop of the thread that
        /// installed it, and every key press on the PC waits for the answer. On the
        /// UI thread a busy window would delay typing in the game.
        /// </remarks>
        public static void Setup()
        {
            lock (_gate)
            {
                if (_thread is { IsAlive: true }) return;

                using var ready = new ManualResetEventSlim();
                _thread = new Thread(() => Run(ready))
                {
                    IsBackground = true,
                    Name = "Keyboard hook",
                    Priority = ThreadPriority.AboveNormal,
                };
                _thread.Start();
                ready.Wait();
            }
        }

        public static void Stop()
        {
            lock (_gate)
            {
                if (_thread == null) return;

                // Windows gives the id of a thread that ended to another one.
                if (_thread.IsAlive) PostThreadMessage(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
                _thread.Join(TimeSpan.FromSeconds(2));
                _thread = null;
            }
        }

        private static void Run(ManualResetEventSlim ready)
        {
            _threadId = GetCurrentThreadId();
            // Creates the message queue. Stop could post to nothing otherwise.
            PeekMessage(out _, IntPtr.Zero, 0, 0, 0);

            _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _hookCallback, GetModuleHandle(null), 0);
            var error = Marshal.GetLastWin32Error();
            bool installed = _hookId != IntPtr.Zero;
            ready.Set();

            if (!installed)
            {
                Logger.WriteConsole(Enums.LoggerTypes.Error,
                    $"Windows refused the keyboard hook (error {error}). Hotbar keybinds that use Ctrl, Alt or Shift will not light up. Restarting Chromatics usually clears this.",
                    forwardToSentry: false);
                return;
            }

            while (GetMessage(out _, IntPtr.Zero, 0, 0) > 0) { }

            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
            _held = 0;
        }

        public static bool IsCtrlPressed()  => IsHeld(_held, VK_LCONTROL, VK_RCONTROL);
        public static bool IsShiftPressed() => IsHeld(_held, VK_LSHIFT, VK_RSHIFT);
        public static bool IsAltPressed()   => IsHeld(_held, VK_LMENU, VK_RMENU);

        private static int Bit(int virtualKey) => virtualKey is >= VK_LSHIFT and <= VK_RMENU ? 1 << (virtualKey - VK_LSHIFT) : 0;

        internal static bool IsHeld(int held, int left, int right) => (held & (Bit(left) | Bit(right))) != 0;

        internal static int Update(int held, int virtualKey, bool down) =>
            down ? held | Bit(virtualKey) : held & ~Bit(virtualKey);

        /// <summary>The held modifiers, without those that are up again.</summary>
        internal static int StillHeld(int held, Func<int, bool> isDown)
        {
            for (var key = VK_LSHIFT; key <= VK_RMENU; key++)
                if ((held & Bit(key)) != 0 && !isDown(key)) held = Update(held, key, false);
            return held;
        }

        // The sign-in screen and the prompt for administrator rights keep the key
        // release to themselves, and the modifier would stay held for good.
        private static void ForgetReleasedKeys()
        {
            var held = _held;
            if (StillHeld(held, IsPhysicallyDown) == held)
            {
                _staleSince = 0;
                return;
            }

            if (_staleSince == 0) _staleSince = Stopwatch.GetTimestamp();
            if (Stopwatch.GetElapsedTime(_staleSince) < _blindAfter) return;

            lock (_heldLock) _held = StillHeld(_held, IsPhysicallyDown);
            _staleSince = 0;
        }

        /// <summary>
        /// True when Windows has reported a held modifier for a while and the hook
        /// never saw it. Windows drops a slow hook without a word, and hides keys
        /// from an app with fewer rights than the game.
        /// </summary>
        public static bool IsHookBlind()
        {
            if (_hookId == IntPtr.Zero) return false;   // reported when it was installed

            ForgetReleasedKeys();
            bool mismatch = (IsPhysicallyDown(VK_CONTROL) && !IsCtrlPressed())
                || (IsPhysicallyDown(VK_SHIFT) && !IsShiftPressed())
                || (IsPhysicallyDown(VK_MENU) && !IsAltPressed());
            if (!mismatch)
            {
                _mismatchSince = 0;
                return false;
            }

            // The hook hears about a key before or after Windows updates its state.
            if (_mismatchSince == 0) _mismatchSince = Stopwatch.GetTimestamp();
            return Stopwatch.GetElapsedTime(_mismatchSince) >= _blindAfter;
        }

        private static bool IsPhysicallyDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                var key = Marshal.ReadInt32(lParam);
                if (Bit(key) != 0) lock (_heldLock) _held = Update(_held, key, wParam is WM_KEYDOWN or WM_SYSKEYDOWN);
            }
            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }
    }
}
