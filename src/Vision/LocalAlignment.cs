using System;

namespace GuoGuo
{
    // Refine a trusted coarse alignment on the original 160-pixel grid. One
    // coarse cell alone spans roughly 7.4 m outside cities. Fit scale together
    // with displacement, since a guide may have trimmed the circle's rim.
    internal static class LocalAlignment
    {
        const int Size = MapFrame.Size;
        const double R = Size / 2.0;

        internal static MapMatch Refine(MapFrame game, MapFrame video, MapMatch coarse, double scale)
        {
            if (game == video) return coarse;
            var points = new MapDetail[MapDetail.Capacity];
            int count = MapDetail.Extract(game, points);
            if (count < 100) return coarse;
            var light = new short[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                light[y * Size + x] = (short)video.Light(x + .5 - R, y + .5 - R, 1);

            double x0 = coarse.X * R, y0 = coarse.Y * R, best = .36;
            double dx = x0, dy = y0, zoom = scale;
            for (double step = 1.6; step >= .1; step *= .5)
            {
                double x = dx, y = dy, z = zoom;
                for (int k = -1; k <= 1; k++)
                for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    double tx = x + i * step, ty = y + j * step, s = z + k * step / 50;
                    double score = Score(points, count, light, tx, ty, s);
                    if (score <= best) continue;
                    best = score;
                    dx = tx;
                    dy = ty;
                    zoom = s;
                }
            }
            return dx == x0 && dy == y0 ? coarse : new MapMatch(dx / R, dy / R);
        }

        static double Sample(short[] image, int p, double x, double y)
        {
            int a = image[p], b = image[p + 1], c = image[p + Size], d = image[p + Size + 1];
            if ((a | b | c | d) < 0) return -1;
            return (a + (b - a) * x) * (1 - y) + (c + (d - c) * x) * y;
        }

        static double Score(MapDetail[] points, int count, short[] image, double dx, double dy, double scale)
        {
            double dot = 0, left = 0, right = 0;
            int support = 0;
            for (int i = 0; i < count; i++)
            {
                var f = points[i];
                double x = (f.X - dx) * scale, y = (f.Y - dy) * scale;
                double r2 = x * x + y * y;
                if (r2 < 289 || r2 > 4489) continue;
                x += R - .5; y += R - .5;
                int p = (int)y * Size + (int)x;
                x -= (int)x; y -= (int)y;
                double a = Sample(image, p - 3, x, y), b = Sample(image, p + 3, x, y);
                double c = Sample(image, p - 3 * Size, x, y), d = Sample(image, p + 3 * Size, x, y);
                if (a < 0 || b < 0 || c < 0 || d < 0) continue;
                double gx = b - a, gy = d - c;
                double energy = gx * gx + gy * gy, weight = 1 / Math.Sqrt(energy + 256);
                dot += (gx * f.Dx + gy * f.Dy) * weight;
                left += f.Dx * f.Dx + f.Dy * f.Dy;
                right += energy * weight * weight;
                support++;
            }
            return support < 90 || right < 20 ? 0 : dot / Math.Sqrt(left * right);
        }
    }
}
