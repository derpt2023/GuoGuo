using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GuoGuo
{
    internal static class DialogInput
    {
        // Win32 INPUT aligns its union to the native pointer size. Both
        // keyboard and mouse events must use the larger MOUSEINPUT stride.
        [StructLayout(LayoutKind.Sequential)]
        internal struct Input
        {
            internal uint Type;
            internal Data Event;
        }

        [StructLayout(LayoutKind.Explicit)]
        internal struct Data
        {
            [FieldOffset(0)] internal MouseData Mouse;
            [FieldOffset(0)] internal KeyboardData Keyboard;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct MouseData
        {
            internal int X, Y;
            internal uint Data, Flags, Time;
            internal UIntPtr Extra;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct KeyboardData
        {
            internal ushort Key, Scan;
            internal uint Flags, Time;
            internal UIntPtr Extra;
        }

        private const uint LeftDown = 2, LeftUp = 4, KeyUp = 2, ScanCode = 8;
        private static readonly Input[] click = { LeftButton(LeftDown), LeftButton(LeftUp) };
        private static readonly Input[] select = { KeyF(0), KeyF(KeyUp) };
        private static readonly int size = Marshal.SizeOf(typeof(Input));
        private static readonly Sender native = SendInput;

        private static Input LeftButton(uint flags)
        {
            var mouse = new MouseData { Flags = flags };
            return new Input { Type = 0, Event = new Data { Mouse = mouse } };
        }

        private static Input KeyF(uint flags)
        {
            ushort scan = (ushort)MapVirtualKey((uint)Keys.F, 0);
            var key = new KeyboardData { Key = (ushort)Keys.F, Scan = scan,
                Flags = scan == 0 ? flags : flags | ScanCode };
            return new Input { Type = 1, Event = new Data { Keyboard = key } };
        }

        internal delegate uint Sender(uint count, Input[] inputs, int size);

        internal static bool UsesMouse(DialogKind kind)
        {
            return kind == DialogKind.Next || kind == DialogKind.Narration;
        }

        internal static bool Send(DialogKind kind, Sender send = null)
        {
            if (!UsesMouse(kind) && kind != DialogKind.Option) return false;
            if (send == null) send = native;
            Input[] pair = kind == DialogKind.Option ? select : click;
            uint sent = send(2, pair, size);
            // If only the down event was accepted, try to release it and stop.
            if (sent == 1) send(1, new[] { pair[1] }, size);
            return sent == 2;
        }

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint code, uint mapType);

        [DllImport("user32.dll")]
        private static extern uint SendInput(uint count, Input[] inputs, int size);
    }
}
