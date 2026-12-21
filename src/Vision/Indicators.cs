using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace GuoGuo
{
    internal enum IndicatorSample { None, Overview, Nearby }

    internal sealed partial class Navigator
    {
        static readonly Color Mint = Color.FromArgb(49, 248, 202);
        static readonly Color Amber = Color.FromArgb(255, 208, 115);
        static readonly Color Ink = Color.FromArgb(17, 53, 60);
        double displayed = -1;
        long lastDraw;

        public void Draw(Graphics g, Rectangle screen, Rectangle map, Preferences prefs,
            Rectangle player = default(Rectangle), IndicatorSample sample = IndicatorSample.None)
        {
            long now = clock.ElapsedMilliseconds;
            int target, view;
            MapMatch match;
            if (sample == IndicatorSample.None)
            {
                lock (gate)
                {
                    target = prefs.direction && now < arrowUntil ? heading : -1;
                    match = prefs.radar && now < expires ? position : null;
                    view = camera;
                }
            }
            else
            {
                // Never put synthetic data into the tracker. Live fixes can
                // continue arriving throughout the eight-second preview.
                target = sample == IndicatorSample.Overview ? 45 : -1;
                match = BadgeExample(sample == IndicatorSample.Nearby);
                view = 0;
            }
            float k = Math.Max(.72f, Math.Min(2f, screen.Height / 1080f));
            var state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (target >= 0 && map.Width > 0 && map.Height > 0)
                {
                    float bearing = sample == IndicatorSample.None ? SmoothHeading(target, now) : target;
                    int margin = (int)Math.Round(6 * k);
                    var ring = Rectangle.Inflate(map, margin, margin);
                    DrawArc(g, ring, bearing, k);
                }
                if (match != null && screen.Width > 110 && screen.Height > 110)
                {
                    int opacity = match.Nearby ? prefs.nearBadgeOpacity : prefs.badgeOpacity;
                    DrawBadge(g, screen, map, player, match, view, k, now, opacity);
                }
            }
            finally { g.Restore(state); }
        }

        float SmoothHeading(int target, long now)
        {
            double dt = now - lastDraw;
            double delta = (target - displayed + 540) % 360 - 180;
            displayed = displayed < 0 || dt > 500 ? target :
                (displayed + delta * (1 - Math.Exp(-dt / 100)) + 360) % 360;
            lastDraw = now;
            return (float)displayed;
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

        static PointF BadgeCentre(Rectangle screen, Rectangle map, Rectangle player,
            int bearing, bool near, float k)
        {
            double relative = bearing * Math.PI / 180;
            double dx = Math.Sin(relative), dy = -Math.Cos(relative);
            // The badge moves in from the edge when nearby. Keep it on the
            // same ray from the character, even as the camera rotates.
            double tx = (screen.Width / 2f - 78 * k) / Math.Max(.0001, Math.Abs(dx));
            double ty = (screen.Height / 2f - 80 * k) / Math.Max(.0001, Math.Abs(dy));
            double t = Math.Min(tx, ty);
            if (near) t = Math.Min(t, .23 * Math.Min(screen.Width, screen.Height));
            float x = screen.Left + screen.Width / 2f + (float)(dx * t);
            float y = screen.Top + screen.Height / 2f + (float)(dy * t);
            int gap = (int)Math.Ceiling(75 * k);
            var avoid = Rectangle.Inflate(map, gap, gap);
            if (!map.IsEmpty && avoid.Contains((int)x, (int)y))
            {
                if (tx < ty)
                    y = avoid.Bottom < screen.Bottom - gap ? avoid.Bottom : Math.Max(screen.Top + gap, avoid.Top);
                else
                    x = avoid.Right < screen.Right - gap ? avoid.Right : Math.Max(screen.Left + gap, avoid.Left);
            }
            return AvoidPlayer(screen, player, new PointF(x, y), gap);
        }
    }
}
