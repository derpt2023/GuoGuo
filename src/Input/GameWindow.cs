using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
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
        [DllImport("kernel32.dll")]
        private static extern IntPtr OpenProcess(uint access, bool inherit, int process);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref int length);
        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        // Process.ProcessName may enumerate *all* processes on .NET Framework.
        // Query just the window owner's executable name with minimum rights first.
        // No VM read/write rights, even when the game is elevated.
        private static string ExecutableName(int pid)
        {
            const uint QueryLimitedInformation = 0x1000;
            IntPtr handle = OpenProcess(QueryLimitedInformation, false, pid);
            if (handle != IntPtr.Zero)
                try
                {
                    int capacity = 1024;
                    var path = new StringBuilder(capacity);
                    if (QueryFullProcessImageName(handle, 0, path, ref capacity))
                        return Path.GetFileNameWithoutExtension(path.ToString());
                }
                finally { CloseHandle(handle); }

            using (var process = Process.GetProcessById(pid)) return process.ProcessName;
        }

        internal static bool HasTextCaret()
        {
            var info = new ThreadInfo { Size = Marshal.SizeOf(typeof(ThreadInfo)) };
            return GetGUIThreadInfo(0, ref info) && info.Caret != IntPtr.Zero;
        }

        // Unity can keep an invisible IME caret on its main window during play.
        // A real edit control or visible caret still owns the keyboard.
        internal static bool EditingInGame(IntPtr game)
        {
            var info = new ThreadInfo { Size = Marshal.SizeOf(typeof(ThreadInfo)) };
            const int CaretBlinking = 1;
            return GetGUIThreadInfo(0, ref info) && info.Caret != IntPtr.Zero &&
                (info.Caret != game || info.Focus != game || (info.Flags & CaretBlinking) != 0);
        }

        internal static IntPtr HotkeyTarget()
        {
            Rectangle bounds;
            bool rail;
            IntPtr game = ForegroundGame(out bounds, out rail);
            return game != IntPtr.Zero && !EditingInGame(game) ? game : IntPtr.Zero;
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
                string game = ExecutableName(pid);
                starRail = game.Equals("StarRail", StringComparison.OrdinalIgnoreCase);
                if (!starRail && !game.Equals("YuanShen", StringComparison.OrdinalIgnoreCase)
                    && !game.Equals("GenshinImpact", StringComparison.OrdinalIgnoreCase)) return IntPtr.Zero;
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

        internal static bool CanInteract(IntPtr handle, Point point)
        {
            return handle != IntPtr.Zero && WindowFromPoint(point) == handle &&
                   !EditingInGame(handle) && GetForegroundWindow() == handle;
        }
    }
}
