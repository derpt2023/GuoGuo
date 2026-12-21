using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace GuoGuo
{
    internal enum ChromePart { None = -1, Play, Sound, Speed, Page, Maximize, Close, Title, Progress }

    // The same geometry drives painting, hit tests and the off-screen checks.
    // Everything stays in the top padding, outside the WebView's viewport.
    internal sealed class PlayerChrome : IDisposable
    {
        internal static readonly Color Background = Color.FromArgb(18, 33, 40);
        static readonly Color Mint = Color.FromArgb(100, 232, 196);
        static readonly Color White = Color.FromArgb(236, 246, 247);
        static readonly Color Quiet = Color.FromArgb(163, 189, 195);
        static readonly Color Amber = Color.FromArgb(255, 206, 122);
        const TextFormatFlags Single = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding |
            TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        readonly Rectangle[] buttons = new Rectangle[6];
        Font titleFont, numbers, speedFont;
        Rectangle mark, group, title, track;
        float scale;
        bool pageLabel;

        internal int Width { get; private set; }
        internal int Height { get; private set; }
        internal int Border { get; private set; }
        internal Rectangle Bounds { get { return new Rectangle(0, 0, Width, Height); } }
        internal ChromePart Hover = ChromePart.None, Pressed = ChromePart.None;
        internal string Title = "锅锅 · 加载中";
        internal bool Notice, Playing, Muted, Page, Maximized;
        internal double Position, Duration, Speed = 1;

        static int Pixels(double n, float dpi) { return (int)Math.Round(n * dpi, MidpointRounding.AwayFromZero); }
        int Px(double n) { return Pixels(n, scale); }
        static float ScaleFor(int width, float dpi)
        {
            // A docked 480 px player still has room for all six buttons at
            // 200% desktop scaling. Avoid growing the viewport to fit labels.
            return Math.Min(Math.Max(1, dpi), Math.Max(1, width / 320f));
        }
        internal static int HeightFor(int width, float dpi) { return Pixels(44, ScaleFor(width, dpi)); }
        internal static int BorderFor(float dpi) { return Pixels(3, Math.Max(1, dpi)); }

        internal void Layout(int width, float dpi)
        {
            float next = ScaleFor(width, dpi);
            int edge = BorderFor(dpi);
            if (Width == width && scale == next && Border == edge) return;
            if (scale != next)
            {
                DisposeFonts();
                scale = next;
                titleFont = new Font("Microsoft YaHei UI", 12.5f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
                numbers = new Font("Segoe UI", 10.5f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
                speedFont = new Font("Segoe UI Semibold", 12 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            }
            Width = width;
            Border = edge;
            Height = HeightFor(width, dpi);
            int logical = (int)Math.Round(width / scale);
            bool compact = logical < 390;
            pageLabel = logical >= 430;
            int right = width - Math.Max(Border, Px(6));
            int normal = compact ? 27 : 31;
            Put(ChromePart.Close, ref right, normal);
            Put(ChromePart.Maximize, ref right, normal);
            right -= Px(compact ? 6 : 12);
            Put(ChromePart.Page, ref right, pageLabel ? 60 : normal);
            right -= Px(compact ? 5 : 9);
            int groupEnd = right;
            Put(ChromePart.Speed, ref right, compact ? 43 : 47);
            Put(ChromePart.Sound, ref right, normal);
            Put(ChromePart.Play, ref right, compact ? 30 : 33);
            group = Rectangle.FromLTRB(right, Px(5), groupEnd, Px(37));
            mark = new Rectangle(Px(8), Px(8), Px(26), Px(26));
            title = Rectangle.FromLTRB(Px(40), Px(4), right - Px(7), Px(38));
            track = Rectangle.FromLTRB(Border, Height - Px(2), width - Border, Height);
        }

        void Put(ChromePart part, ref int x, int width)
        {
            int right = x;
            x -= Px(width);
            buttons[(int)part] = Rectangle.FromLTRB(x, Px(5), right, Px(37));
        }

        internal Rectangle Box(ChromePart part)
        {
            if (part == ChromePart.Title) return title;
            if (part == ChromePart.Progress) return track;
            return part == ChromePart.None ? Rectangle.Empty : buttons[(int)part];
        }

        internal ChromePart Hit(Point point)
        {
            if (!Bounds.Contains(point)) return ChromePart.None;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i].Contains(point)) return (ChromePart)i;
            if (HasDuration && point.Y >= Height - Px(6) && point.X >= track.Left && point.X < track.Right)
                return ChromePart.Progress;
            return title.Contains(point) || mark.Contains(point) ? ChromePart.Title : ChromePart.None;
        }

        internal static bool Button(ChromePart part)
        {
            return part >= ChromePart.Play && part <= ChromePart.Close;
        }

        internal bool HasDuration { get { return Duration > 0 && Duration < 1e9; } }
        internal int ScrubX;
        internal double Fraction(int x)
        {
            return Math.Min(1, Math.Max(0, (double)(x - track.Left) / Math.Max(1, track.Width - 1)));
        }
        double DisplayPosition
        {
            get { return Pressed == ChromePart.Progress ? Duration * Fraction(ScrubX) : Position; }
        }
        internal int ProgressWidth
        {
            get
            {
                if (!HasDuration || !(DisplayPosition > 0)) return 0;
                return (int)Math.Round(Math.Min(1, DisplayPosition / Duration) * track.Width);
            }
        }
        internal static string Clock(double seconds)
        {
            if (!(seconds > 0 && seconds < 1e9)) seconds = 0;
            int value = (int)seconds;
            return (value < 3600 ? "" : (value / 3600).ToString(CultureInfo.InvariantCulture) + ":") +
                ((value / 60) % 60).ToString("00") + ":" + (value % 60).ToString("00");
        }
        string Rate
        {
            get { return (Speed > 0 && Speed <= 16 ? Speed : 1).ToString("0.##", CultureInfo.InvariantCulture) + "×"; }
        }

        internal string Hint(ChromePart part)
        {
            switch (part)
            {
                case ChromePart.Play: return Playing ? "暂停" : "播放";
                case ChromePart.Sound: return Muted ? "开启声音" : "静音";
                case ChromePart.Speed: return "切换播放速度 · " + Rate;
                case ChromePart.Page: return Page ? "聚焦视频" : "查看完整网页";
                case ChromePart.Maximize: return Maximized ? "还原窗口" : "最大化";
                case ChromePart.Close: return "关闭浮窗";
                case ChromePart.Title: return Title;
                case ChromePart.Progress: return HasDuration ? "点击或拖动调整进度" : "";
                default: return "";
            }
        }

        internal void Draw(Graphics g)
        {
            if (Width <= 0) return;
            var saved = g.Save();
            g.SetClip(Bounds, CombineMode.Intersect);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var bg = new LinearGradientBrush(Bounds, Color.FromArgb(22, 50, 56), Background, 0f))
                g.FillRectangle(bg, Bounds);
            DrawMark(g);
            DrawTitle(g);
            Pill(g, group, Px(16), Color.FromArgb(38, 62, 69));
            int split = (Box(ChromePart.Page).Right + Box(ChromePart.Maximize).Left) / 2;
            using (var line = new Pen(Color.FromArgb(55, 78, 84), Math.Max(1f, scale)))
                g.DrawLine(line, split, Px(14), split, Px(28));
            for (int i = 0; i < buttons.Length; i++) DrawButton(g, (ChromePart)i);
            if (HasDuration)
            {
                Rectangle line = track;
                if (Hover == ChromePart.Progress || Pressed == ChromePart.Progress)
                    line = Rectangle.FromLTRB(track.Left, Height-Px(5), track.Right, Height);
                using (var rail = new SolidBrush(Color.FromArgb(53, 77, 83))) g.FillRectangle(rail, line);
                using (var fill = new SolidBrush(Mint))
                    g.FillRectangle(fill, line.Left, line.Top, ProgressWidth, line.Height);
            }
            g.Restore(saved);
        }

        void DrawTitle(Graphics g)
        {
            Rectangle text = title;
            if (HasDuration)
            {
                text.Height = Px(18);
                Rectangle timer = Rectangle.FromLTRB(title.Left, text.Bottom, title.Right, title.Bottom);
                string now = Clock(DisplayPosition), total = Clock(Duration);
                var size = new Size(4096, timer.Height);
                const TextFormatFlags plain = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
                int n = TextRenderer.MeasureText(g, now, numbers, size, plain).Width + Px(5);
                TextRenderer.DrawText(g, now, numbers, timer, Playing ? Mint : Quiet, Single);
                if (n + TextRenderer.MeasureText(g, "/  " + total, numbers, size, plain).Width <= timer.Width)
                {
                    timer.X += n;
                    timer.Width = title.Right - timer.X;
                    TextRenderer.DrawText(g, "/  " + total, numbers, timer, Quiet, Single);
                }
            }
            TextRenderer.DrawText(g, Title, titleFont, text, Notice ? Amber : White, Single);
        }

        static void Pill(Graphics g, Rectangle r, int radius, Color color)
        {
            int d = Math.Min(Math.Min(r.Width, r.Height), radius * 2);
            using (var path = new GraphicsPath())
            using (var brush = new SolidBrush(color))
            {
                path.AddArc(r.Left, r.Top, d, d, 180, 90);
                path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                g.FillPath(brush, path);
            }
        }

        void DrawButton(Graphics g, ChromePart part)
        {
            var rect = Box(part);
            bool hot = Hover == part, down = hot && Pressed == part;
            Color ink = hot ? White : Color.FromArgb(202, 222, 227);
            if (part == ChromePart.Play)
            {
                int d = Px(down ? 22 : 24);
                var circle = new Rectangle(rect.Left + Px(4), (rect.Top + rect.Bottom - d) / 2, d, d);
                if (down) circle.X += Px(1);
                using (var fill = new SolidBrush(hot ? Color.FromArgb(157, 251, 225) : Mint))
                    g.FillEllipse(fill, circle);
                rect = circle;
                ink = Color.FromArgb(10, 62, 61);
            }
            else if (hot || (part == ChromePart.Page && Page))
            {
                Color color = hot ? Color.FromArgb(55, 86, 93) : Color.FromArgb(29, 78, 77);
                if (part == ChromePart.Close) color = Color.FromArgb(196, 63, 76);
                if (down) color = ControlPaint.Dark(color);
                Pill(g, Rectangle.Inflate(rect, -Px(1), -Px(2)), Px(part == ChromePart.Speed ? 14 : 7), color);
            }
            if (part == ChromePart.Speed)
            {
                TextRenderer.DrawText(g, Rate, speedFont, rect, Speed == 1 && !hot ? White : Mint,
                    Single | TextFormatFlags.HorizontalCenter);
                return;
            }
            if (part == ChromePart.Sound && Muted) ink = Amber;
            if (part == ChromePart.Page && Page) ink = Mint;
            float centerX = rect.X + rect.Width * .5f;
            if (part == ChromePart.Page && pageLabel)
            {
                centerX = rect.X + Px(14);
                var label = Rectangle.FromLTRB(rect.Left + Px(26), rect.Top, rect.Right, rect.Bottom);
                TextRenderer.DrawText(g, Page ? "聚焦" : "网页", titleFont, label, ink, Single);
            }
            var saved = g.Save();
            g.TranslateTransform(centerX, (rect.Top + rect.Bottom) * .5f + (down ? scale : 0));
            g.ScaleTransform(scale, scale);
            using (var pen = new Pen(ink, 1.45f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var brush = new SolidBrush(ink))
            {
                switch (part)
                {
                    case ChromePart.Play:
                        if (Playing)
                        {
                            g.FillRectangle(brush, -4, -5, 2.8f, 10);
                            g.FillRectangle(brush, 1.2f, -5, 2.8f, 10);
                        }
                        else g.FillPolygon(brush, new[] { new Point(-3, -6), new Point(6, 0), new Point(-3, 6) });
                        break;
                    case ChromePart.Sound:
                        g.DrawPolygon(pen, new[] { new Point(-7, -2), new Point(-4, -2), new Point(0, -6),
                            new Point(0, 6), new Point(-4, 2), new Point(-7, 2) });
                        if (Muted) { g.DrawLine(pen, 3, -2, 7, 2); g.DrawLine(pen, 3, 2, 7, -2); }
                        else { g.DrawArc(pen, -4, -4, 8, 8, -37, 74); g.DrawArc(pen, -7, -7, 14, 14, -42, 84); }
                        break;
                    case ChromePart.Page:
                        if (Page)
                        {
                            for (int i = 0; i < 4; i++)
                            {
                                g.DrawLines(pen, new[] { new Point(-7, -3), new Point(-3, -3), new Point(-3, -7) });
                                g.RotateTransform(90);
                            }
                        }
                        else
                        {
                            g.DrawRectangle(pen, -7, -6, 14, 12);
                            g.DrawLine(pen, -7, -2, 7, -2);
                            g.FillEllipse(brush, -5.5f, -4.75f, 1.5f, 1.5f);
                        }
                        break;
                    case ChromePart.Maximize:
                        if (Maximized)
                            g.DrawLines(pen, new[] { new Point(-3, -5), new Point(-3, -7), new Point(6, -7),
                                new Point(6, 2), new Point(4, 2) });
                        g.DrawRectangle(pen, -5, Maximized ? -3 : -5, Maximized ? 8 : 10, Maximized ? 8 : 10);
                        break;
                    case ChromePart.Close:
                        g.DrawLine(pen, -5, -5, 5, 5);
                        g.DrawLine(pen, -5, 5, 5, -5);
                        break;
                }
            }
            g.Restore(saved);
        }

        // The lid, scarf and face follow the launcher's vector mark.
        void DrawMark(Graphics g)
        {
            var saved = g.Save();
            g.TranslateTransform(mark.Left, mark.Top);
            g.ScaleTransform(mark.Width / 96f, mark.Height / 96f);
            using (var lid = new LinearGradientBrush(new Rectangle(8, 15, 80, 30), Mint, Color.FromArgb(19, 194, 146), 80f))
            using (var gold = new SolidBrush(Color.FromArgb(255, 203, 82)))
            using (var body = new SolidBrush(Color.FromArgb(255, 252, 240)))
            using (var blush = new SolidBrush(Color.FromArgb(255, 157, 135)))
            using (var pen = new Pen(Color.FromArgb(19, 62, 65), 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var path = new GraphicsPath())
            {
                g.FillEllipse(gold, 37, 5, 22, 18);
                g.FillEllipse(body, 1, 38, 19, 20);
                g.FillEllipse(body, 76, 38, 19, 20);
                g.FillEllipse(gold, 19, 65, 64, 23);
                g.FillPolygon(gold, new[] { new Point(63, 73), new Point(83, 63), new Point(91, 74), new Point(74, 81) });
                path.AddBezier(13, 38, 11, 70, 22, 76, 48, 76);
                path.AddBezier(48, 76, 74, 76, 85, 70, 83, 38);
                g.FillPath(body, path);
                path.Reset();
                path.AddBezier(11, 38, 15, 10, 81, 10, 85, 38);
                path.AddBezier(85, 38, 75, 43, 21, 43, 11, 38);
                g.FillPath(lid, path);
                g.DrawLine(pen, 31, 51, 31, 55);
                g.DrawLine(pen, 65, 51, 65, 55);
                pen.Width = 3.5f;
                g.DrawBezier(pen, 41, 57, 42, 61, 46, 61, 48, 57);
                g.DrawBezier(pen, 48, 57, 50, 61, 54, 61, 55, 57);
                g.FillEllipse(blush, 22, 60, 11, 5);
                g.FillEllipse(blush, 63, 60, 11, 5);
                pen.Color = Color.White;
                g.DrawLine(pen, 27, 31, 34, 27);
            }
            g.Restore(saved);
        }

        void DisposeFonts()
        {
            if (titleFont != null) titleFont.Dispose();
            if (numbers != null) numbers.Dispose();
            if (speedFont != null) speedFont.Dispose();
        }
        public void Dispose() { DisposeFonts(); }
    }
}
