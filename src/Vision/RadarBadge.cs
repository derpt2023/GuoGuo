using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace GuoGuo
{
    internal sealed partial class Navigator
    {
        Bitmap badgeLayer;

        static MapMatch BadgeExample(bool near)
        {
            return near ? MapMatch.FromAtlas(1.5, 0) : MapMatch.FromAtlas(16, -9);
        }

        // The launcher uses the same avatar, marks and scale as the HUD.
        // It applies opacity in CSS so dragging never queues native repaints.
        internal Bitmap BadgeSample(bool near)
        {
            var image = new Bitmap(288, 264, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(image))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TranslateTransform(144, 106);
                g.ScaleTransform(2, 2);
                PaintBadge(g, BadgeExample(near), 0, 140);
            }
            return image;
        }

        void DrawBadge(Graphics g, Rectangle screen, Rectangle map, Rectangle player,
            MapMatch match, int view, float k, long now, int opacity)
        {
            if (opacity <= 0) return;
            var point = BadgeCentre(screen, map, player, match.RelativeBearing(view), match.Nearby, k);
            if (opacity >= 100)
            {
                var state = g.Save();
                g.TranslateTransform(point.X, point.Y);
                g.ScaleTransform(k, k);
                PaintBadge(g, match, view, now);
                g.Restore(state);
                return;
            }

            // Composite once so the overlapping portrait, rings and distance
            // label all fade equally. Only the badge needs a reusable surface.
            int half = (int)Math.Ceiling(78 * k);
            int size = half * 2;
            if (badgeLayer == null || badgeLayer.Width != size)
            {
                if (badgeLayer != null) badgeLayer.Dispose();
                badgeLayer = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            }
            using (var layer = Graphics.FromImage(badgeLayer))
            {
                layer.Clear(Color.Transparent);
                layer.SmoothingMode = SmoothingMode.AntiAlias;
                layer.TranslateTransform(half, half);
                layer.ScaleTransform(k, k);
                PaintBadge(layer, match, view, now);
            }
            var bounds = new Rectangle((int)Math.Round(point.X) - half, (int)Math.Round(point.Y) - half, size, size);
            using (var attributes = new ImageAttributes())
            {
                attributes.SetColorMatrix(new ColorMatrix { Matrix33 = opacity / 100f });
                g.DrawImage(badgeLayer, bounds, 0, 0, size, size, GraphicsUnit.Pixel, attributes);
            }
        }

        // Local coordinates use 12 o'clock for forward. Rotate only the
        // directional mark. The avatar and distance stay upright.
        static void DrawWaves(Graphics g, long now)
        {
            for (int i = 0; i < 2; i++)
            {
                float pulse = ((now + 600 * i) % 1200) / 1200f;
                float radius = 32 + pulse * 16;
                int alpha = (int)(255 * (1 - pulse));
                using (var pen = new Pen(Color.FromArgb(alpha, Ink), 6))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    g.DrawArc(pen, -radius, -radius, 2*radius, 2*radius, -126, 72);
                    pen.Width = 3.5f;
                    pen.Color = Color.FromArgb(alpha, Mint);
                    g.DrawArc(pen, -radius, -radius, 2*radius, 2*radius, -126, 72);
                }
            }
        }

        void PaintBadge(Graphics g, MapMatch match, int view, long now)
        {
            int bearing = match.RelativeBearing(view);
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
            var arrow = g.Save();
            g.RotateTransform(bearing);
            if (match.Nearby && !match.DifferentLayers) DrawWaves(g, now);
            else Pointer(g, -34);
            g.Restore(arrow);
            using (var font = new Font("Microsoft YaHei UI", match.DifferentLayers ? 13 : 15, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var text = new SolidBrush(match.DifferentLayers ? Amber : Color.White))
            using (var align = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var bg = new SolidBrush(Ink))
            {
                float half = match.DifferentLayers ? 69 : 60;
                var rect = new RectangleF(-half,51,half*2,24);
                g.FillRectangle(bg,rect);
                string prefix = (view < 0 ? "北向 " : "") + (match.DifferentLayers ? "异层 " : "约 ");
                g.DrawString(prefix + match.Metres + " m",font,text,rect,align);
            }
        }
    }
}
