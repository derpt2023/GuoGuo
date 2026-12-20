using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace GuoGuo
{
    internal static class GameWindow
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct ThreadInfo
        {
            internal int Size, Flags;
            internal IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
            internal int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetGUIThreadInfo(uint thread, ref ThreadInfo info);
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr handle, out Rectangle bounds);
        [DllImport("user32.dll")]
        private static extern bool ClientToScreen(IntPtr handle, ref Point origin);
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr handle, out int process);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr handle, StringBuilder buffer, int length);
        [DllImport("user32.dll")]
        private static extern bool IsWindowEnabled(IntPtr handle);
        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr handle);
        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Point point);

        internal static bool HasTextCaret()
        {
            var info = new ThreadInfo { Size = Marshal.SizeOf(typeof(ThreadInfo)) };
            return GetGUIThreadInfo(0, ref info) && info.Caret != IntPtr.Zero;
        }

        public static Rectangle ForegroundBounds()
        {
            Rectangle bounds;
            bool starRail;
            ForegroundGame(out bounds, out starRail);
            return bounds;
        }

        internal static IntPtr ForegroundGame(out Rectangle bounds, out bool starRail)
        {
            bounds = Rectangle.Empty;
            starRail = false;
            var handle = GetForegroundWindow();
            if (handle == IntPtr.Zero || !IsWindowEnabled(handle) || IsIconic(handle)) return IntPtr.Zero;
            var name = new StringBuilder(128);
            GetClassName(handle, name, name.Capacity);
            if (name.ToString() != "UnityWndClass") return IntPtr.Zero;
            int pid;
            if (GetWindowThreadProcessId(handle, out pid) == 0) return IntPtr.Zero;
            try
            {
                using (var process = Process.GetProcessById(pid))
                {
                    string game = process.ProcessName;
                    starRail = game.Equals("StarRail", StringComparison.OrdinalIgnoreCase);
                    if (!starRail && !game.Equals("YuanShen", StringComparison.OrdinalIgnoreCase)
                        && !game.Equals("GenshinImpact", StringComparison.OrdinalIgnoreCase)) return IntPtr.Zero;
                }
            }
            catch (ArgumentException) { return IntPtr.Zero; }
            catch (InvalidOperationException) { return IntPtr.Zero; }
            catch (System.ComponentModel.Win32Exception) { return IntPtr.Zero; }
            // GetClientRect is zero-based, so right/bottom equal width/height.
            Rectangle client;
            Point origin = Point.Empty;
            if (!GetClientRect(handle, out client) || !ClientToScreen(handle, ref origin) ||
                client.Width <= 0 || client.Height <= 0 || GetForegroundWindow() != handle) return IntPtr.Zero;
            bounds = new Rectangle(origin, client.Size);
            return handle;
        }

        internal static bool CanClick(IntPtr handle, Point point)
        {
            return handle != IntPtr.Zero && WindowFromPoint(point) == handle &&
                   !HasTextCaret() && GetForegroundWindow() == handle;
        }
    }
}
