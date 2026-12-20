using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GuoGuo
{
    // Registration is scoped to a foreground game and a running player. A
    // message-only window receives WM_HOTKEY even with the launcher minimized.
    internal sealed class GameMediaKeys : NativeWindow, IDisposable
    {
        private const int Hotkey = 0x0312;
        private const int NoRepeat = 0x4000;
        private readonly Func<IntPtr> target;
        private readonly Action toggle;
        private readonly HashSet<int> registered = new HashSet<int>();
        private IntPtr active;

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr handle, int id, int modifiers, int key);
        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr handle, int id);

        internal GameMediaKeys(Func<IntPtr> target, Action toggle)
        {
            this.target = target;
            this.toggle = toggle;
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
            if (active == game) return;
            Release();
            if (game == IntPtr.Zero) return;
            active = game;
            foreach (var chord in bindings)
            {
                // Never claim mouse buttons or F12 (reserved for debuggers).
                if (chord.Action != "toggle" || chord.Key <= 6 || chord.Key == (int)Keys.F12) continue;
                int id = chord.Identity;
                if (RegisterHotKey(Handle, id, NoRepeat | NativeModifiers(chord.Modifiers), chord.Key))
                    registered.Add(id);
            }
        }

        internal void Release()
        {
            active = IntPtr.Zero;
            foreach (int id in registered) UnregisterHotKey(Handle, id);
            registered.Clear();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg != Hotkey) { base.WndProc(ref m); return; }
            int id = m.WParam.ToInt32();
            if (!registered.Contains(id)) return;
            // Alt-Tab, player close or a text field may have changed focus
            // since this message was queued. Never act on a stale shortcut.
            if (target() != active) { Release(); return; }
            toggle();
        }

        public void Dispose()
        {
            Release();
            if (Handle != IntPtr.Zero) DestroyHandle();
        }
    }
}
