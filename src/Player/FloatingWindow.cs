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
        readonly PlayerChrome chrome = new PlayerChrome();
        readonly ToolTip hint = new ToolTip { ShowAlways = true, UseAnimation = false, UseFading = false };
        readonly Timer hintDelay = new Timer { Interval = 420 };
        bool immersive, hole, dodge, entered;
        Point? previousHole;
        DateTime noticeUntil;
        int border, unit;
        float dpi;
        string Mode { get { return immersive ? "immersive" : chrome.Page ? "page" : "focus"; } }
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
            int height = width * 9 / 16 +
                (immersive ? 0 : PlayerChrome.HeightFor(width + Padding.Horizontal, dpi) + border);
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
            BackColor = PlayerChrome.Background;
            DoubleBuffered = true;
            using (var g = CreateGraphics()) dpi = g.DpiX / 96f;
            border = PlayerChrome.BorderFor(dpi);
            unit = (int)(46 * dpi);
            MinimumSize = new Size(320, 182);
            int width = (int)(480 * dpi);
            Size = new Size(width + border * 2, width * 9 / 16 + PlayerChrome.HeightFor(width + border * 2, dpi) + border);
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(area.Right - Width - 24, area.Top + 50);
            LayoutChrome();
            Controls.Add(view);
            pointer.Tick += Follow;
            hintDelay.Tick += ShowHint;
            Resize += delegate { LayoutChrome(); ClearHole(); };
            VisibleChanged += delegate { if (!Visible) CancelHint(); RefreshPointer(); };
        }

        void LayoutChrome()
        {
            if (ClosedOrClosing || WindowState == FormWindowState.Minimized || ClientSize.Width < 320) return;
            chrome.Layout(ClientSize.Width, dpi);
            chrome.Maximized = WindowState == FormWindowState.Maximized;
            chrome.Hover = chrome.Pressed = ChromePart.None;
            Cursor = Cursors.Default;
            CancelHint();
            Padding = immersive ? Padding.Empty : new Padding(border, chrome.Height, border, border);
            Invalidate();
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
                LayoutChrome();
                Post(new { mode = Mode });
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
            chrome.Notice = true;
            chrome.Title = message;
            noticeUntil = DateTime.UtcNow.AddSeconds(4);
            if (!immersive) Invalidate(chrome.Bounds);
        }

        void UpdateToolbar(Report data, string line)
        {
            bool status = chrome.Notice && DateTime.UtcNow <= noticeUntil;
            string heading = status ? chrome.Title : !String.IsNullOrEmpty(line) ? line : VideoTitle ?? "锅锅 · 加载中";
            bool update = chrome.Playing != data.playing || chrome.Muted != data.muted || chrome.Speed != data.speed ||
                chrome.Title != heading || chrome.Notice != status || chrome.Duration != data.duration ||
                (chrome.HasDuration && (int)chrome.Position != (int)Seconds);
            int before = chrome.ProgressWidth;
            chrome.Playing = data.playing;
            chrome.Muted = data.muted;
            chrome.Speed = data.speed;
            chrome.Notice = status;
            chrome.Title = heading;
            chrome.Position = Seconds;
            chrome.Duration = data.duration;
            if (!immersive && (update || before != chrome.ProgressWidth)) Invalidate(chrome.Bounds);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!immersive && chrome != null && chrome.Bounds.IntersectsWith(e.ClipRectangle))
                chrome.Draw(e.Graphics);
        }

        void CancelHint()
        {
            hintDelay.Stop();
            if (IsHandleCreated && !ClosedOrClosing) hint.Hide(this);
        }

        void ShowHint(object sender, EventArgs e)
        {
            hintDelay.Stop();
            if (immersive || ClosedOrClosing || !Visible || chrome.Pressed != ChromePart.None) return;
            Point at = PointToClient(Cursor.Position);
            if (chrome.Hover != chrome.Hit(at)) return;
            string text = chrome.Hint(chrome.Hover);
            if (String.IsNullOrWhiteSpace(text)) return;
            if (text.Length > 140) text = text.Substring(0, 139) + "…";
            int y = Top - Screen.FromControl(this).WorkingArea.Top > 40 * dpi ? -(int)(36 * dpi) : chrome.Height;
            hint.Show(text, this, Math.Max(border, at.X - (int)(32 * dpi)), y, 3500);
        }

        void Hover(ChromePart part)
        {
            if (chrome.Hover == part) return;
            CancelHint();
            chrome.Hover = part;
            Cursor = PlayerChrome.Button(part) || part == ChromePart.Progress ? Cursors.Hand : Cursors.Default;
            if (part != ChromePart.None && chrome.Pressed == ChromePart.None) hintDelay.Start();
            Invalidate(chrome.Bounds);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (immersive) return;
            if (chrome.Pressed == ChromePart.Progress)
            {
                chrome.ScrubX = e.X;
                Invalidate(chrome.Bounds);
                return;
            }
            Hover(chrome.Hit(e.Location));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            Hover(ChromePart.None);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (immersive || e.Button != MouseButtons.Left) return;
            CancelHint();
            var part = chrome.Hit(e.Location);
            if (PlayerChrome.Button(part) || part == ChromePart.Progress)
            {
                chrome.ScrubX = e.X;
                chrome.Pressed = chrome.Hover = part;
                Invalidate(chrome.Bounds);
                return;
            }
            if (!chrome.Bounds.Contains(e.Location)) return;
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

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || immersive) return;
            ChromePart pressed = chrome.Pressed;
            chrome.Pressed = ChromePart.None;
            Invalidate(chrome.Bounds);
            if (pressed == ChromePart.Progress && chrome.HasDuration)
            {
                InterruptPlayback();
                Post(new { action="seek", fraction=chrome.Fraction(e.X) });
                return;
            }
            if (pressed != chrome.Hit(e.Location)) return;
            switch (pressed)
            {
                case ChromePart.Close: Close(); break;
                case ChromePart.Maximize: MaximizeOrRestore(); break;
                case ChromePart.Page: chrome.Page = !chrome.Page; Post(new { mode = Mode }); break;
                case ChromePart.Speed: Command("speed"); break;
                case ChromePart.Sound: Command("mute"); break;
                case ChromePart.Play: Command("toggle"); break;
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (chrome != null && !Capture && chrome.Pressed != ChromePart.None)
            {
                chrome.Pressed = ChromePart.None;
                Invalidate(chrome.Bounds);
            }
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x02e0 && !ClosedOrClosing) // WM_DPICHANGED
            {
                dpi = (m.WParam.ToInt64() & 0xffff) / 96f;
                border = PlayerChrome.BorderFor(dpi);
                unit = (int)(46 * dpi);
                LayoutChrome();
            }
            if (m.Msg != 0x84 || immersive || anchored || WindowState != FormWindowState.Normal) return;
            Point p = PointToClient(Cursor.Position);
            if (chrome != null && PlayerChrome.Button(chrome.Hit(p))) return;
            bool l = p.X < border, r = p.X >= Width - border, t = p.Y < border, b = p.Y >= Height - border;
            if (l || r || b || t) m.Result = (IntPtr)(t ? (l ? 13 : r ? 14 : 12) : b ? (l ? 16 : r ? 17 : 15) : l ? 10 : 11);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                pointer.Dispose();
                hintDelay.Dispose();
                hint.Dispose();
                chrome.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
