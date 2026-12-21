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
        private readonly Timer timer = new Timer { Interval = 15 };
        private readonly Stopwatch elapsed = Stopwatch.StartNew();
        private DialogReader reader;
        private DialogCadence cadence;
        private IntPtr target;
        private Rectangle bounds;
        private bool starRail;
        private Point lastPoint, originalCursor;
        private bool restore;

        // The receiver must recheck the live session even during screen capture.
        // Selecting an option with F requires separate consent.
        internal Func<bool, bool> Permitted { get; set; }
        public bool SelectOptions { get; set; }
        public string Status { get; private set; }
        public bool Enabled
        {
            get { return timer.Enabled; }
            set
            {
                if (!value) { Stop("已关闭"); return; }
                if (!CheckPermission() || timer.Enabled) return;
                target = GameWindow.ForegroundGame(out bounds, out starRail);
                if (target == IntPtr.Zero || GameWindow.EditingInGame(target))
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
                reader = new DialogReader(bounds, starRail);
                cadence = new DialogCadence(bounds.Height);
                timer.Start();
            }
        }

        public AutoDialog()
        {
            Status = "已关闭";
            timer.Tick += Check;
        }

        private bool CheckPermission(bool option = false)
        {
            if ((!option || SelectOptions) && (Permitted == null || Permitted(option))) return true;
            Stop("自动对话已停用");
            return false;
        }

        private bool StillFocused()
        {
            Rectangle current;
            bool rail;
            return target != IntPtr.Zero && GameWindow.ForegroundGame(out current, out rail) == target
                   && current == bounds && rail == starRail && !GameWindow.EditingInGame(target);
        }

        private void RestoreCursor()
        {
            if (!restore) return;
            restore = false;
            if (Cursor.Position == lastPoint && !ManualInput() && StillFocused()) Cursor.Position = originalCursor;
        }

        private void Stop(string reason)
        {
            timer.Stop();
            RestoreCursor();
            target = IntPtr.Zero;
            if (reader != null) reader.Dispose();
            reader = null;
            cadence = null;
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
                   || Hotkeys.IsDown(16) || Hotkeys.IsDown(17) || Hotkeys.IsDown(18)
                   || Hotkeys.IsDown(91) || Hotkeys.IsDown(92) || Hotkeys.IsDown((int)Keys.F);
        }

        private void Check(object sender, EventArgs args)
        {
            if (!CheckPermission()) return;
            if (!StillFocused()) { Stop("游戏失焦或窗口变化，已关闭"); return; }
            RestoreCursor();
            if (Hotkeys.IsDown(27)) { Stop("已关闭"); return; }
            long started = elapsed.ElapsedMilliseconds;
            if (ManualInput()) { cadence.Interrupt(started); return; }
            if (!cadence.Due(started)) return;

            DialogKind kind;
            Point point;
            try
            {
                kind = reader.Detect(null, SelectOptions, out point);
            }
            catch (System.ComponentModel.Win32Exception) { Stop("无法读取游戏画面"); return; }
            catch (ExternalException) { Stop("画面不可用，已关闭"); return; }
            catch (ArgumentException) { Stop("窗口区域无效，已关闭"); return; }

            if (kind == DialogKind.None) Status = "等待对白";
            if (!cadence.Observe(elapsed.ElapsedMilliseconds, kind, point)) return;
            if (!bounds.Contains(point) || !StillFocused()) { Stop("游戏失焦，已关闭"); return; }
            if (!GameWindow.CanInteract(target, point))
            {
                cadence.Interrupt(elapsed.ElapsedMilliseconds);
                Status = "对白被遮挡";
                return;
            }
            if (Hotkeys.IsDown(27)) { Stop("已关闭"); return; }
            if (ManualInput()) { cadence.Interrupt(elapsed.ElapsedMilliseconds); return; }
            bool click = DialogInput.UsesMouse(kind);
            if (click)
            {
                if (!CheckPermission()) return;
                lastPoint = point;
                originalCursor = Cursor.Position;
                Cursor.Position = point;
                restore = true;
                if (Cursor.Position != point || !GameWindow.CanInteract(target, point) || ManualInput())
                {
                    Stop("点击位置不可用，已关闭");
                    return;
                }
            }
            if (!CheckPermission(kind == DialogKind.Option)) return;
            if (!DialogInput.Send(kind))
            {
                Stop(click ? "系统未接受点击，已关闭" : "系统未接受 F 键，已关闭");
                return;
            }
            Status = kind == DialogKind.Narration ? "已继续旁白" :
                click ? "已继续对白" : "已按 F，等待选项消失";
            cadence.Sent(elapsed.ElapsedMilliseconds);
        }
    }
}
