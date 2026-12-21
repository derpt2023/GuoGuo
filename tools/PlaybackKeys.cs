using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace GuoGuo
{
    // Standalone, optional playback receiver. No browser, storage, keystroke
    // injection or command channel. The only action is a fixed event signal.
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

        private static List<Hotkeys.Chord> Bindings(string text)
        {
            if (String.IsNullOrEmpty(text) || text.Length > 512) return null;
            var bindings = new List<Hotkeys.Chord>();
            var seen = new HashSet<int>();
            foreach (string part in text.Split(','))
            {
                int id;
                if (!Number(part, out id) || id < 0 || id > 0x7ff || !seen.Add(id)) return null;
                int key = id & 255;
                if (key <= 6) return null; // Keyboard only. Reuse the launcher's key allowlist.
                var chord = Hotkeys.Chord.Parse("toggle", ((Keys)key).ToString());
                if (chord == null || chord.Key != key) return null;
                chord.Modifiers = id >> 8;
                bindings.Add(chord);
            }
            return bindings;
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
            using (var toggle = EventWaitHandle.OpenExisting(prefix + "toggle", EventWaitHandleRights.Modify))
            using (var timer = new System.Windows.Forms.Timer { Interval = 25 })
            {
                Func<bool> ended = () => stop.WaitOne(0) || WaitForSingleObject(parent, 0) != WaitTimeout;
                if (ended()) return;
                Func<IntPtr> target = () => !ended() && active.WaitOne(0) ? Game() : IntPtr.Zero;
                using (var media = new GameMediaKeys(target, () => toggle.Set()))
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
            var bindings = Bindings(args[2]);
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
