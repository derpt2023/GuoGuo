using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace GuoGuo
{
    internal enum DialogKind { None, Next, Option, Narration }

    // Read only the relevant strips. Coordinates in the detector are
    // normalized to 720 lines, independent of the launcher's display scaling.
    internal sealed class DialogReader : IDisposable
    {
        // The game bounds are fixed until AutoDialog stops. Keep one pair
        // of bitmaps per strip and share the large pixel array between them.
        private sealed class Strip : IDisposable
        {
            internal Bitmap Source, Target;

            public void Dispose()
            {
                if (Source != null) Source.Dispose();
                if (Target != null) Target.Dispose();
            }
        }

        private readonly Strip caption = new Strip(), choices = new Strip(), narration = new Strip();
        private readonly bool starRail;
        private readonly double scale;
        private readonly Rectangle client;
        private int[] pixels;
        private int width, height;
        private Rectangle sample;

        internal DialogReader(Rectangle client, bool starRail)
        {
            this.client = client;
            this.starRail = starRail;
            scale = client.Height / 720.0;
        }

        public void Dispose()
        {
            caption.Dispose();
            choices.Dispose();
            narration.Dispose();
        }

        // Passing an image instead of a live desktop allows deterministic tests.
        private void Read(Strip strip, Rectangle region, Bitmap image)
        {
            sample = region;
            width = (int)Math.Round(region.Width / scale);
            height = (int)Math.Round(region.Height / scale);
            if (strip.Source == null) strip.Source = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppRgb);
            if (strip.Target == null) strip.Target = new Bitmap(width, height);
            using (var graphics = Graphics.FromImage(strip.Source))
            {
                graphics.CompositingMode = CompositingMode.SourceCopy;
                if (image == null) graphics.CopyFromScreen(region.Location, Point.Empty, region.Size);
                else graphics.DrawImage(image, new Rectangle(Point.Empty, region.Size), region, GraphicsUnit.Pixel);
            }
            using (var graphics = Graphics.FromImage(strip.Target))
            {
                graphics.CompositingMode = CompositingMode.SourceCopy;
                graphics.DrawImage(strip.Source, 0, 0, width, height);
            }
            if (pixels == null || pixels.Length < width * height) pixels = new int[width * height];
            var data = strip.Target.LockBits(new Rectangle(0, 0, width, height),
                                             ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try { Marshal.Copy(data.Scan0, pixels, 0, width * height); }
            finally { strip.Target.UnlockBits(data); }
        }

        private Point ScreenPoint(int x, int y)
        {
            return new Point(sample.X + (int)Math.Round(x * scale),
                             sample.Y + (int)Math.Round(y * scale));
        }

        internal DialogKind Detect(Bitmap image, bool options, out Point point)
        {
            point = Point.Empty;
            double aspect = (double)client.Width / client.Height;
            if (client.Height < 480 || aspect < 1.3 || aspect > 2.6) return DialogKind.None;
            int half = (int)Math.Round(144 * scale);
            int rows = (int)Math.Round(216 * scale);
            Read(caption, new Rectangle(client.Left + client.Width / 2 - half, client.Bottom - rows, half * 2, rows), image);
            if (!Caption())
            {
                // Genshin's black intertitles have no speaker. Check the bottom
                // prompt first so ordinary gameplay needs no extra capture.
                Point marker;
                if (starRail || !Advance(out marker, 54) || !NarrationPrompt()) return DialogKind.None;
                int middle = client.Top + client.Height / 2;
                int radius = (int)Math.Round(60 * scale);
                Read(narration, new Rectangle(client.Left + client.Width / 2 - half, middle - radius,
                    half * 2, radius * 2), image);
                if (!DarkBackground(65) || !Text(8, width - 8, 4, height - 4)) return DialogKind.None;
                point = marker;
                return DialogKind.Narration;
            }
            // A continue marker can linger while options are on screen.
            // Save its screen position before Read replaces the caption strip.
            bool advance = Advance(out point);
            if (options)
            {
                Read(choices, new Rectangle(client.Left + client.Width * 59 / 100, client.Top + client.Height / 4,
                    client.Width * 32 / 100, client.Height * 54 / 100), image);
                Point option;
                if (Choice(out option)) { point = option; return DialogKind.Option; }
            }
            return advance ? DialogKind.Next : DialogKind.None;
        }

        private bool Gold(int x, int y)
        {
            int rgb = pixels[y * width + x];
            int r = (rgb >> 16) & 255, g = (rgb >> 8) & 255, b = rgb & 255;
            return r > 162 && g > 119 && r >= g + 5 && r < g + 104 &&
                   (starRail ? g > b + 13 && g < b + 90 : g > b + 65);
        }

        private bool Light(int x, int y)
        {
            int rgb = pixels[y * width + x];
            return (rgb & 255) > 204 && ((rgb >> 8) & 255) > 204 && ((rgb >> 16) & 255) > 204;
        }

        // Look for colored strokes across the center followed by a distinct
        // line of pale strokes. A solid patch of sky or terrain does not count.
        private bool Caption()
        {
            int center = width / 2;
            int upper = starRail ? 22 : 35, lower = starRail ? 68 : 96;
            int left = 0, right = 0, sum = 0;
            for (int y = upper; y < lower; y++)
                for (int x = center - 56; x < center + 56; x++)
                    if (Gold(x, y) && !Gold(x - 2, y))
                    {
                        if (x < center) left++; else right++;
                        sum += y;
                    }
            if (left < 5 || right < 5 || left + right < 24) return false;
            int nameY = sum / (left + right);
            return Text(8, width - 8, nameY + 14, nameY + 59);
        }

        private bool Text(int fromX, int toX, int fromY, int toY)
        {
            int rows = 0, strokes = 0;
            for (int y = fromY; y < toY; y++)
            {
                int edges = 0;
                for (int x = fromX; x < toX; x++)
                    if (Light(x, y) && !Light(x - 2, y)) edges++;
                if (edges >= 3) rows++;
                strokes += edges;
            }
            return rows >= 5 && strokes >= 35;
        }

        private bool DarkBackground(int percent)
        {
            int dark = 0, count = 0;
            for (int y = 0; y < height; y += 4)
                for (int x = 0; x < width; x += 4)
                {
                    // All three color channels below 32.
                    if ((pixels[y * width + x] & 0xE0E0E0) == 0) dark++;
                    count++;
                }
            return dark * 100 >= count * percent;
        }

        private bool NarrationPrompt()
        {
            // The gold “点击后继续” line spans about 80 pixels at 720p.
            // Require strokes across both sides, separate from the diamond below.
            int center = width / 2, left = 0, right = 0, rows = 0;
            for (int y = height - 92; y < height - 60; y++)
            {
                int edges = 0;
                for (int x = center - 48; x < center + 48; x++)
                    if (Gold(x, y) && !Gold(x - 2, y))
                    {
                        if (x < center - 20) left++;
                        if (x > center + 20) right++;
                        edges++;
                    }
                if (edges >= 6) rows++;
            }
            return rows >= 6 && rows <= 22 && left >= 12 && right >= 12 && DarkBackground(95);
        }

        private bool Advance(out Point point, int range = 66)
        {
            point = Point.Empty;
            int center = width / 2;
            // The ready marker is a small gold diamond (Genshin) or
            // chevron (Star Rail). It moves up/down slightly between frames.
            for (int y = height - range; y < height - 10; y++)
            {
                if (!Gold(center, y)) continue;
                int left = 0, right = 0, outside = 0;
                for (int dy = -8; dy <= 8; dy++)
                {
                    for (int dx = 1; dx <= 9; dx++)
                    {
                        if (Gold(center - dx, y + dy)) left++;
                        if (Gold(center + dx, y + dy)) right++;
                    }
                    if (Gold(center - 13, y + dy) || Gold(center + 13, y + dy)) outside++;
                }
                if (left >= 4 && right >= 4 && Math.Abs(left - right) <= 25 &&
                    left + right < 132 && outside <= 2)
                {
                    point = ScreenPoint(center, y);
                    return true;
                }
            }
            return false;
        }

        private bool Choice(out Point point)
        {
            point = Point.Empty;
            // Ordinary speech bubbles have three dark holes and a light
            // upper/lower body. Star Rail also uses a right-facing arrow.
            for (int y = 17; y < height - 17; y++)
                for (int x = Math.Max(16, width / 7); x < width - 96; x++)
                {
                    if (!Light(x, y - 4) || !Light(x, y + 4) || Light(x - 14, y)
                        || Light(x + 14, y) || Light(x, y - 13) || Light(x, y + 13)) continue;
                    bool bubble = !Light(x, y) && Light(x - 3, y) && Light(x + 3, y)
                                  && (!Light(x - 6, y) || !Light(x - 5, y) || !Light(x - 7, y))
                                  && (!Light(x + 6, y) || !Light(x + 5, y) || !Light(x + 7, y))
                                  && Light(x - 5, y - 4) && Light(x + 5, y - 4)
                                  && Light(x - 5, y + 4) && Light(x + 5, y + 4)
                                  && (Light(x - 10, y) || Light(x - 9, y) || Light(x - 8, y))
                                  && (Light(x + 10, y) || Light(x + 9, y) || Light(x + 8, y));
                    bool arrow = starRail && Light(x, y) && Light(x - 6, y) && Light(x + 6, y)
                                 && Light(x + 1, y - 6) && Light(x + 1, y + 6)
                                 && Light(x + 3, y - 4) && Light(x + 3, y + 4)
                                 && Light(x - 4, y - 1) && Light(x - 4, y + 1)
                                 && !Light(x - 6, y - 5) && !Light(x - 6, y + 5)
                                 && !Light(x + 7, y - 6) && !Light(x + 7, y + 6);
                    if ((bubble || arrow) && BorderClear(x, y) && Text(x + 17, x + 96, y - 12, y + 13))
                    {
                        point = ScreenPoint(x, y);
                        return true;
                    }
                }
            return false;
        }

        private bool BorderClear(int x, int y)
        {
            int lit = 0;
            for (int step = -10; step <= 10; step += 2)
            {
                if (Light(x - 15, y + step)) lit++;
                if (Light(x + 15, y + step)) lit++;
                if (Light(x + step, y - 14)) lit++;
                if (Light(x + step, y + 14)) lit++;
            }
            return lit <= 3;
        }
    }
}
