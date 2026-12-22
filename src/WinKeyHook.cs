using System;
using System.Runtime.InteropServices;

namespace ListaryWinKey
{
    /// <summary>
    /// Low-level keyboard hook that reports a Windows key pressed and released
    /// on its own ("tap"). Win+anything combinations pass through untouched.
    ///
    /// The callback must stay fast: Windows silently removes a low-level hook
    /// whose callback takes longer than LowLevelHooksTimeout. It never logs,
    /// allocates or blocks; the actual key sending happens on another thread.
    /// </summary>
    internal sealed class WinKeyHook : IDisposable
    {
        /// <summary>Tag put in dwExtraInfo of every event we inject ourselves.</summary>
        public static readonly IntPtr OwnInputMarker = new IntPtr(0x4C574B31); // "LWK1"

        private readonly NativeMethods.LowLevelKeyboardProc proc; // keeps the delegate alive
        private readonly Action<int, int> onWinTap;
        private IntPtr hook = IntPtr.Zero;

        private bool winDown;
        private int winVk;
        private bool otherInput;

        // Number of non-Win key presses seen so far. Passed along with each tap
        // so the sender can tell whether anything was typed between two taps.
        private int keyDownCount;

        /// <param name="onWinTap">Called with the Win key's virtual-key code and the current key-press count.</param>
        public WinKeyHook(Action<int, int> onWinTap)
        {
            this.onWinTap = onWinTap;
            proc = HookProc;
        }

        /// <summary>
        /// Installs a new hook and only then removes the previous one, so
        /// there is never a moment without a hook. Calling this regularly
        /// restores the hook if Windows dropped it.
        /// </summary>
        public bool Reinstall(out int error)
        {
            IntPtr fresh = NativeMethods.SetWindowsHookEx(
                NativeMethods.WH_KEYBOARD_LL, proc, NativeMethods.GetModuleHandle(null), 0);
            if (fresh == IntPtr.Zero)
            {
                error = Marshal.GetLastWin32Error();
                return false;
            }

            IntPtr old = hook;
            hook = fresh;
            if (old != IntPtr.Zero)
                NativeMethods.UnhookWindowsHookEx(old);
            error = 0;
            return true;
        }

        public void Dispose()
        {
            if (hook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(hook);
                hook = IntPtr.Zero;
            }
        }

        private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 &&
                Marshal.ReadIntPtr(lParam, NativeMethods.KbdExtraInfoOffset) != OwnInputMarker)
            {
                int vk = Marshal.ReadInt32(lParam, NativeMethods.KbdVkCodeOffset);
                int msg = wParam.ToInt32();
                bool down = msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN;
                bool up = msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP;

                if (vk == NativeMethods.VK_LWIN || vk == NativeMethods.VK_RWIN)
                {
                    if (down)
                    {
                        // Auto-repeat sends more key-downs while Win is held. The
                        // async state for this key isn't updated yet inside the
                        // hook, so "already down" there means a repeat; anything
                        // else is a fresh press (this also clears stale state if
                        // a key-up was ever missed).
                        bool repeat = winDown && vk == winVk && IsDown(vk);
                        if (!repeat)
                        {
                            // The other Win key only counts as held if it really
                            // is: its key-up is missed when Win+L locks the PC.
                            if (winDown && vk != winVk && IsDown(winVk))
                            {
                                otherInput = true; // both Win keys at once
                            }
                            else
                            {
                                winDown = true;
                                winVk = vk;
                                // In a full-screen Remote Desktop window the key
                                // belongs to the remote PC, so leave it alone.
                                otherInput = ModifierHeld() || RemoteDesktop.HasKeyboard();
                            }
                        }
                    }
                    else if (up && winDown && vk == winVk)
                    {
                        winDown = false;
                        if (!otherInput)
                        {
                            // Hold back this key-up; the sender releases Win
                            // after a masking key so the Start menu stays shut.
                            onWinTap(vk, keyDownCount);
                            return new IntPtr(1);
                        }
                    }
                }
                else if (down)
                {
                    keyDownCount++;
                    if (winDown)
                        otherInput = true; // Win+something: a normal Windows shortcut
                }
            }

            return NativeMethods.CallNextHookEx(hook, nCode, wParam, lParam);
        }

        private static bool IsDown(int vk)
        {
            return (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        private static bool ModifierHeld()
        {
            return IsDown(NativeMethods.VK_SHIFT) || IsDown(NativeMethods.VK_CONTROL) || IsDown(NativeMethods.VK_MENU);
        }
    }
}
