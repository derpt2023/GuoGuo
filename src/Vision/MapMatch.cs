using System;

namespace GuoGuo
{
    // Register two north-up maps of approximately equal scale. Coordinates are
    // measured in radii. The standard minimap covers roughly 356 world units.
    internal sealed class MapMatch
    {
        const int Size = 48, R = Size / 2, MaxShift = 20;
        const int Span = 2 * MaxShift + 1;
        // The standard 214 px HUD circle at 1080p uses the same world scale
        // as a 156 px reference patch covering 260 m. One 256-tile pixel is 4 m.
        internal const double MetresPerPixel = 4;
        const double RadiusMetres = 214 * 260.0 / 156 / 2;
        internal const double AtlasDiameter = RadiusMetres * 2 / MetresPerPixel;
        public readonly double X, Y, Distance;
        public readonly int Bearing;
        public readonly bool DifferentLayers;
        public int Metres { get { return (int)Math.Round(Distance * RadiusMetres); } }
        // Keep the cut-off consistent with the integer distance on the badge.
        // The direction of a sub-metre displacement is dominated by map noise.
        public bool ShowBadge { get { return Metres > 1; } }
        public bool Nearby { get { return Distance < .13; } }
        public int RelativeBearing(int view)
        {
            return view < 0 ? Bearing : (Bearing - view + 360) % 360;
        }

        public static MapMatch FromAtlas(double dx, double dy, bool differentLayers=false)
        {
            return new MapMatch(dx * MetresPerPixel / RadiusMetres, dy * MetresPerPixel / RadiusMetres, differentLayers);
        }

        // Map layers identify different terrain sheets. They provide no
        // altitude, so the measured distance remains strictly horizontal.
        public static MapMatch Between(TeyvatAtlas.Fix game, TeyvatAtlas.Fix video)
        {
            return FromAtlas(video.WorldX-game.WorldX, video.WorldY-game.WorldY,
                game.FloorId != video.FloorId);
        }

        public MapMatch AtZoom(double zoom)
        {
            return zoom > 1 ? new MapMatch(X / zoom, Y / zoom, DifferentLayers) : this;
        }

        internal MapMatch(double dx, double dy, bool differentLayers=false)
        {
            DifferentLayers = differentLayers;
            X = dx;
            Y = dy;
            Distance = Math.Sqrt(X * X + Y * Y);
            Bearing = (360 + (int)Math.Round(180 * Math.Atan2(X, -Y) / Math.PI)) % 360;
        }

        struct Feature
        {
            public int Dx, Dy, ColourX, ColourY, Power;
        }

        static int Clip(int gradient)
        {
            return Math.Max(-24, Math.Min(24, gradient));
        }

        static Feature[] Texture(MapFrame map, double scale)
        {
            var result = new Feature[Size * Size];
            var l = new int[result.Length];
            var c = new int[result.Length];
            for (int i = 0; i < result.Length; i++)
                map.Sample(i % Size, i / Size, Size, scale, out l[i], out c[i]);

            for (int i = 0; i < result.Length; i++)
            {
                double x = i % Size + .5 - R, y = i / Size + .5 - R;
                double r2 = x * x + y * y;
                // Mask the arrow, rim, north label and very bright HUD icons.
                if (r2 < 30 || r2 > 350 || r2 * scale * scale > 432 || l[i] > 209) continue;
                var f = new Feature {
                    Dx = Clip(l[i + 1] - l[i - 1]),
                    Dy = Clip(l[i + Size] - l[i - Size]),
                    ColourX = Clip(c[i + 1] - c[i - 1]),
                    ColourY = Clip(c[i + Size] - c[i - Size])
                };
                f.Power = f.Dx * f.Dx + f.Dy * f.Dy + f.ColourX * f.ColourX + f.ColourY * f.ColourY;
                if (f.Power > 8) result[i] = f;
            }
            return result;
        }

        // A video editor may magnify the map and trim its rim. Keep the game
        // coordinate system fixed while testing different video scales.
        static readonly double[] Scales = { 1, 1.10, .90, 1.20, .80, 1.05, .95 };

        public static MapMatch Find(MapFrame game, MapFrame video)
        {
            if (game == null || video == null || (game.View < 0 && video.View < 0)) return null;
            var a = Texture(game, 1);
            MapMatch match = null;
            double best = 0, zoom = 1;
            foreach (double scale in Scales)
            {
                double score;
                var next = Align(a, Texture(video, scale), out score);
                if (next == null || score <= best) continue;
                match = next;
                best = score;
                zoom = scale;
                if (best > .79) break;
            }
            return match == null ? null : LocalAlignment.Refine(game, video, match, zoom);
        }

        static MapMatch Align(Feature[] a, Feature[] b, out double best)
        {
            var scores = new double[Span * Span];
            best = 0;
            int bx = 0, by = 0;
            for (int dy = -MaxShift; dy <= MaxShift; dy++)
            for (int dx = -MaxShift; dx <= MaxShift; dx++)
            {
                if (dx * dx + dy * dy > MaxShift * MaxShift) continue;
                int sumA = 0, sumB = 0, dot = 0, support = 0;
                int x0 = Math.Max(5, 5 - dx), x1 = Math.Min(Size - 5, Size - 5 - dx);
                int y0 = Math.Max(5, 5 - dy), y1 = Math.Min(Size - 5, Size - 5 - dy);
                // A point at video coordinates (x,y) lies at game coordinates
                // (x+dx,y+dy). Its displacement is also the guide's location.
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    int i = y * Size + x, j = i + dy * Size + dx;
                    if (a[j].Power == 0 || b[i].Power == 0) continue;
                    sumA += a[j].Power;
                    sumB += b[i].Power;
                    dot += a[j].Dx * b[i].Dx + a[j].Dy * b[i].Dy +
                           a[j].ColourX * b[i].ColourX + a[j].ColourY * b[i].ColourY;
                    support++;
                }
                if (support < 95 || Math.Min(sumA, sumB) < 24000) continue;
                double score = dot / Math.Sqrt((double)sumA * sumB);
                scores[(dy + MaxShift) * Span + dx + MaxShift] = score;
                if (score > best) { best = score; bx = dx; by = dy; }
            }
            if (best < 0.47) return null;
            // A strong alternative peak indicates repeating or ambiguous terrain.
            for (int i = 0; i < scores.Length; i++)
                if (scores[i] > best - 0.09 &&
                    (Math.Abs(i % Span - MaxShift - bx) > 2 || Math.Abs(i / Span - MaxShift - by) > 2))
                    return null;
            return new MapMatch((double)bx/R, (double)by/R);
        }
    }
}
