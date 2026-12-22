using System;
using System.Text;

namespace ListaryWinKey
{
    /// <summary>
    /// Detects a full-screen Remote Desktop window. Remote Desktop forwards the
    /// Windows key to the remote PC then, and would forward our hotkey as well:
    /// with ListaryWinKey on both PCs, the remote Listary would get it twice.
    /// </summary>
    internal static class RemoteDesktop
    {
        private const string WindowClass = "TscShellContainerClass"; // mstsc.exe

        // Rounding differences between monitors with different scaling.
        private const int TolerancePx = 2;

        // Reused, to keep the work in the hook callback small.
        private static readonly StringBuilder ClassName = new StringBuilder(64);

        /// <summary>Called from the hook callback, so only fast calls that never wait for the other window.</summary>
        public static bool HasKeyboard()
        {
            IntPtr window = NativeMethods.GetForegroundWindow();
            if (window == IntPtr.Zero)
                return false;

            ClassName.Length = 0;
            NativeMethods.GetClassName(window, ClassName, ClassName.Capacity);
            return ClassName.ToString() == WindowClass && IsFullScreen(window);
        }

        /// <summary>Whether a window covers the whole of its monitor (or several monitors).</summary>
        internal static bool IsFullScreen(IntPtr window)
        {
            NativeMethods.RECT rect;
            var info = new NativeMethods.MONITORINFO();
            info.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.MONITORINFO));
            IntPtr monitor = NativeMethods.MonitorFromWindow(window, NativeMethods.MONITOR_DEFAULTTONEAREST);
            if (!NativeMethods.GetWindowRect(window, out rect) || !NativeMethods.GetMonitorInfo(monitor, ref info))
                return false;

            return rect.Left <= info.rcMonitor.Left + TolerancePx
                && rect.Top <= info.rcMonitor.Top + TolerancePx
                && rect.Right >= info.rcMonitor.Right - TolerancePx
                && rect.Bottom >= info.rcMonitor.Bottom - TolerancePx;
        }
    }
}
