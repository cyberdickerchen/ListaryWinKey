using System;
using System.Diagnostics;
using System.Text;

namespace ListaryWinKey
{
    /// <summary>
    /// Recognises Listary 6's own windows by title. Checked against Listary 6.3;
    /// with other versions these simply never match and nothing special happens.
    /// </summary>
    internal static class ListaryWindows
    {
        public enum Kind { None, Launcher, FileSearch }

        private const string LauncherTitle = "LauncherSearchWindow";
        private const string FileSearchTitlePrefix = "File Search";

        /// <summary>Which Listary window, if any, is the active (foreground) window.</summary>
        public static Kind Foreground(out IntPtr window)
        {
            window = NativeMethods.GetForegroundWindow();
            if (window == IntPtr.Zero || !BelongsToListary(window))
                return Kind.None;

            var title = new StringBuilder(128);
            NativeMethods.GetWindowText(window, title, title.Capacity);
            string text = title.ToString();
            if (text == LauncherTitle)
                return Kind.Launcher;
            if (text.StartsWith(FileSearchTitlePrefix, StringComparison.Ordinal))
                return Kind.FileSearch;
            return Kind.None;
        }

        /// <summary>Asks a window to close and waits briefly until it has.</summary>
        public static void Close(IntPtr window, int timeoutMs)
        {
            NativeMethods.PostMessage(window, NativeMethods.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            var watch = Stopwatch.StartNew();
            while (NativeMethods.IsWindowVisible(window) && watch.ElapsedMilliseconds < timeoutMs)
                System.Threading.Thread.Sleep(15);
        }

        private static bool BelongsToListary(IntPtr window)
        {
            uint pid;
            NativeMethods.GetWindowThreadProcessId(window, out pid);
            try
            {
                using (Process process = Process.GetProcessById((int)pid))
                {
                    return string.Equals(process.ProcessName, "Listary", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (ArgumentException)
            {
                return false; // the process just exited
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }
}
