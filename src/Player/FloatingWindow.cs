using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GuoGuo
{
    internal sealed partial class PlayerForm
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
        const int Style = -20, Transparent = 0x20, NoActivate = 0x08000000;
        readonly Timer pointer = new Timer { Interval = 33 };
        bool immersive, hole, dodge, page, entered;
        Point? previousHole;
        DateTime noticeUntil;
        string note = "", caption = "";
        int border, bar, unit, hover = -1;
        readonly string[] controls = { "×", "□", "网页", "1×", "静音", "播放" };
        string Mode { get { return immersive ? "immersive" : page ? "page" : "focus"; } }
        bool passive, anchored;
        Rectangle freeBounds;
        protected override bool ShowWithoutActivation { get { return immersive || passive; } }

        public void Reveal()
        {
            passive = true;
            try { Show(); }
            finally { passive = false; }
        }

        public void AnchorTo(bool fixedCorner, Rectangle game)
        {
            if (!fixedCorner)
            {
                if (anchored && !freeBounds.IsEmpty) Bounds = freeBounds;
                anchored = false;
                return;
            }
            if (WindowState != FormWindowState.Normal) return;
            if (!anchored) freeBounds = Bounds;
            anchored = true;
            var area = game.IsEmpty ? Screen.FromControl(this).WorkingArea : game;
            // A 480x270 viewport on a 1920x1080 client. Decode at source
            // resolution independently of this on-screen footprint.
            int width = Math.Max(MinimumSize.Width - Padding.Horizontal,
                Math.Min(area.Width / 4, area.Height * 4 / 9));
            int height = width * 9 / 16 + Padding.Vertical;
            var box = new Rectangle(area.Left + 12, area.Bottom - height - 12, width + Padding.Horizontal, height);
            if (Bounds != box) Bounds = box;
        }

        void BuildWindow()
        {
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            Text = "锅锅 · 攻略浮窗";
            Font = new Font("Microsoft YaHei UI", 9);
            BackColor = Color.FromArgb(23, 35, 40);
            DoubleBuffered = true;
            float dpi;
            using (var g = CreateGraphics()) dpi = g.DpiX / 96f;
            border = (int)(4 * dpi);
            bar = (int)(34 * dpi);
            unit = (int)(46 * dpi);
            MinimumSize = new Size(unit * 7 + border * 2, bar + unit * 3);
            int width = (int)(480 * dpi);
            Size = new Size(width + border * 2, width * 9 / 16 + bar + border);
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(area.Right - Width - 24, area.Top + 50);
            Padding = new Padding(border, bar, border, border);
            Controls.Add(view);
            pointer.Tick += Follow;
            Resize += delegate { Invalidate(); ClearHole(); };
            VisibleChanged += delegate { RefreshPointer(); };
        }

        // Always start from the saved value so switching modes, resizing and
        // repeated Configure calls never compound the temporary fades.
        internal static double DisplayOpacity(double opacity, bool passthrough, bool combat)
        {
            double level = Math.Min(1, opacity);
            if (passthrough) level *= .24;
            if (combat) level *= .5;
            return Math.Max(.07, level);
        }

        public void Configure(double opacity, bool pinned, bool passthrough, bool cutout, bool jump, bool combat)
        {
            bool changed = immersive != passthrough;
            immersive = passthrough;
            hole = cutout;
            dodge = jump;
            TopMost = pinned;
            // WS_EX_TRANSPARENT works across processes only on a layered window.
            Opacity = DisplayOpacity(opacity, immersive, combat);
            int style = GetWindowLong(Handle, Style);
            int flags = Transparent | NoActivate;
            SetWindowLong(Handle, Style, immersive ? style | flags : style & ~flags);
            if (changed)
            {
                Padding = immersive ? Padding.Empty : new Padding(border, bar, border, border);
                hover = -1;
                Post(new { mode = Mode });
                Invalidate();
            }
            RefreshPointer();
        }

        void RefreshPointer()
        {
            pointer.Enabled = Visible && immersive && (hole || dodge);
            if (!pointer.Enabled || !hole) ClearHole();
            if (!pointer.Enabled) entered = false;
        }

        void ClearHole()
        {
            if (previousHole == null) return;
            previousHole = null;
            Region = null;
        }

        void Follow(object sender, EventArgs e)
        {
            Point p = PointToClient(Cursor.Position);
            int r = unit;
            bool inside = ClientRectangle.Contains(p);
            if (inside && !entered && dodge && WindowState == FormWindowState.Normal)
            {
                Rectangle a = Screen.FromControl(this).WorkingArea;
                int x = Left + Width / 2 > a.Left + a.Width / 2 ? a.Left + 12 : a.Right - Width - 12;
                int y = Top + Height / 2 > a.Top + a.Height / 2 ? a.Top + 12 : a.Bottom - Height - 12;
                var next = new Rectangle(x, y, Width, Height);
                if (a.Contains(next) && !next.Contains(Cursor.Position))
                {
                    Location = next.Location;
                    ClearHole();
                    return;
                }
            }
            entered = inside;
            if (!hole || !Rectangle.Inflate(ClientRectangle, r, r).Contains(p)) { ClearHole(); return; }
            if (previousHole == p) return;
            previousHole = p;
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(p.X - r, p.Y - r, r * 2, r * 2);
                var mask = new Region(ClientRectangle);
                mask.Exclude(path);
                Region = mask;
            }
        }

        void ShowStatus(string message)
        {
            note = message;
            noticeUntil = DateTime.UtcNow.AddSeconds(4);
            Invalidate();
        }

        void UpdateToolbar(Report data, string line)
        {
            string heading = !String.IsNullOrEmpty(line) ? line : VideoTitle ?? "锅锅 · 加载中";
            string play = data.playing ? "暂停" : "播放";
            string mute = data.muted ? "有声" : "静音";
            string speed = data.speed.ToString("0.##") + "×";
            if (caption != heading || controls[3] != speed || controls[4] != mute ||
                controls[5] != play || (note != "" && DateTime.UtcNow > noticeUntil))
            {
                caption = heading;
                if (DateTime.UtcNow > noticeUntil) note = "";
                controls[3] = speed;
                controls[4] = mute;
                controls[5] = play;
                Invalidate();
            }
        }

        int Hit(Point p)
        {
            int i = (Width - border - p.X - 1) / unit;
            return !immersive && p.Y >= border && p.Y < bar && i >= 0 && i < controls.Length ? i : -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (immersive || unit < 1) return;
            int left = Width - border;
            controls[1] = WindowState == FormWindowState.Maximized ? "❐" : "□";
            controls[2] = page ? "聚焦" : "网页";
            for (int i = 0; i < controls.Length; i++)
            {
                left -= unit;
                var box = new Rectangle(left, 0, unit, bar);
                if (hover == i)
                    using (var brush = new SolidBrush(i == 0 ? Color.Firebrick : Color.FromArgb(43, 68, 77)))
                        e.Graphics.FillRectangle(brush, box);
                TextRenderer.DrawText(e.Graphics, controls[i], Font, box,
                    i == 5 ? Color.FromArgb(102, 225, 198) : Color.WhiteSmoke,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            string title = DateTime.UtcNow <= noticeUntil ? note : caption;
            TextRenderer.DrawText(e.Graphics, title, Font, new Rectangle(border * 3, 0, left - border * 4, bar),
                Color.FromArgb(217, 232, 234), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (hover != Hit(e.Location)) { hover = Hit(e.Location); Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = -1;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (immersive || e.Button != MouseButtons.Left || Hit(e.Location) >= 0) return;
            if (e.Clicks == 2) MaximizeOrRestore();
            else if (!anchored && WindowState == FormWindowState.Normal)
            {
                ReleaseCapture();
                SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
            }
        }

        void MaximizeOrRestore()
        {
            var a = Screen.FromControl(this);
            MaximizedBounds = new Rectangle(Point.Empty, a.WorkingArea.Size);
            WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            switch (Hit(e.Location))
            {
                case 0: Close(); break;
                case 1: MaximizeOrRestore(); break;
                case 2: page = !page; Post(new { mode = Mode }); Invalidate(); break;
                case 3: Command("speed"); break;
                case 4: Command("mute"); break;
                case 5: Command("toggle"); break;
            }
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg != 0x84 || immersive || anchored || WindowState != FormWindowState.Normal) return;
            Point p = PointToClient(Cursor.Position);
            bool l = p.X < border, r = p.X >= Width - border, t = p.Y < border, b = p.Y >= Height - border;
            if (l || r || b || t) m.Result = (IntPtr)(t ? (l ? 13 : r ? 14 : 12) : b ? (l ? 16 : r ? 17 : 15) : l ? 10 : 11);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) pointer.Dispose();
            base.Dispose(disposing);
        }
    }
}
