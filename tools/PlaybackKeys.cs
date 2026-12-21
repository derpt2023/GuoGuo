using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

// Version of the standalone IPC contract. Original playback-only receivers
// have assembly version 0.0.0.0.
[assembly: System.Reflection.AssemblyVersion("3.0.0.0")]

namespace GuoGuo
{
    // Standalone, optional playback receiver. No browser, storage, keystroke
    // injection or command channel. Only three fixed event signals are allowed.
    internal static class PlaybackKeys
    {
        private const uint Synchronize = 0x00100000, WaitTimeout = 258;

        [DllImport("kernel32.dll")]
        private static extern SafeWaitHandle OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")]
        private static extern uint WaitForSingleObject(SafeWaitHandle handle, uint timeout);

        private static bool Number(string text, out int value)
        {
            return Int32.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }

        private static EventWaitHandle Signal(string prefix, List<Hotkeys.Chord> bindings, string action)
        {
            // A legacy launcher creates only the events it supports.
            return bindings.Exists(c => c.Action == action) ?
                EventWaitHandle.OpenExisting(prefix + action, EventWaitHandleRights.Modify) : null;
        }

        private static IntPtr Game()
        {
            Rectangle bounds;
            bool rail;
            IntPtr game = GameWindow.ForegroundGame(out bounds, out rail);
            // Unity may retain a hidden IME caret on its main window.
            return game != IntPtr.Zero && !GameWindow.EditingInGame(game) ? game : IntPtr.Zero;
        }

        private static void Run(SafeWaitHandle parent, string prefix, List<Hotkeys.Chord> bindings)
        {
            using (var active = EventWaitHandle.OpenExisting(prefix + "active", EventWaitHandleRights.Synchronize))
            using (var stop = EventWaitHandle.OpenExisting(prefix + "stop", EventWaitHandleRights.Synchronize))
            using (var ready = EventWaitHandle.OpenExisting(prefix + "ready", EventWaitHandleRights.Modify))
            using (var toggle = Signal(prefix,bindings,"toggle"))
            using (var immersive = Signal(prefix,bindings,"immersive"))
            using (var chatToggle = Signal(prefix,bindings,"chatToggle"))
            using (var timer = new System.Windows.Forms.Timer { Interval = 25 })
            {
                Func<bool> ended = () => stop.WaitOne(0) || WaitForSingleObject(parent, 0) != WaitTimeout;
                if (ended()) return;
                Func<IntPtr> target = () => !ended() && active.WaitOne(0) ? Game() : IntPtr.Zero;
                using (var media = new GameMediaKeys(target, action =>
                {
                    if (action == "toggle") toggle.Set();
                    if (action == "immersive") immersive.Set();
                    if (action == "chatToggle") chatToggle.Set();
                }))
                {
                    IntPtr previous = IntPtr.Zero;
                    timer.Tick += delegate
                    {
                        if (ended()) { Application.ExitThread(); return; }
                        IntPtr game = active.WaitOne(0) ? Game() : IntPtr.Zero;
                        media.Sync(game, bindings);
                        bool prime = game != previous;
                        previous = game;
                        if (game == IntPtr.Zero) return;
                        int mods = (Hotkeys.IsDown(17) ? 1 : 0) | (Hotkeys.IsDown(16) ? 2 : 0) |
                            (Hotkeys.IsDown(18) ? 4 : 0) | (Hotkeys.IsDown(91) || Hotkeys.IsDown(92) ? 8 : 0);
                        foreach (var chord in bindings)
                            if (chord.KeyEdge(Hotkeys.IsDown(chord.Key), mods) && !prime)
                                media.Poll(chord);
                    };
                    timer.Start();
                    ready.Set();
                    Application.Run();
                }
            }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            int pid;
            Guid session;
            if (args.Length != 3 || !Number(args[0], out pid) || pid <= 0 || args[1].Length != 32 ||
                !Guid.TryParseExact(args[1], "N", out session) || session == Guid.Empty) return 2;
            var bindings = MediaBindings.Decode(args[2]);
            if (bindings == null) return 2;
            try
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                // Keep the original process handle. A reused PID must not keep us running.
                using (var parent = OpenProcess(Synchronize, false, pid))
                {
                    if (parent.IsInvalid) return 3;
                    Run(parent, @"Local\GuoGuo-" + args[1] + "-", bindings);
                    return 0;
                }
            }
            catch (UnauthorizedAccessException) { return 4; }
            catch (WaitHandleCannotBeOpenedException) { return 4; }
            catch (Exception) { return 5; } // Never open an elevated error dialog.
        }
    }
}
