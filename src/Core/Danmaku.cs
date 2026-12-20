using System;
using System.Collections.Generic;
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
            public int Y;
        }

        readonly Queue<string> queue = new Queue<string>();
        readonly List<Line> active = new List<Line>();
        public bool Busy { get { return active.Count > 0 || queue.Count > 0; } }
        public void Clear() { active.Clear(); queue.Clear(); }
        public void Enqueue(string message)
        {
            if (String.IsNullOrWhiteSpace(message)) return;
            if (queue.Count >= 50) queue.Dequeue();
            var s = new StringInfo(message.Trim().Replace("\n", " ").Replace("\r", ""));
            queue.Enqueue(s.LengthInTextElements > 56 ? s.SubstringByTextElements(0, 56) : s.String);
        }

        internal static int FindLane(Rectangle band, Rectangle text, IEnumerable<Rectangle> avoid)
        {
            int result = -1, best = Int32.MaxValue;
            // Prefer the current lane. Reserve extra horizontal space before obstacles.
            for (int y = band.Top; y + text.Height <= band.Bottom; y += text.Height)
            {
                Rectangle probe = new Rectangle(text.X - 16, y, text.Width + 32, text.Height);
                int cost = Math.Abs(y - text.Y);
                if (cost < best && !avoid.Any(r => r.IntersectsWith(probe)))
                { best = cost; result = y; }
            }
            return result;
        }

        public void Draw(Graphics g, Rectangle screen, Preferences p, List<Rectangle> avoid, float elapsed)
        {
            int height = p.chatSize + 14, margin = 18;
            int limit = p.chatArea == "full" ? screen.Height - margin * 2 :
                Math.Max(height, (int)(screen.Height * .38));
            var band = new Rectangle(0, p.chatArea == "bottom" ? screen.Height - margin - limit : margin, screen.Width, limit);
            using (var font = new Font("Microsoft YaHei UI", p.chatSize, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var stroke = new Pen(Color.FromArgb(p.chatOpacity * 2, 14, 32, 43), 3) { LineJoin = LineJoin.Round })
            using (var brush = new SolidBrush(Color.FromArgb(p.chatOpacity * 255 / 100, Color.White)))
            {
                active.RemoveAll(line => line.X + line.Width < 0);
                if (queue.Count > 0 && active.Count < 42)
                {
                    string text = queue.Peek();
                    float width = g.MeasureString(text, font).Width;
                    if (!active.Any(s => s.X + s.Width > screen.Width - 36 && s.Y < band.Top + height))
                        active.Add(new Line { Text = queue.Dequeue(), Width = width, X = screen.Width, Y = band.Top });
                }

                foreach (var line in active)
                {
                    line.X -= p.chatSpeed * elapsed;
                    var rect = new Rectangle((int)line.X, line.Y, (int)line.Width + 4, height);
                    int y = FindLane(band, rect, avoid);
                    if (y < 0) continue; // Window moved across all lanes, hide this frame.
                    line.Y = y; rect.Y = y;
                    avoid.Add(rect);
                    using (var glyphs = new GraphicsPath())
                    {
                        glyphs.AddString(line.Text, font.FontFamily, (int)font.Style, font.Size,
                            new PointF(line.X, line.Y), StringFormat.GenericDefault);
                        g.DrawPath(stroke, glyphs);
                        g.FillPath(brush, glyphs);
                    }
                }
            }
        }
    }
}
