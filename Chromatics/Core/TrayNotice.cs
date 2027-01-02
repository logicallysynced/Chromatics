#nullable enable
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Chromatics.Core;

/// <summary>
/// Shows a Windows notification that runs an action when the user clicks it.
/// Call it on the UI thread, which delivers the click.
/// </summary>
/// <remarks>
/// Avalonia's tray icon has no notifications, and the newer Windows ones do not
/// report clicks to an app that runs as administrator. So this adds a hidden
/// tray icon of its own. The notification goes away with the icon.
/// </remarks>
public sealed class TrayNotice : IDisposable
{
    private const int Clicked = 0x0405;
    private const uint CallbackMessage = 0x8001;
    private const uint Add = 0, Modify = 1, Delete = 2;
    private const uint HasMessage = 0x1, HasIcon = 0x2, HasState = 0x8, HasInfo = 0x10;
    private const uint Hidden = 0x1;
    private const uint UserIcon = 0x4, LargeIcon = 0x20;

    private readonly Action _onClick;
    private readonly WndProc _wndProc;
    private readonly string _className = $"ChromaticsNotice{Guid.NewGuid():N}";
    private readonly IntPtr _window, _largeIcon, _smallIcon;
    private bool _isDisposed;

    public TrayNotice(string title, string text, Action onClick)
    {
        _onClick = onClick;
        _wndProc = OnMessage;

        var windowClass = new WindowClass { WndProc = _wndProc, ClassName = _className, Instance = GetModuleHandle(null) };
        if (RegisterClass(ref windowClass) == 0) throw new Win32Exception();
        _window = CreateWindowEx(0, _className, "", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, windowClass.Instance, IntPtr.Zero);
        if (_window == IntPtr.Zero) throw new Win32Exception();

        if (Environment.ProcessPath is { } exe) ExtractIconEx(exe, 0, out _largeIcon, out _smallIcon, 1);

        var icon = Icon(HasMessage | HasIcon | HasState);
        icon.Message = CallbackMessage;
        icon.Small = _smallIcon;
        icon.State = icon.StateMask = Hidden;
        var notice = Icon(HasInfo);
        notice.Title = Shorten(title, 63);
        notice.Text = Shorten(text, 255);
        notice.InfoFlags = _largeIcon == IntPtr.Zero ? 0 : UserIcon | LargeIcon;
        notice.Large = _largeIcon;

        if (Shell_NotifyIcon(Add, ref icon) && Shell_NotifyIcon(Modify, ref notice)) return;
        Dispose();
        throw new InvalidOperationException("Windows did not accept the notification.");
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        var icon = Icon(0);
        Shell_NotifyIcon(Delete, ref icon);
        DestroyWindow(_window);
        UnregisterClass(_className, GetModuleHandle(null));
        if (_largeIcon != IntPtr.Zero) DestroyIcon(_largeIcon);
        if (_smallIcon != IntPtr.Zero) DestroyIcon(_smallIcon);
    }

    private IntPtr OnMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam)
    {
        if (message != CallbackMessage) return DefWindowProc(window, message, wParam, lParam);
        if ((lParam.ToInt64() & 0xFFFF) == Clicked) _onClick();
        return IntPtr.Zero;
    }

    private NotifyIcon Icon(uint flags) => new()
    {
        Size = (uint)Marshal.SizeOf<NotifyIcon>(), Window = _window, Id = 1, Flags = flags, Tip = "", Text = "", Title = "",
    };

    private static string Shorten(string text, int length) => text.Length <= length ? text : text[..length];

    private delegate IntPtr WndProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        public uint Style;
        public WndProc WndProc;
        public int ClassExtra, WindowExtra;
        public IntPtr Instance, Icon, Cursor, Background;
        public string? MenuName;
        public string ClassName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIcon
    {
        public uint Size;
        public IntPtr Window;
        public uint Id, Flags, Message;
        public IntPtr Small;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Text;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Title;
        public uint InfoFlags;
        public Guid Guid;
        public IntPtr Large;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClass(ref WindowClass windowClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterClass(string className, IntPtr instance);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(uint exStyle, string className, string name, uint style, int x, int y, int width, int height,
        IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(IntPtr window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? name);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Shell_NotifyIcon(uint message, ref NotifyIcon icon);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconEx(string file, int index, out IntPtr large, out IntPtr small, uint count);
}
