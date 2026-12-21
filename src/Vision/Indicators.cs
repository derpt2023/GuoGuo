using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace GuoGuo
{
    internal sealed partial class Navigator
    {
        static readonly Color Mint = Color.FromArgb(49, 248, 202);
        static readonly Color Amber = Color.FromArgb(255, 208, 115);
        static readonly Color Ink = Color.FromArgb(17, 53, 60);
        double displayed = -1;
        long lastDraw;

        public void Draw(Graphics g, Rectangle screen, Rectangle map, bool direction, bool radar,
            Rectangle player = default(Rectangle))
        {
            long now = clock.ElapsedMilliseconds;
            int target, view;
            MapMatch match;
            lock (gate)
            {
                target = now < arrowUntil ? heading : -1;
                match = now < expires ? position : null;
                view = camera;
            }
            var blocked = new List<Rectangle>(2);
            float k = Math.Max(.72f, Math.Min(2f, screen.Height / 1080f));
            var state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (direction && target >= 0 && map.Width > 0 && map.Height > 0)
                {
                    double dt = now - lastDraw;
                    double delta = (target - displayed + 540) % 360 - 180;
                    displayed = displayed < 0 || dt > 500 ? target :
                        (displayed + delta * (1 - Math.Exp(-dt / 100)) + 360) % 360;
                    lastDraw = now;
                    int margin = (int)Math.Round(6 * k);
                    var ring = Rectangle.Inflate(map, margin, margin);
                    DrawArc(g, ring, (float)displayed, k);
                    blocked.Add(Rectangle.Inflate(ring, 16, 16));
                }
                if (radar && match != null && screen.Width > 110 && screen.Height > 110)
                    blocked.Add(DrawBadge(g, screen, map, player, match, view, k, now));
            }
            finally { g.Restore(state); }
            Obstacles = blocked.ToArray();
        }

        internal const int ArcWidth = 30;
        static void DrawArc(Graphics g, Rectangle ring, float bearing, float k)
        {
            using (var pen = new Pen(Ink))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                float start = bearing - 90 - ArcWidth / 2f;
                pen.Width = 16 * k;
                pen.Color = Color.FromArgb(82, Mint);
                g.DrawArc(pen, ring, start, ArcWidth);
                pen.Width = 9 * k;
                pen.Color = Color.FromArgb(184, Ink);
                g.DrawArc(pen, ring, start, ArcWidth);
                pen.Width = 6 * k;
                pen.Color = Mint;
                g.DrawArc(pen, ring, start, ArcWidth);
                pen.Width = 2 * k;
                pen.Color = Color.White;
                g.DrawArc(pen, ring, start + 3, ArcWidth - 6);
            }
            var state = g.Save();
            g.TranslateTransform(ring.Left + ring.Width / 2f, ring.Top + ring.Height / 2f);
            g.RotateTransform(bearing);
            g.TranslateTransform(0, -ring.Height / 2f);
            g.ScaleTransform(k, k);
            Pointer(g, 3);
            g.Restore(state);
        }

        static void Pointer(Graphics g, float top)
        {
            var points = new[] { new PointF(0, top - 11), new PointF(9, top + 5),
                                 new PointF(0, top + 2), new PointF(-9, top + 5) };
            using (var outline = new Pen(Ink, 3) { LineJoin = LineJoin.Round })
                g.DrawPolygon(outline, points);
            g.FillPolygon(Brushes.White, points);
        }

        // Move a covered badge to the nearest free edge of a floating player.
        // Its pointer still shows the true relative bearing.
        static PointF AvoidPlayer(Rectangle screen, Rectangle player, PointF point, int gap)
        {
            var safe = Rectangle.Inflate(screen, -gap, -gap);
            var avoid = Rectangle.Inflate(player, gap, gap);
            if (player.IsEmpty || !avoid.Contains(Point.Round(point))) return point;
            var best = point;
            double distance = double.MaxValue;
            foreach (var candidate in new[] { new PointF(avoid.Left, point.Y), new PointF(avoid.Right, point.Y),
                                              new PointF(point.X, avoid.Top), new PointF(point.X, avoid.Bottom) })
            {
                if (!safe.Contains(Point.Round(candidate))) continue;
                double d = Math.Abs(point.X - candidate.X) + Math.Abs(point.Y - candidate.Y);
                if (d < distance) { distance = d; best = candidate; }
            }
            return best;
        }

        Rectangle DrawBadge(Graphics g, Rectangle screen, Rectangle map, Rectangle player,
            MapMatch match, int view, float k, long now)
        {
            bool near = match.Distance < .13;
            var northUp = view < 0;
            if (northUp) view = 0;
            double relative = (match.Bearing - view) * Math.PI / 180;
            double dx = Math.Sin(relative), dy = -Math.Cos(relative);
            float x = screen.Left + screen.Width / 2f, y = screen.Top + screen.Height / 2f;
            if (near) y += screen.Height * .26f;
            else
            {
                // Intersect the bearing ray with a safe inset of the viewport.
                double tx = (screen.Width / 2 - 78 * k) / Math.Max(.0001, Math.Abs(dx));
                double ty = (screen.Height / 2 - 80 * k) / Math.Max(.0001, Math.Abs(dy));
                double t = Math.Min(tx, ty);
                x += (float)(dx * t);
                y += (float)(dy * t);
                // Keep the badge clear of the minimap, preserving the arrow's bearing.
                int gap = (int)Math.Ceiling(72 * k);
                var avoid = Rectangle.Inflate(map, gap, gap);
                if (avoid.Contains((int)x, (int)y))
                {
                    if (tx < ty)
                        y = avoid.Bottom < screen.Bottom - gap ? avoid.Bottom : Math.Max(screen.Top + gap, avoid.Top);
                    else
                        x = avoid.Right < screen.Right - gap ? avoid.Right : Math.Max(screen.Left + gap, avoid.Left);
                }
            }
            var point = AvoidPlayer(screen, player, new PointF(x, y), (int)Math.Ceiling(75 * k));
            x = point.X;
            y = point.Y;
            var state = g.Save();
            g.TranslateTransform(x, y);
            g.ScaleTransform(k, k);
            using (var bg = new SolidBrush(Ink))
            using (var mint = new SolidBrush(match.DifferentLayers ? Amber : Mint))
            {
                g.FillEllipse(bg, -28, -28, 56, 56);
                g.FillEllipse(mint, -25, -25, 50, 50);
                g.FillEllipse(bg, -22, -22, 44, 44);
                if (avatar != null)
                {
                    var clip = g.Save();
                    using (var circle = new GraphicsPath())
                    {
                        circle.AddEllipse(-22, -22, 44, 44);
                        g.SetClip(circle, CombineMode.Intersect);
                        g.DrawImage(avatar, -22, -22, 44, 44);
                    }
                    g.Restore(clip);
                }
                else
                {
                    g.FillEllipse(Brushes.White, -8, -14, 16, 16);
                    g.FillPie(Brushes.White, -14, 3, 28, 19, 180, 180);
                }
            }
            if (near && !match.DifferentLayers)
            {
                for (int i = 0; i < 2; i++)
                {
                    float pulse = ((now + 600 * i) % 1200) / 1200f;
                    float w = 24 + pulse * 28;
                    using (var pen = new Pen(Color.FromArgb((int)(255 * (1 - pulse)), Mint), 4))
                        g.DrawArc(pen, -w, 21 + 16 * pulse, 2 * w, 15, 10, 160);
                }
            }
            else if (!near)
            {
                var arrow = g.Save();
                g.RotateTransform(match.Bearing - view);
                Pointer(g, -34);
                g.Restore(arrow);
            }
            float labelY = near ? -60 : 48;
            using (var font = new Font("Microsoft YaHei UI", match.DifferentLayers ? 13 : 15, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var text = new SolidBrush(match.DifferentLayers ? Amber : Color.White))
            using (var align = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var bg = new SolidBrush(Color.FromArgb(210,Ink)))
            {
                float half = match.DifferentLayers ? 69 : 60;
                var rect = new RectangleF(-half,labelY,half*2,24);
                g.FillRectangle(bg,rect);
                string prefix = (northUp && !near ? "北向 " : "") + (match.DifferentLayers ? "异层 " : "约 ");
                g.DrawString(prefix + match.Metres + " m",font,text,rect,align);
            }
            g.Restore(state);
            int padding = (int)Math.Ceiling(75 * k);
            return new Rectangle((int)x - padding, (int)y - padding, 2 * padding, 2 * padding);
        }
    }
}
