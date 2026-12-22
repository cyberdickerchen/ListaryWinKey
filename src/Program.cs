using System;
using System.Diagnostics;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ListaryWinKey
{
    internal static class Program
    {
        private const string InstanceMutexName = @"Local\ListaryWinKey.Instance";
        private const string StopEventName = @"Local\ListaryWinKey.Stop";

        // Windows silently drops a low-level hook whose callback is ever too
        // slow (for example while the PC is under heavy load). Reinstalling it
        // on a timer restores it within this interval.
        private const int RehookIntervalMs = 15000;

        private const int ExitUsage = 64;

        [STAThread]
        private static int Main(string[] args)
        {
            string hotkeySpec = Hotkey.Default;
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i].ToLowerInvariant();
                if (arg == "--stop" || arg == "/stop")
                    return StopRunningInstance();
                if ((arg == "--hotkey" || arg == "/hotkey") && i + 1 < args.Length)
                {
                    hotkeySpec = args[++i];
                    continue;
                }
                if (arg == "--version" || arg == "/version")
                {
                    MessageBox.Show("ListaryWinKey " + Version, "ListaryWinKey");
                    return 0;
                }
                if (arg == "--help" || arg == "/?" || arg == "-h")
                {
                    ShowHelp(null);
                    return 0;
                }
                ShowHelp("Unknown option: " + args[i]);
                return ExitUsage;
            }

            Hotkey hotkey;
            try
            {
                hotkey = Hotkey.Parse(hotkeySpec);
            }
            catch (FormatException e)
            {
                ShowHelp(e.Message);
                return ExitUsage;
            }

            bool firstInstance;
            using (var mutex = new Mutex(true, InstanceMutexName, out firstInstance))
            {
                if (!firstInstance)
                    return 0; // already running in this session
                using (var stopEvent = new EventWaitHandle(false, EventResetMode.AutoReset, StopEventName))
                {
                    return Run(hotkey, stopEvent);
                }
            }
        }

        private static int Run(Hotkey hotkey, EventWaitHandle stopEvent)
        {
            Log.Init();
            bool elevated = IsElevated();
            Log.Write("Started " + Version + " (hotkey " + hotkey.Text + ", elevated: " + (elevated ? "yes" : "no") + ")");
            if (!elevated)
                Log.Write("Not running as administrator: the Win key won't open Listary while an admin window is focused.");

            try
            {
                Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal;
            }
            catch (Exception)
            {
            }
            Thread.CurrentThread.Priority = ThreadPriority.Highest;

            using (var sender = new InputSender(hotkey))
            using (var hook = new WinKeyHook(sender.Request))
            using (var invoker = new Control())
            using (var timer = new System.Windows.Forms.Timer())
            {
                IntPtr handle = invoker.Handle; // creates the window on this thread, for BeginInvoke
                GC.KeepAlive(handle);

                var keeper = new HookKeeper(hook);
                keeper.Ensure("start");

                timer.Interval = RehookIntervalMs;
                timer.Tick += delegate { keeper.Ensure(null); };
                timer.Start();

                PowerModeChangedEventHandler onPower = delegate(object s, PowerModeChangedEventArgs e)
                {
                    if (e.Mode == PowerModes.Resume)
                        invoker.BeginInvoke(new Action(delegate { keeper.Ensure("resume from sleep"); }));
                };
                SessionSwitchEventHandler onSession = delegate(object s, SessionSwitchEventArgs e)
                {
                    if (e.Reason == SessionSwitchReason.SessionUnlock ||
                        e.Reason == SessionSwitchReason.ConsoleConnect ||
                        e.Reason == SessionSwitchReason.RemoteConnect)
                        invoker.BeginInvoke(new Action(delegate { keeper.Ensure("session " + e.Reason); }));
                };
                SystemEvents.PowerModeChanged += onPower;
                SystemEvents.SessionSwitch += onSession;

                RegisteredWaitHandle stopWait = ThreadPool.RegisterWaitForSingleObject(
                    stopEvent,
                    delegate { invoker.BeginInvoke(new Action(Application.ExitThread)); },
                    null, Timeout.Infinite, true);

                Application.Run();

                stopWait.Unregister(null);
                SystemEvents.PowerModeChanged -= onPower;
                SystemEvents.SessionSwitch -= onSession;
                timer.Stop();
            }

            Log.Write("Stopped");
            return 0;
        }

        /// <summary>Reinstalls the hook and logs only failures and recoveries.</summary>
        private sealed class HookKeeper
        {
            private readonly WinKeyHook hook;
            private bool failing;

            public HookKeeper(WinKeyHook hook)
            {
                this.hook = hook;
            }

            public void Ensure(string reason)
            {
                if (reason != null && reason != "start")
                    Log.Write("Reinstalling keyboard hook after " + reason);

                int error;
                if (hook.Reinstall(out error))
                {
                    if (failing)
                        Log.Write("Keyboard hook installed again");
                    failing = false;
                }
                else if (!failing)
                {
                    Log.Write("Could not install keyboard hook (error " + error + "); retrying every " +
                              (RehookIntervalMs / 1000) + " s");
                    failing = true;
                }
            }
        }

        private static int StopRunningInstance()
        {
            EventWaitHandle stopEvent;
            try
            {
                if (!EventWaitHandle.TryOpenExisting(StopEventName, out stopEvent))
                    return 1; // not running in this session
            }
            catch (UnauthorizedAccessException)
            {
                MessageBox.Show("ListaryWinKey is running as administrator. Run this as administrator to stop it.",
                    "ListaryWinKey", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 5;
            }
            using (stopEvent)
            {
                stopEvent.Set();
            }
            return 0;
        }

        private static bool IsElevated()
        {
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
            {
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        private static string Version
        {
            get
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                return v.Major + "." + v.Minor + "." + v.Build;
            }
        }

        private static void ShowHelp(string error)
        {
            string text =
                "Opens Listary when you press the Windows key on its own.\n\n" +
                "Options:\n" +
                "  --hotkey <keys>   Listary hotkey to send (default: " + Hotkey.Default + ")\n" +
                "  --stop            Stop the running copy\n" +
                "  --version         Show the version\n\n" +
                "Set Listary's \"Show Listary toolbar\" hotkey to the same keys.";
            if (error != null)
                text = error + "\n\n" + text;
            MessageBox.Show(text, "ListaryWinKey " + Version, MessageBoxButtons.OK,
                error != null ? MessageBoxIcon.Error : MessageBoxIcon.Information);
        }
    }
}
