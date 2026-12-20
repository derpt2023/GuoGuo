using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GuoGuo
{
    // Session-only. Arming requires the game itself to be in the foreground.
    internal sealed class AutoDialog : IDisposable
    {
        private readonly Timer timer = new Timer { Interval = 100 };
        private readonly Stopwatch elapsed = Stopwatch.StartNew();
        private IntPtr target;
        private Rectangle bounds;
        private bool starRail;
        private DialogKind previous;
        private Point lastPoint, originalCursor;
        private bool restore;
        private long sampleAt;

        public bool SelectOptions { get; set; }
        public string Status { get; private set; }
        public bool Enabled
        {
            get { return timer.Enabled; }
            set
            {
                if (!value) { Stop("已关闭"); return; }
                if (timer.Enabled) return;
                target = GameWindow.ForegroundGame(out bounds, out starRail);
                if (target == IntPtr.Zero || GameWindow.HasTextCaret())
                {
                    Stop("请在原神或星穹铁道前台用热键开启");
                    return;
                }
                if (bounds.Height < 480 || (double)bounds.Width / bounds.Height < 1.3 ||
                    (double)bounds.Width / bounds.Height > 2.6)
                {
                    Stop("当前窗口比例或高度不支持对话识别");
                    return;
                }
                Status = "等待对白";
                sampleAt = 0;
                timer.Start();
            }
        }

        public AutoDialog()
        {
            Status = "已关闭";
            timer.Tick += Check;
        }

        private bool StillFocused()
        {
            Rectangle current;
            bool rail;
            return target != IntPtr.Zero && GameWindow.ForegroundGame(out current, out rail) == target
                   && current == bounds && rail == starRail && !GameWindow.HasTextCaret();
        }

        private void RestoreCursor()
        {
            if (!restore) return;
            restore = false;
            if (Cursor.Position == lastPoint && StillFocused()) Cursor.Position = originalCursor;
        }

        private void Stop(string reason)
        {
            timer.Stop();
            RestoreCursor();
            target = IntPtr.Zero;
            previous = DialogKind.None;
            Status = reason;
        }

        public void Dispose()
        {
            Stop("已关闭");
            timer.Dispose();
        }

        private static bool ManualInput()
        {
            return Hotkeys.IsDown(1) || Hotkeys.IsDown(2) || Hotkeys.IsDown(4)
                   || Hotkeys.IsDown(16) || Hotkeys.IsDown(17) || Hotkeys.IsDown(18);
        }

        private void Check(object sender, EventArgs args)
        {
            if (!StillFocused()) { Stop("游戏失焦或窗口变化，已关闭"); return; }
            RestoreCursor();
            if (Hotkeys.IsDown(27)) { Stop("已关闭"); return; }
            if (elapsed.ElapsedMilliseconds < sampleAt) return;
            sampleAt = elapsed.ElapsedMilliseconds + 200;
            if (ManualInput()) { previous = DialogKind.None; return; }

            DialogKind kind;
            Point point;
            try
            {
                kind = new DialogReader(bounds, starRail).Detect(null, SelectOptions, out point);
            }
            catch (System.ComponentModel.Win32Exception) { Stop("无法读取游戏画面"); return; }
            catch (ExternalException) { Stop("画面不可用，已关闭"); return; }
            catch (ArgumentException) { Stop("窗口区域无效，已关闭"); return; }

            // Require the marker to survive two independent captures at the same
            // position. Never click a fallback coordinate when detection fails.
            int tolerance = Math.Max(5, bounds.Height / 85);
            bool stable = previous == kind && Math.Abs(point.X - lastPoint.X) <= tolerance
                                           && Math.Abs(point.Y - lastPoint.Y) <= tolerance;
            previous = kind;
            lastPoint = point;
            if (kind == DialogKind.None) { Status = "等待对白"; return; }
            if (!stable) return;
            previous = DialogKind.None;
            if (!bounds.Contains(point) || !StillFocused()) { Stop("游戏失焦，已关闭"); return; }
            if (!GameWindow.CanClick(target, point)) { Status = "对白被遮挡"; return; }
            if (ManualInput()) return;
            originalCursor = Cursor.Position;
            Cursor.Position = point;
            restore = true;
            if (Cursor.Position != point || !GameWindow.CanClick(target, point) || ManualInput())
            {
                Stop("点击位置不可用，已关闭");
                return;
            }
            var clicks = new[] { new MouseInput(2), new MouseInput(4) };
            if (SendInput(2, clicks, Marshal.SizeOf(typeof(MouseInput))) != 2)
            {
                Stop("系统未接受点击，已关闭");
                return;
            }
            Status = kind == DialogKind.Next ? "已继续对白" : "已选择选项";
            sampleAt = elapsed.ElapsedMilliseconds + (kind == DialogKind.Next ? 560 : 1200);
        }

        // INPUT_MOUSE is the largest variant of Win32 INPUT on both x86 and x64.
        [StructLayout(LayoutKind.Sequential)]
        private struct MouseInput
        {
            private uint type;
            private MouseData mouse;
            internal MouseInput(uint flags)
            {
                type = 0;
                mouse = new MouseData { Flags = flags };
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MouseData
        {
            internal int X, Y;
            internal uint Data, Flags, Time;
            internal UIntPtr Extra;
        }

        [DllImport("user32.dll")]
        private static extern uint SendInput(uint count, MouseInput[] inputs, int size);
    }
}
