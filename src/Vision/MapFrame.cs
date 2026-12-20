using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace GuoGuo
{
    // All directions use map coordinates. 0 = north, 90 = east, increasing clockwise.
    internal sealed class MapFrame
    {
        const int Radius = 80, Size = Radius * 2;
        const int Half = 16, Side = 2 * Half;
        static readonly float[][] Arrows = CreateArrows();
        readonly byte[] pixels = new byte[Size * Size * 4];
        public readonly int Arrow, Camera;
        public int View { get { return Camera >= 0 ? Camera : Arrow; } }

        public static MapFrame Read(Bitmap source)
        {
            return source == null || source.Width < 30 || source.Height < 30 ? null : new MapFrame(source);
        }

        MapFrame(Bitmap source)
        {
            using (var square = new Bitmap(Size, Size, PixelFormat.Format32bppRgb))
            {
                using (var g = Graphics.FromImage(square))
                {
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    g.DrawImage(source, new Rectangle(0, 0, Size, Size),
                        0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
                }
                var bits = square.LockBits(new Rectangle(0, 0, Size, Size),
                    ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                try { Marshal.Copy(bits.Scan0, pixels, 0, pixels.Length); }
                finally { square.UnlockBits(bits); }
            }
            bool cyan;
            Arrow = ReadArrow(out cyan);
            Camera = cyan ? ReadCamera(source.Width < 84 ? 6 : 3) : -1;
        }

        // Generated once from an analytic dart shape, including the notch in its tail.
        static float[][] CreateArrows()
        {
            var patterns = new float[72][];
            for (int k = 0; k < patterns.Length; k++)
            {
                var template = patterns[k] = new float[Side * Side];
                double s = Math.Sin(k * Math.PI / 36), c = Math.Cos(k * Math.PI / 36);
                for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++)
                {
                    double dx = (x + 0.5 - Half) / Radius, dy = (y + 0.5 - Half) / Radius;
                    double along = dx * s - dy * c, across = Math.Abs(dx * c + dy * s);
                    double edge = Math.Min((0.11 - along) * 0.525 - across, along + 0.066 + across * 0.23);
                    template[y * Side + x] = (float)Math.Max(0, Math.Min(1, 0.5 + edge * 42));
                }
            }
            return patterns;
        }

        int ReadArrow(out bool cyan)
        {
            var mask = new float[Side * Side];
            double mass = 0, mx = 0, my = 0;
            for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                int i = 4 * ((Radius - Half + y) * Size + Radius - Half + x);
                int excess = Math.Min(pixels[i], pixels[i + 1]) - pixels[i + 2];
                float weight = Math.Min(1, Math.Max(0, (excess - 63) / 130f)) *
                               Math.Min(1, Math.Max(0, (pixels[i] - 145) / 70f));
                mask[y * Side + x] = weight;
                mass += weight;
                mx += weight * (x + 0.5 - Half);
                my += weight * (y + 0.5 - Half);
            }
            cyan = mass > 19 && mass < 290 && Math.Abs(mx) < mass * 7 && Math.Abs(my) < mass * 7;
            if (!cyan || mass < 47) return -1;
            mx /= mass;
            my /= mass;
            int angle = -1;
            double best = 0, rival = 0;
            var scores = new double[Arrows.Length];
            for (int k = 0; k < Arrows.Length; k++)
            {
                // The arrow's centre of mass sits just behind its pivot.
                int dx = (int)Math.Round(mx + 1.25 * Math.Sin(k * Math.PI / 36));
                int dy = (int)Math.Round(my - 1.25 * Math.Cos(k * Math.PI / 36));
                if (Math.Abs(dx) > 4 || Math.Abs(dy) > 4) continue;
                float[] template = Arrows[k];
                double dot = 0, norm = 0;
                for (int y = 4; y < Side - 4; y++)
                for (int x = 4; x < Side - 4; x++)
                {
                    float value = template[y * Side + x];
                    dot += value * mask[(y + dy) * Side + x + dx];
                    norm += value * value;
                }
                scores[k] = (2 * dot - norm) / mass - 0.005 * (dx * dx + dy * dy);
                if (scores[k] > best) { angle = k * 5; best = scores[k]; }
            }
            for (int k = 0; k < scores.Length; k++)
                if (Math.Abs(angle - 5 * k) > 40 && Math.Abs(angle - 5 * k) < 320)
                    rival = Math.Max(rival, scores[k]);
            return best > 0.48 && best - rival > 0.010 ? angle : -1;
        }

        // Detect rising and falling edges of the translucent field of view.
        // Clipping local contrast limits the influence of roads and quest markers.
        int ReadCamera(int span)
        {
            var rays = new int[360 * 40];
            var change = new int[360];
            for (int a = 0; a < 360; a++)
            {
                double x = Math.Sin(a * Math.PI / 180), y = -Math.Cos(a * Math.PI / 180);
                for (int d = 0; d < 40; d++)
                {
                    int i = 4 * ((int)(Radius + y * (d + 17)) * Size + (int)(Radius + x * (d + 17)));
                    rays[40 * a + d] = (pixels[i] + pixels[i + 1] + pixels[i + 2]) / 3;
                }
            }
            for (int a = 0; a < 360; a++)
            {
                int after = ((a + span) % 360) * 40, before = ((a + 360 - span) % 360) * 40;
                for (int d = 0; d < 40; d++)
                    change[a] += Math.Max(-24, Math.Min(24, rays[after + d] - rays[before + d]));
            }
            int angle = -1, best = 0;
            for (int a = 0; a < 360; a++)
            {
                int left = change[a], right = -change[(a + 90) % 360];
                int score = left + right + Math.Min(left, right);
                if (Math.Min(left, right) > 220 && score > best)
                {
                    best = score;
                    angle = (a + 45) % 360;
                }
            }
            return best >= 1060 ? angle : -1;
        }

        // Mean luminance and a blue-red colour coordinate over a 3x3 patch.
        public void Sample(int x, int y, int diameter, out int light, out int colour)
        {
            int px = (2 * x + 1) * Radius / diameter, py = (2 * y + 1) * Radius / diameter;
            int r = 0, g = 0, b = 0;
            for (int v = py - 1; v <= py + 1; v++)
            for (int u = px - 1; u <= px + 1; u++)
            {
                int i = 4 * (v * Size + u);
                b += pixels[i]; g += pixels[i + 1]; r += pixels[i + 2];
            }
            light = (r + g * 2 + b) / 36;
            colour = (b - r) / 9;
        }
    }
}
