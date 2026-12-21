using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

// Version of the standalone IPC contract. Original playback-only receivers
// have assembly version 0.0.0.0.
[assembly: System.Reflection.AssemblyVersion("10.0.0.0")]

namespace GuoGuo
{
    // Only a local game shortcut can start dialogue. The launcher can grant
    // permission or stop it, never supply coordinates, keystrokes or commands.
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

        private static void Run(SafeWaitHandle parent, string prefix, List<Hotkeys.Chord> bindings)
        {
            var signals = new Dictionary<string,EventWaitHandle>();
            try
            {
                // Legacy launchers create only the events they support.
                foreach (string name in MediaBindings.Names)
                    if (bindings.Exists(c => c.Action == name))
                        signals.Add(name, EventWaitHandle.OpenExisting(prefix + MediaBindings.EventName(name),
                            EventWaitHandleRights.Modify));
                Listen(parent, prefix, bindings, action => signals[action].Set());
            }
            finally { foreach (var signal in signals.Values) signal.Dispose(); }
        }

        private static void Listen(SafeWaitHandle parent, string prefix, List<Hotkeys.Chord> bindings, Action<string> signal)
        {
            // Old launchers have no emergency binding or dialogue permissions.
            bool full = bindings.Exists(c => c.Action == "stop" && c.Key > 6);
            const EventWaitHandleRights read = EventWaitHandleRights.Synchronize;
            const EventWaitHandleRights write = EventWaitHandleRights.Modify;
            using (var active = EventWaitHandle.OpenExisting(prefix + "active", read))
            using (var stop = EventWaitHandle.OpenExisting(prefix + "stop", read))
            using (var ready = EventWaitHandle.OpenExisting(prefix + "ready", write))
            using (var allow = full ? EventWaitHandle.OpenExisting(prefix + "allowDialog", read) : null)
            using (var options = full ? EventWaitHandle.OpenExisting(prefix + "selectOptions", read) : null)
            using (var cancel = full ? EventWaitHandle.OpenExisting(prefix + "cancelDialog", read | write) : null)
            using (var talking = full ? EventWaitHandle.OpenExisting(prefix + "talking", write) : null)
            using (var dialog = new AutoDialog())
            using (var timer = new System.Windows.Forms.Timer { Interval = 25 })
            {
                Func<bool> ended = () => stop.WaitOne(0) || WaitForSingleObject(parent, 0) != WaitTimeout;
                if (ended()) return;
                Func<bool> allowed = () => full && allow.WaitOne(0) && !cancel.WaitOne(0);
                dialog.Permitted = option => !ended() && allowed() && (!option || options.WaitOne(0));
                bool reported = false;
                Action report = () =>
                {
                    if (dialog.Enabled == reported) return;
                    reported = dialog.Enabled;
                    if (reported) talking.Set(); else talking.Reset();
                };
                Action<string> receive = action =>
                {
                    if (ended()) return;
                    if (action == "stop")
                    {
                        dialog.Enabled = false;
                        report();
                    }
                    else
                    {
                        if (!Hotkeys.Available(action, active.WaitOne(0), allowed()) ||
                            GameWindow.HotkeyTarget() == IntPtr.Zero) return;
                        if (action == "dialog")
                        {
                            dialog.Enabled = !dialog.Enabled;
                            report();
                        }
                    }
                    signal(action);
                };
                using (var keys = new Hotkeys(receive, () => active.WaitOne(0), bindings))
                {
                    timer.Tick += delegate
                    {
                        if (ended()) { Application.ExitThread(); return; }
                        bool cancelled = full && cancel.WaitOne(0);
                        bool canTalk = full && !cancelled && allow.WaitOne(0);
                        if (!canTalk && dialog.Enabled) dialog.Enabled = false;
                        if (cancelled) cancel.Reset();
                        dialog.SelectOptions = canTalk && options.WaitOne(0);
                        report();
                        keys.PollGame(canTalk);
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
            // A full session must have an independent keyboard emergency stop.
            if (!bindings.Exists(c => c.Action == "stop" && c.Key > 6) &&
                bindings.Exists(c => c.Key <= 6 || c.Action == "dialog" || c.Action == "stop")) return 2;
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
