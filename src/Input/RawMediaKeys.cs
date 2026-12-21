using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace GuoGuo
{
    // Keyboard input only. Never translate keystrokes to text. Keep down-state
    // only for modifiers and assigned shortcut keys.
    internal sealed class RawMediaKeys
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Device
        {
            internal ushort Page, Usage;
            internal uint Flags;
            internal IntPtr Target;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Header
        {
            internal uint Type, Size;
            internal IntPtr DeviceHandle, Param;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Packet
        {
            internal Header Header;
            internal ushort Scan, Flags, Reserved, Key;
            internal uint Message, Extra;
            // The RAWINPUT union's largest fixed member is RAWMOUSE (24 bytes).
            internal uint Padding1, Padding2;
        }

        [DllImport("user32.dll")]
        private static extern bool RegisterRawInputDevices(ref Device devices, uint count, uint size);
        [DllImport("user32.dll")]
        private static extern uint GetRawInputData(IntPtr item, uint command, out Packet packet,
                                                   ref uint size, uint headerSize);

        private static readonly uint HeaderSize = (uint)Marshal.SizeOf(typeof(Header));
        private static readonly uint PacketSize = (uint)Marshal.SizeOf(typeof(Packet));
        private readonly HashSet<int> bindings = new HashSet<int>();
        private readonly List<int> emergency = new List<int>();
        private readonly HashSet<int> keys = new HashSet<int>();
        private readonly HashSet<int> held = new HashSet<int>();
        private int sides;

        internal static bool Register(IntPtr window)
        {
            const uint InputSink = 0x100, Remove = 1;
            var device = new Device { Page = 1, Usage = 6, Target = window,
                Flags = window == IntPtr.Zero ? Remove : InputSink };
            return RegisterRawInputDevices(ref device, 1, (uint)Marshal.SizeOf(typeof(Device)));
        }

        internal void Bind(int identity, bool stop = false)
        {
            bindings.Add(identity);
            if (stop) emergency.Add(identity);
            keys.Add(identity & 255);
        }

        internal void Reset()
        {
            bindings.Clear();
            emergency.Clear();
            keys.Clear();
            held.Clear();
            sides = 0;
        }

        // Ctrl, Shift, Alt, Windows in the low nibble for the left side;
        // the same order in the high nibble for the right side.
        internal void SeedModifiers()
        {
            int[] modifierKeys = { 162, 160, 164, 91, 163, 161, 165, 92 };
            for (int i = 0; i < modifierKeys.Length; i++)
                if (Hotkeys.IsDown(modifierKeys[i])) sides |= 1 << i;
        }

        internal int Read(IntPtr item)
        {
            const uint Input = 0x10000003, Keyboard = 1;
            uint size = PacketSize;
            Packet packet;
            uint n = GetRawInputData(item, Input, out packet, ref size, HeaderSize);
            if (n > PacketSize || n < HeaderSize + 16 || packet.Header.Type != Keyboard) return 0;
            return Edge(packet.Scan, packet.Flags, packet.Key);
        }

        internal int Edge(int scan, int flags, int key)
        {
            const int Break = 1, E0 = 2, E1 = 4;
            if (scan == 255 || key == 255 || (flags & E1) != 0) return 0;
            bool up = (flags & Break) != 0;
            bool extended = (flags & E0) != 0;
            int side;
            switch (key)
            {
                case 17: side = extended ? 16 : 1; break;
                case 16: side = scan == 0x36 ? 32 : 2; break;
                case 18: side = extended ? 64 : 4; break;
                case 162: side = 1; break;
                case 163: side = 16; break;
                case 160: side = 2; break;
                case 161: side = 32; break;
                case 164: side = 4; break;
                case 165: side = 64; break;
                case 91: side = 8; break;
                case 92: side = 128; break;
                default: side = 0; break;
            }
            if (side != 0)
            {
                sides = up ? sides & ~side : sides | side;
                return 0;
            }
            // Esc's lower neighbour on standard PC keyboards. The IME/layout
            // can change the virtual key but the physical scan code survives.
            if (scan == 0x29 && !extended && keys.Contains(192)) key = 192;
            // Top-row minus can arrive as VK_PROCESSKEY. Prefer a separately
            // bound layout key if this physical position has another meaning.
            if (scan == 0x0C && !extended && !keys.Contains(key) && keys.Contains(189)) key = 189;
            if (!keys.Contains(key)) return 0;
            if (up) { held.Remove(key); return 0; }
            if (!held.Add(key)) return 0;
            int modifiers = (sides & 15) | (sides >> 4);
            int identity = key | (modifiers << 8);
            // Match Chord.KeyEdge even if another modifier is held during stop.
            foreach (int stop in emergency)
                if ((stop & 255) == key && (identity & stop) == stop) return stop;
            return bindings.Contains(identity) ? identity : 0;
        }
    }
}
