using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;

namespace GuoGuo
{
    internal sealed class Danmaku
    {
        sealed class Line
        {
            public string Text;
            public float X, Width;
            public int Row;
            public long Queued;
        }

        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Queue<Line> queue = new Queue<Line>();
        readonly List<Line> active = new List<Line>();
        int lane, measuredSize;
        public bool Busy { get { return active.Count > 0 || queue.Count > 0; } }
        public void Clear() { active.Clear(); queue.Clear(); lane = 0; }
        public void Enqueue(string message)
        {
            if (String.IsNullOrWhiteSpace(message)) return;
            if (queue.Count >= 50) queue.Dequeue();
            var s = new StringInfo(message.Trim().Replace("\n", " ").Replace("\r", ""));
            queue.Enqueue(new Line { Text = s.LengthInTextElements > 56 ? s.SubstringByTextElements(0, 56) : s.String,
                Queued = clock.ElapsedMilliseconds });
        }

        public void Draw(Graphics g, Rectangle screen, Preferences p, Rectangle map, Rectangle player, float elapsed)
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

        void DrawLines(Graphics g, Rectangle screen, Preferences p, float elapsed)
        {
            int height = p.chatSize + 14, margin = 18;
            int limit = p.chatArea == "full" ? screen.Height - margin * 2 :
                Math.Max(height, (int)(screen.Height * .38));
            int top = p.chatArea == "bottom" ? screen.Bottom - margin - limit : screen.Top + margin;
            using (var font = new Font("Microsoft YaHei UI", p.chatSize, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var family = font.FontFamily)
            using (var format = StringFormat.GenericDefault)
            using (var stroke = new Pen(Color.FromArgb(p.chatOpacity * 2, 14, 32, 43), 3) { LineJoin = LineJoin.Round })
            using (var brush = new SolidBrush(Color.FromArgb(p.chatOpacity * 255 / 100, Color.White)))
            {
                if (measuredSize != p.chatSize)
                {
                    foreach (var line in active) line.Width = g.MeasureString(line.Text, font).Width;
                    measuredSize = p.chatSize;
                }
                active.RemoveAll(line => line.X + line.Width < screen.Left);
                // Do not wait for the first lane to empty while others are free.
                // Drop stale bursts instead of replaying them out of sync.
                int rows = Math.Max(1, limit / height);
                while (queue.Count > 0 && clock.ElapsedMilliseconds - queue.Peek().Queued > 1200) queue.Dequeue();
                for (int n = 0; n < rows && queue.Count > 0 && active.Count < 42; n++)
                {
                    int row = lane % rows;
                    lane = (lane + 1) % rows;
                    if (active.Any(s => s.Row == row && s.X + s.Width > screen.Right - 36)) continue;
                    var line = queue.Dequeue();
                    line.X = screen.Right;
                    line.Row = row;
                    line.Width = g.MeasureString(line.Text, font).Width;
                    active.Add(line);
                }

                foreach (var line in active)
                {
                    // All lines use the same speed. Once admitted to a row,
                    // they keep moving there, including while fully covered.
                    line.X -= p.chatSpeed * elapsed;
                    int y = top + line.Row * height;
                    if (line.Row >= rows || !g.IsVisible(line.X - 2, y - 2, line.Width + 4, height + 4)) continue;
                    using (var glyphs = new GraphicsPath())
                    {
                        glyphs.AddString(line.Text, family, (int)font.Style, font.Size,
                            new PointF(line.X, y), format);
                        g.DrawPath(stroke, glyphs);
                        g.FillPath(brush, glyphs);
                    }
                }
            }
        }
    }
}
