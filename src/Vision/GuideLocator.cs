using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace GuoGuo
{
    // Locate the arrow itself when the author has moved or magnified the minimap.
    // The surrounding circle is often clipped by the edge of the video or text.
    internal static class GuideLocator
    {
        internal static Bitmap Find(Bitmap frame, out MapFrame map)
        {
            var crop = Find(frame, false, out map);
            // A blue waypoint or ore marker may touch a wing. Restrict the
            // second pass to the bright turquoise core to split the two.
            return crop ?? Find(frame, true, out map);
        }

        static Bitmap Find(Bitmap frame, bool core, out MapFrame map)
        {
            map = null;
            var region = new Rectangle(0, 0, Math.Min(frame.Width, frame.Height * 46 / 100),
                frame.Height * 46 / 100);
            if (region.Width < 24 || region.Height < 24) return null;
            int stride = Math.Max(1, frame.Height / 400);
            int w = region.Width / stride, h = region.Height / stride;
            bool[] mask = Cyan(frame, region, w, h, stride, core);
            int[] queue = new int[mask.Length];
            var candidates = new List<Rectangle>();
            for (int p = w + 1; p < mask.Length - w - 1; p++)
            {
                if (!mask[p]) continue;
                int left = w, top = h, right = 0, bottom = 0;
                int count = 1;
                mask[p] = false;
                queue[0] = p;
                for (int head = 0; head < count; head++)
                {
                    int at = queue[head], x = at % w, y = at / w;
                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x);
                    bottom = Math.Max(bottom, y);
                    for (int row = at - w; row <= at + w; row += w)
                    for (int n = row - 1; n <= row + 1; n++)
                    {
                        if (!mask[n]) continue;
                        mask[n] = false;
                        queue[count++] = n;
                    }
                }
                int width = right - left + 1, height = bottom - top + 1;
                double fill = (double)count / (width * height);
                int span = Math.Max(width, height) * stride;
                if (span < frame.Height * .014 || span > frame.Height * .085 ||
                    width > height * 1.55 || height > width * 1.55 || fill < .32 || fill > .85) continue;
                int cx = (left + right + 1) * stride / 2;
                int cy = (top + bottom + 1) * stride / 2;
                // Each wing is roughly 1/18 of the diameter from the centre.
                int edge = Math.Min(Math.Min(cx, cy), Math.Min(frame.Width - cx, frame.Height - cy));
                int r = Math.Min(edge, (int)Math.Round(span * 4.35));
                if (r < 16 || r < span * 3.35 || r > frame.Height * .33) continue;
                candidates.Add(new Rectangle(cx - r, cy - r, 2 * r, 2 * r));
            }
            candidates.Sort((a, b) => b.Width.CompareTo(a.Width));
            for (int i = 0; i < Math.Min(candidates.Count, 5); i++)
            {
                var crop = frame.Clone(candidates[i], PixelFormat.Format32bppArgb);
                var found = MapFrame.Read(crop);
                if (found != null && found.Arrow >= 0)
                {
                    map = found;
                    return Center(frame, candidates[i], crop, ref map);
                }
                crop.Dispose();
            }
            return null;
        }

        internal static Bitmap Center(Bitmap frame, Rectangle box, Bitmap crop, ref MapFrame map)
        {
            if (map == null || map.Arrow < 0) return crop;
            // Re-read the source once instead of resampling a JPEG. A guide may
            // clip the rim: shrink symmetrically rather than moving the pivot.
            double dx = map.OffsetX * box.Width / MapFrame.Size;
            double dy = map.OffsetY * box.Height / MapFrame.Size;
            if (Math.Abs(dx) < .75 && Math.Abs(dy) < .75) return crop;
            int x = box.Left + (int)Math.Round(box.Width * .5 + dx);
            int y = box.Top + (int)Math.Round(box.Height * .5 + dy);
            int radius = Math.Min(box.Width / 2, Math.Min(Math.Min(x, frame.Width - x), Math.Min(y, frame.Height - y)));
            if (radius < 16) return crop;
            var centered = frame.Clone(new Rectangle(x - radius, y - radius, radius * 2, radius * 2),
                PixelFormat.Format32bppArgb);
            var found = MapFrame.Read(centered);
            if (found != null && found.Arrow >= 0)
            {
                crop.Dispose();
                map = found;
                return centered;
            }
            centered.Dispose();
            return crop;
        }

        static bool[] Cyan(Bitmap frame, Rectangle region, int w, int h, int stride, bool core)
        {
            var mask = new bool[w * h];
            var line = new byte[region.Width * 4];
            var data = frame.LockBits(region, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                // The one-pixel empty border also bounds the flood fill.
                for (int y = 1; y < h - 1; y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * stride * data.Stride), line, 0, line.Length);
                    for (int x = 1; x < w - 1; x++)
                    {
                        int i = x * stride * 4;
                        int b = line[i], g = line[i + 1], r = line[i + 2];
                        mask[y * w + x] = b >= 174 && g >= (core ? 180 : 114) &&
                            b >= g - 20 && Math.Min(b, g) - r >= 78;
                    }
                }
            }
            finally { frame.UnlockBits(data); }
            return mask;
        }
    }
}
