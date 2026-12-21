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
        internal const int Size = 160;
        const int Radius = Size / 2;
        readonly byte[] pixels = new byte[Size * Size * 4];
        public readonly int Arrow, Camera;
        internal readonly double OffsetX, OffsetY;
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
            Arrow = ArrowReader.Read(pixels, out cyan, out OffsetX, out OffsetY);
            Camera = cyan ? ReadCamera(source.Width < 84 ? 6 : 3) : -1;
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

        // Grayscale box sample relative to the centre. Exclude bright HUD markers.
        internal int Light(double x, double y, int step)
        {
            int r=step==1 ? 1 : 3;
            int cx=(int)Math.Floor(Radius+x), cy=(int)Math.Floor(Radius+y);
            if(cx<r || cy<r || cx>=Size-r || cy>=Size-r) return -1;
            int value=0;
            for(int j=cy-r;j<=cy+r;j++)
            for(int i=cx-r;i<=cx+r;i++)
            {
                int p=4*(j*Size+i);
                int l=(29*pixels[p]+150*pixels[p+1]+77*pixels[p+2]) >> 8;
                if(l>213) return -1;
                value+=l;
            }
            return value/((r*2+1)*(r*2+1));
        }

        // Mean luminance and a blue-red colour coordinate over a 3x3 patch.
        public void Sample(int x, int y, int diameter, double scale, out int light, out int colour)
        {
            double pitch = Size * scale / diameter;
            int px = (int)(Radius + (x + .5 - diameter / 2) * pitch);
            int py = (int)(Radius + (y + .5 - diameter / 2) * pitch);
            if (px < 1 || py < 1 || px >= Size - 1 || py >= Size - 1)
            {
                light = 255;
                colour = 0;
                return;
            }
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
