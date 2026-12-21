using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;

namespace GuoGuo
{
    internal sealed class Danmaku : IDisposable
    {
        sealed class Line : IDisposable
        {
            public string Text;
            public double X;
            public int Row, Width;
            public long Queued;
            readonly Bitmap[] phases = new Bitmap[4];
            int left, top;

            public void Dispose()
            {
                for (int i = 0; i < phases.Length; i++)
                {
                    if (phases[i] != null) phases[i].Dispose();
                    phases[i] = null;
                }
            }

            // Only rasterize on admission or a style change. The outline and
            // fill then move as one image, including at fractional positions.
            public void Rasterize(Preferences p)
            {
                Dispose();
                using (var font = new Font("Microsoft YaHei UI", p.chatSize, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var family = font.FontFamily)
                using (var format = StringFormat.GenericDefault)
                using (var glyphs = new GraphicsPath())
                using (var stroke = new Pen(Color.FromArgb(p.chatOpacity * 2, 14, 32, 43), 3) { LineJoin = LineJoin.Round })
                using (var brush = new SolidBrush(Color.FromArgb(p.chatOpacity * 255 / 100, Color.White)))
                {
                    glyphs.AddString(Text, family, (int)font.Style, font.Size, PointF.Empty, format);
                    var ink = glyphs.GetBounds();
                    left = (int)Math.Floor(ink.Left) - 3;
                    top = (int)Math.Floor(ink.Top) - 3;
                    Width = (int)Math.Ceiling(ink.Right) + 3;
                    phases[0] = new Bitmap(Width - left, (int)Math.Ceiling(ink.Bottom) - top + 3, PixelFormat.Format32bppPArgb);
                    using (var g = Graphics.FromImage(phases[0]))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.TranslateTransform(-left, -top);
                        g.DrawPath(stroke, glyphs);
                        g.FillPath(brush, glyphs);
                    }
                }
            }

            public void Paint(Graphics g, int y)
            {
                // Cache the four quarter-pixel offsets on demand. Blitting at
                // integer coordinates avoids resampling every glyph every frame.
                double x = Math.Round(X * phases.Length) / phases.Length;
                int pixel = (int)Math.Floor(x);
                int phase = (int)((x - pixel) * phases.Length);
                var source = phases[0];
                if (!g.IsVisible(pixel + left, y + top, source.Width, source.Height)) return;
                if (phases[phase] == null)
                {
                    phases[phase] = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppPArgb);
                    using (var buffer = Graphics.FromImage(phases[phase]))
                    {
                        buffer.InterpolationMode = InterpolationMode.Bilinear;
                        buffer.PixelOffsetMode = PixelOffsetMode.Half;
                        buffer.DrawImage(source, (float)(x - pixel), 0, source.Width, source.Height);
                    }
                }
                g.DrawImageUnscaled(phases[phase], pixel + left, y + top);
            }
        }

        const int MaxAge = 1200;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Queue<Line> queue = new Queue<Line>();
        readonly List<Line> active = new List<Line>();
        long lastDraw;
        int lane, size, opacity;
        public bool Busy { get { return active.Count > 0 || queue.Count > 0; } }
        // Age queued lines only while the guide is playing.
        public bool Paused
        {
            get { return !clock.IsRunning; }
            set { if (value) clock.Stop(); else clock.Start(); }
        }
        public void ExpireHidden()
        {
            // Clicking the floating pause button takes focus from the game
            // before the player reports the pause. Allow that hand-off.
            if (Busy && !Paused && clock.ElapsedMilliseconds - lastDraw > MaxAge) Clear();
        }
        public void Dispose() { Clear(); }
        public void Clear()
        {
            foreach (var line in active) line.Dispose();
            active.Clear();
            queue.Clear();
            lane = 0;
        }
        public void Enqueue(string message)
        {
            if (Paused || String.IsNullOrWhiteSpace(message)) return;
            if (queue.Count >= 50) queue.Dequeue();
            var s = new StringInfo(message.Trim().Replace("\n", " ").Replace("\r", ""));
            queue.Enqueue(new Line { Text = s.LengthInTextElements > 56 ? s.SubstringByTextElements(0, 56) : s.String,
                Queued = clock.ElapsedMilliseconds });
        }

        public void Draw(Graphics g, Rectangle screen, Preferences p, Rectangle map, Rectangle player, double elapsed)
        {
            // These two surfaces belong to other windows. Mask them once
            // per frame, so a moving edge can cover just part of a glyph.
            var state = g.Save();
            try
            {
                if (map.Width > 0 && map.Height > 0)
                {
                    using (var circle = new GraphicsPath())
                    {
                        circle.AddEllipse(Rectangle.Inflate(map, 2, 2));
                        g.SetClip(circle, CombineMode.Exclude);
                    }
                }
                if (!player.IsEmpty) g.ExcludeClip(player);
                DrawLines(g, screen, p, elapsed);
            }
            finally { g.Restore(state); }
        }

        internal static Rectangle Band(Rectangle screen, Preferences p)
        {
            int height = p.chatSize + 14, margin = 18;
            int limit = p.chatArea == "full" ? screen.Height - margin * 2 :
                Math.Max(height, (int)(screen.Height * .38));
            int top = p.chatArea == "bottom" ? screen.Bottom - margin - limit : screen.Top + margin;
            return new Rectangle(screen.Left, top, screen.Width, limit);
        }

        void Admit(Rectangle screen, Preferences p, int rows)
        {
            // Do not wait for the first lane to empty while others are free.
            // Drop stale bursts instead of replaying them out of sync.
            while (queue.Count > 0 && lastDraw - queue.Peek().Queued > MaxAge) queue.Dequeue();
            for (int n = 0; n < rows && queue.Count > 0 && active.Count < 42; n++)
            {
                int row = lane % rows;
                lane = (lane + 1) % rows;
                if (active.Exists(s => s.Row == row && s.X + s.Width > screen.Right - 36)) continue;
                var line = queue.Dequeue();
                line.X = screen.Right;
                line.Row = row;
                active.Add(line);
                line.Rasterize(p);
            }
        }

        void DrawLines(Graphics g, Rectangle screen, Preferences p, double elapsed)
        {
            lastDraw = clock.ElapsedMilliseconds;
            var band = Band(screen, p);
            int height = p.chatSize + 14;
            int rows = Math.Max(1, band.Height / height);
            if (size != p.chatSize || opacity != p.chatOpacity)
            {
                foreach (var line in active) line.Rasterize(p);
                size = p.chatSize;
                opacity = p.chatOpacity;
            }
            if (!Paused) Admit(screen, p, rows);
            double distance = Paused ? 0 : p.chatSpeed * elapsed;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var line = active[i];
                line.X -= distance;
                if (line.Row >= rows || line.X + line.Width < screen.Left)
                {
                    line.Dispose();
                    active.RemoveAt(i);
                    continue;
                }
                line.Paint(g, band.Top + line.Row * height);
            }
        }
    }
}
