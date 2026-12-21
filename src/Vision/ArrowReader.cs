using System;

namespace GuoGuo
{
    internal static class ArrowReader
    {
        const int Size = MapFrame.Size, Radius = Size / 2;
        const int Half = 16, Side = 2 * Half;
        static readonly float[][] Arrows = CreateArrows();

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

        // The cyan silhouette is almost equilateral. A small luminous spot
        // over the tail distinguishes the two rear corners from the tip.
        internal static int Read(byte[] pixels, out bool cyan, out double offsetX, out double offsetY)
        {
            int angle = Read(pixels, false, out cyan, out offsetX, out offsetY);
            if (angle >= 0) return angle;
            bool core;
            angle = Read(pixels, true, out core, out offsetX, out offsetY);
            cyan |= core;
            return angle;
        }

        static int Read(byte[] pixels, bool core, out bool cyan, out double offsetX, out double offsetY)
        {
            offsetX = offsetY = 0;
            var mask = new float[Side * Side];
            var light = new float[Side * Side];
            double mass = 0, mx = 0, my = 0, norm = 0;
            for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                int i = 4 * ((Radius - Half + y) * Size + Radius - Half + x);
                int excess = Math.Min(pixels[i], pixels[i + 1]) - pixels[i + 2];
                float weight = Math.Min(1, Math.Max(0, (excess - 48) / 130f)) *
                               Math.Min(1, Math.Max(0, (pixels[i] - 120) / 70f));
                if (core) weight *= Math.Min(1, Math.Max(0, (pixels[i+1] - 150) / 46f));
                mask[y * Side + x] = weight;
                light[y * Side + x] = (29*pixels[i]+150*pixels[i+1]+77*pixels[i+2]) / 256f;
                mass += weight;
                mx += weight * (x + 0.5 - Half);
                my += weight * (y + 0.5 - Half);
                norm += weight*weight;
            }
            cyan = mass > 30 && mass < 300 && Math.Abs(mx) < mass * 7 && Math.Abs(my) < mass * 7;
            if (!cyan) return -1;
            mx /= mass;
            my /= mass;
            if (Math.Abs(mx)>4.5 || Math.Abs(my)>4.5) return -1;
            int angle = -1;
            double best = double.NegativeInfinity, rival = 0;
            var scores = new double[Arrows.Length];
            var raw = new double[Arrows.Length];
            for (int k = 0; k < Arrows.Length; k++)
            {
                double s=Math.Sin(k*Math.PI/36), c=Math.Cos(k*Math.PI/36);
                double tx = mx + 1.25*s;
                double ty = my - 1.25*c;
                int dx = (int)Math.Floor(tx), dy = (int)Math.Floor(ty);
                float fx = (float)(tx-dx), fy = (float)(ty-dy);
                float[] template = Arrows[k];
                double dot = 0, length = 0;
                for (int y = 6; y < Side - 6; y++)
                for (int x = 6; x < Side - 6; x++)
                {
                    float value = template[y * Side + x];
                    if(value == 0) continue;
                    int i = (y + dy) * Side + x + dx;
                    dot += value * ((mask[i]*(1-fx)+mask[i+1]*fx)*(1-fy)+
                                   (mask[i+Side]*(1-fx)+mask[i+Side+1]*fx)*fy);
                    length += value * value;
                }
                raw[k] = dot/Math.Sqrt(norm*length);
                scores[k] = raw[k] + Math.Max(0, TailLight(light, mx, my, s, c) - 148) * .0015;
                if (scores[k] > best) { angle = k * 5; best = scores[k]; }
            }
            for (int k = 0; k < scores.Length; k++)
                if (Math.Abs(angle - 5 * k) > 40 && Math.Abs(angle - 5 * k) < 320)
                    rival = Math.Max(rival, scores[k]);
            if (raw[angle/5] <= .81 || best - rival <= .0065) return -1;
            // The centre of the bounding box moves with the longest wing.
            // Recover the pivot of the same template used to score the dart.
            offsetX = mx + 1.25 * Math.Sin(angle * Math.PI / 180);
            offsetY = my - 1.25 * Math.Cos(angle * Math.PI / 180);
            return angle;
        }

        static double TailLight(float[] light, double mx, double my, double s, double c)
        {
            double x0 = mx-3.7*s+Half-0.5, y0 = my+3.7*c+Half-0.5;
            double bright=0, total=0;
            for(int i=(int)y0-2;i<=(int)y0+3;i++)
            for(int j=(int)x0-2;j<=(int)x0+3;j++)
            {
                double w=Math.Max(0,7-(i-y0)*(i-y0)-(j-x0)*(j-x0));
                bright+=light[i*Side+j]*w;
                total+=w;
            }
            return bright / total;
        }
    }
}
