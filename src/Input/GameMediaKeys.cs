using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GuoGuo
{
    // A single message-only window handles the physical keyboard and system
    // hotkeys. Each caller supplies the keyboard actions it currently owns.
    internal sealed class GameMediaKeys : NativeWindow, IDisposable
    {
        private const int Hotkey = 0x0312, Input = 0xff;
        private const int NoRepeat = 0x4000;
        private readonly Func<IntPtr> target;
        private readonly Action<string> trigger;
        private readonly Dictionary<int,string> actions = new Dictionary<int,string>();
        private readonly HashSet<int> registered = new HashSet<int>();
        private readonly RawMediaKeys raw = new RawMediaKeys();
        private readonly Presses presses = new Presses();
        private bool listening;
        private IntPtr active;
        private List<Hotkeys.Chord> activeBindings;
        internal static Action<string> Trace { get; set; }

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr handle, int id, int modifiers, int key);
        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr handle, int id);
        [DllImport("user32.dll")]
        private static extern int GetMessageTime();

        internal GameMediaKeys(Func<IntPtr> target, Action<string> trigger)
        {
            this.target = target;
            this.trigger = trigger;
            CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); // HWND_MESSAGE
        }

        internal static int NativeModifiers(int mods)
        {
            // Internal order Ctrl / Shift / Alt, Win32 order Alt / Ctrl / Shift.
            return ((mods & 3) << 1) | ((mods & 4) >> 2);
        }

        internal bool Owns(Hotkeys.Chord chord)
        {
            return registered.Contains(chord.Identity);
        }

        internal void Sync(IntPtr game, List<Hotkeys.Chord> bindings)
        {
            if (active == game && (game == IntPtr.Zero || activeBindings == bindings)) return;
            Release();
            if (game == IntPtr.Zero) return;
            active = game;
            activeBindings = bindings;
            int count = 0;
            foreach (var chord in bindings)
            {
                if (chord.Key <= 6) continue;
                int id = chord.Identity;
                actions[id] = chord.Action;
                raw.Bind(id, chord.Action == "stop");
                count++;
                if (chord.Key == (int)Keys.F12) continue; // Reserved for debuggers.
                if (RegisterHotKey(Handle, id, NoRepeat | NativeModifiers(chord.Modifiers), chord.Key))
                    registered.Add(id);
            }
            if (count == 0) return;
            listening = RawMediaKeys.Register(Handle);
            if (listening) raw.SeedModifiers();
            Log("registered raw=" + listening + " hotkey=" + registered.Count + "/" + count);
        }

        internal void Release()
        {
            if (active == IntPtr.Zero) return;
            active = IntPtr.Zero;
            activeBindings = null;
            if (listening) RawMediaKeys.Register(IntPtr.Zero);
            listening = false;
            raw.Reset();
            actions.Clear();
            presses.Clear();
            foreach (int id in registered) UnregisterHotKey(Handle, id);
            registered.Clear();
            Log("released");
        }

        private static void Log(string status)
        {
            var trace = Trace;
            if (trace != null) trace(status);
        }

        internal void Poll(Hotkeys.Chord chord)
        {
            if (chord.Key > 6 && actions.ContainsKey(chord.Identity))
                Dispatch(chord.Identity, Source.Poll, Environment.TickCount);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Hotkey)
            {
                int id = unchecked((int)m.WParam.ToInt64());
                if (registered.Contains(id)) Dispatch(id, Source.Hotkey, GetMessageTime());
                return;
            }
            if (m.Msg == Input && listening)
            {
                try
                {
                    int id = raw.Read(m.LParam);
                    if (id != 0) Dispatch(id, Source.Raw, GetMessageTime());
                }
                finally { base.WndProc(ref m); } // WM_INPUT cleanup
                return;
            }
            base.WndProc(ref m);
        }

        private void Dispatch(int id, Source source, int time)
        {
            string action;
            if (active == IntPtr.Zero || !actions.TryGetValue(id, out action)) return;
            // Alt-Tab, player close or a text field may have changed focus
            // since this message was queued. Never act on a stale shortcut.
            if (target() != active) { Release(); return; }
            if (!presses.Accept(id, source, time)) { Log("duplicate " + source); return; }
            Log(action + " " + source);
            trigger(action);
        }

        internal enum Source { Raw = 1, Hotkey = 2, Poll = 4 }

        // Each channel reports edges, not repeats. Match one edge from each
        // channel per press in either delivery order. A second edge from the
        // same channel is always a fresh press, even within the matching window.
        internal sealed class Presses
        {
            private sealed class Press
            {
                internal int Key, Time;
                internal Source Seen;
            }

            private readonly List<Press> recent = new List<Press>();
            internal void Clear() { recent.Clear(); }

            internal bool Accept(int id, Source channel, int time)
            {
                int key = id & 255;
                for (int i = recent.Count - 1; i >= 0; i--)
                {
                    int elapsed = unchecked(time - recent[i].Time); // TickCount wraps.
                    if (elapsed < -120 || elapsed > 120) recent.RemoveAt(i);
                }
                foreach (var p in recent)
                    if (p.Key == key && (p.Seen & channel) == 0)
                    {
                        p.Seen |= channel;
                        return false;
                    }
                recent.Add(new Press { Key = key, Time = time, Seen = channel });
                return true;
            }
        }

        public void Dispose()
        {
            Release();
            if (Handle != IntPtr.Zero) DestroyHandle();
        }
    }
}
