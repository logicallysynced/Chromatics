using Microsoft.Win32.SafeHandles;
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Chromatics.Helpers
{
    /// <summary>The control endpoint of a HID interface. HidSharp writes output reports to the interrupt endpoint, which some hardware ignores.</summary>
    public interface IHidControl : IDisposable
    {
        /// <exception cref="IOException">The device did not take it.</exception>
        void SetOutputReport(byte[] report);

        /// <summary>Asks for a report at once, without waiting for the device to send one.</summary>
        bool TryGetInputReport(byte[] report);
    }

    public sealed class HidControl : IHidControl
    {
        private readonly SafeFileHandle _handle;

        private HidControl(SafeFileHandle handle) => _handle = handle;

        /// <summary>Null if Windows does not allow it.</summary>
        public static HidControl TryOpen(string devicePath)
        {
            const uint readWrite = 0xC0000000, shareReadWrite = 3, openExisting = 3;
            var handle = CreateFileW(devicePath, readWrite, shareReadWrite, IntPtr.Zero, openExisting, 0, IntPtr.Zero);
            if (!handle.IsInvalid) return new HidControl(handle);

            handle.Dispose();
            return null;
        }

        public void SetOutputReport(byte[] report)
        {
            if (!HidD_SetOutputReport(_handle, report, (uint)report.Length))
                throw new IOException($"Windows error {Marshal.GetLastWin32Error()}");
        }

        public bool TryGetInputReport(byte[] report) => HidD_GetInputReport(_handle, report, (uint)report.Length);

        public void Dispose() => _handle.Dispose();

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern SafeFileHandle CreateFileW(
            string fileName, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool HidD_SetOutputReport(SafeFileHandle device, byte[] report, uint length);

        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool HidD_GetInputReport(SafeFileHandle device, byte[] report, uint length);
    }
}
