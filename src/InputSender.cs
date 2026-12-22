using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace ListaryWinKey
{
    /// <summary>
    /// Sends the Listary hotkey on a dedicated thread, so the keyboard hook
    /// callback returns immediately.
    /// </summary>
    internal sealed class InputSender : IDisposable
    {
        // An unassigned virtual key. Pressing it between Win-down and Win-up
        // stops Windows from opening the Start menu (same trick AutoHotkey uses).
        private const ushort MaskVk = 0xE8;

        // A Win press this soon after one that switched Listary's launcher to
        // File Search, with nothing typed in between, closes File Search again
        // and brings the launcher back.
        private const int FileSearchUndoMs = 5000;

        private readonly Hotkey hotkey;
        private readonly Thread thread;
        private readonly AutoResetEvent signal = new AutoResetEvent(false);
        private int pendingLeft;  // 1 if this Win key's release is held back
        private int pendingRight;
        private int pendingKeyCount;
        private volatile bool stopping;

        // Only touched on the sender thread.
        private bool fileSearchJustOpened;
        private int fileSearchOpenedTick;
        private int keyCountAtFileSearch;

        public InputSender(Hotkey hotkey)
        {
            this.hotkey = hotkey;
            thread = new Thread(Loop);
            thread.IsBackground = true;
            thread.Name = "InputSender";
            thread.Priority = ThreadPriority.Highest;
            thread.Start();
        }

        /// <summary>Called from the hook when a Win key was tapped and its key-up held back.</summary>
        public void Request(int winVk, int keyCount)
        {
            Volatile.Write(ref pendingKeyCount, keyCount);
            if (winVk == NativeMethods.VK_LWIN)
                Interlocked.Exchange(ref pendingLeft, 1);
            else
                Interlocked.Exchange(ref pendingRight, 1);
            signal.Set();
        }

        public void Dispose()
        {
            stopping = true;
            signal.Set();
            thread.Join(1000);
            signal.Dispose();
        }

        private void Loop()
        {
            while (true)
            {
                signal.WaitOne();
                if (stopping)
                    return;
                // Both can be pending if they were tapped while a previous send
                // was still busy; each held-back release must be sent.
                bool left = Interlocked.Exchange(ref pendingLeft, 0) != 0;
                bool right = Interlocked.Exchange(ref pendingRight, 0) != 0;
                if (left || right)
                    Send(left, right, Volatile.Read(ref pendingKeyCount));
            }
        }

        private void Send(bool left, bool right, int keyCount)
        {
            // 1. Mask key, then release the Win key the hook held back.
            var releases = new List<NativeMethods.INPUT>();
            if (left)
                releases.Add(Key(NativeMethods.VK_LWIN, true));
            if (right)
                releases.Add(Key(NativeMethods.VK_RWIN, true));
            var first = new List<NativeMethods.INPUT> { Key(MaskVk, false), Key(MaskVk, true) };
            first.AddRange(releases);
            if (!SendBatch(first.ToArray()))
            {
                // Never leave Windows thinking the Win key is still held.
                SendBatch(releases.ToArray());
                return;
            }

            // 2. Listary 6 switches its launcher to File Search when the hotkey
            // is pressed while the launcher is open. Remember when that happens,
            // so a quick further press can undo it.
            IntPtr window;
            ListaryWindows.Kind active = ListaryWindows.Foreground(out window);

            bool undoFileSearch = fileSearchJustOpened
                && active == ListaryWindows.Kind.FileSearch
                && keyCount == keyCountAtFileSearch
                && unchecked(Environment.TickCount - fileSearchOpenedTick) <= FileSearchUndoMs;

            fileSearchJustOpened = active == ListaryWindows.Kind.Launcher;
            fileSearchOpenedTick = Environment.TickCount;
            keyCountAtFileSearch = keyCount;

            if (undoFileSearch)
                ListaryWindows.Close(window, 500);

            // 3. The Listary hotkey (after an undo, this brings the launcher back).
            var inputs = new List<NativeMethods.INPUT>();
            foreach (ushort m in hotkey.Modifiers)
                inputs.Add(Key(m, false));
            inputs.Add(Key(hotkey.Key, false));
            var keyUps = new List<NativeMethods.INPUT> { Key(hotkey.Key, true) };
            for (int i = hotkey.Modifiers.Length - 1; i >= 0; i--)
                keyUps.Add(Key(hotkey.Modifiers[i], true));
            inputs.AddRange(keyUps);
            if (!SendBatch(inputs.ToArray()))
                SendBatch(keyUps.ToArray()); // don't leave part of the hotkey held down
        }

        private static bool SendBatch(NativeMethods.INPUT[] batch)
        {
            uint sent = NativeMethods.SendInput((uint)batch.Length, batch, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
            if (sent == batch.Length)
                return true;
            Log.Write("SendInput sent " + sent + " of " + batch.Length + " key events (error " +
                      Marshal.GetLastWin32Error() + ")");
            return false;
        }

        private static NativeMethods.INPUT Key(ushort vk, bool up)
        {
            uint flags = up ? NativeMethods.KEYEVENTF_KEYUP : 0;
            if (IsExtended(vk))
                flags |= NativeMethods.KEYEVENTF_EXTENDEDKEY;

            var input = new NativeMethods.INPUT();
            input.type = NativeMethods.INPUT_KEYBOARD;
            input.U.ki.wVk = vk;
            input.U.ki.wScan = (ushort)NativeMethods.MapVirtualKey(vk, NativeMethods.MAPVK_VK_TO_VSC);
            input.U.ki.dwFlags = flags;
            input.U.ki.dwExtraInfo = WinKeyHook.OwnInputMarker;
            return input;
        }

        private static bool IsExtended(ushort vk)
        {
            switch (vk)
            {
                case 0x5B: case 0x5C: case 0x5D:             // LWin, RWin, Apps
                case 0xA3: case 0xA5:                         // RControl, RMenu
                case 0x21: case 0x22: case 0x23: case 0x24:   // PgUp, PgDn, End, Home
                case 0x25: case 0x26: case 0x27: case 0x28:   // arrows
                case 0x2D: case 0x2E:                         // Insert, Delete
                case 0x6F: case 0x90:                         // Numpad /, NumLock
                    return true;
                default:
                    return false;
            }
        }
    }
}
