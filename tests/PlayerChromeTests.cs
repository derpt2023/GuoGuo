using System;
using System.Drawing;

namespace GuoGuo
{
    internal static class PlayerChromeTests
    {
        internal static void Preview()
        {
            using (var bar = new PlayerChrome())
            {
                bar.Layout(840,1.5f);
                bar.Title = "纳塔 · 隐秘宝箱收集路线";
                bar.Playing = true;
                bar.Position = 461;
                bar.Duration = 1227;
                bar.Speed = 1.25;
                using (var image = new Bitmap(bar.Width,bar.Height))
                using (var g = Graphics.FromImage(image))
                {
                    bar.Draw(g);
                    image.Save("docs/assets/player.png",System.Drawing.Imaging.ImageFormat.Png);
                }
            }
        }

        internal static void Run()
        {
            using (var bar = new PlayerChrome())
            {
                bar.Title = "锅锅 · 很长的攻略标题 & 路线说明（第 15 集）";
                bar.Duration = 3725;
                bar.Position = 1280;
                bar.Speed = 1.25;
                foreach (float scale in new[] { 1f, 1.25f, 1.5f, 1.75f, 2f })
                    foreach (int width in new[] { 320, 359, 389, 390, 420, 429, 430, 480, 486, 640, 1280, 1920 })
                    {
                        bar.Layout(width, scale);
                        Check(bar.Bounds.Width == width && bar.Height == PlayerChrome.HeightFor(width, scale), "bounds");
                        Check(bar.Box(ChromePart.Title).Width >= 60, "title");
                        for (var a = ChromePart.Play; a <= ChromePart.Progress; a++)
                        {
                            Rectangle r = bar.Box(a);
                            Check(bar.Bounds.Contains(r) && !r.IsEmpty, "outside header");
                            if (PlayerChrome.Button(a)) Check(r.Width >= 26 && r.Height >= 30, "hit area");
                            Check(bar.Hit(new Point(r.Left + r.Width / 2, r.Top + r.Height / 2)) == a, "hit test");
                            Check(!String.IsNullOrEmpty(bar.Hint(a)), "tooltip");
                            for (var b = ChromePart.Play; b < a; b++)
                                Check(!r.IntersectsWith(bar.Box(b)), "overlap");
                        }
                        Check(bar.Hit(new Point(width / 2, bar.Height)) == ChromePart.None, "video hit");
                        var track = bar.Box(ChromePart.Progress);
                        Check(bar.Fraction(track.Left-25)==0 && bar.Fraction(track.Right+40)==1,"clamp seek");
                        bar.Pressed = ChromePart.Progress;
                        bar.ScrubX = track.Left + track.Width/2;
                        Check(Math.Abs(bar.ProgressWidth - track.Width/2.0) <= 1, "drag feedback");
                        bar.Pressed = ChromePart.None;
                        Check(Math.Abs(bar.ProgressWidth - track.Width * bar.Position / bar.Duration) <= .5, "progress");
                        using (var image = new Bitmap(width, bar.Height + 2))
                        using (var g = Graphics.FromImage(image))
                        {
                            bar.Hover = ChromePart.Speed;
                            bar.Playing = width >= 480;
                            bar.Muted = bar.Page = scale > 1;
                            bar.Maximized = width > 640;
                            bar.Draw(g);
                            Check(image.GetPixel(5, bar.Height).A == 0, "paint over video");
                            Check(image.GetPixel(track.Left + 3, track.Top).G >
                                image.GetPixel(track.Right - 3, track.Top).G, "empty progress");
                        }
                    }
                bar.Position = 5000;
                Check(bar.ProgressWidth == bar.Box(ChromePart.Progress).Width, "clamped end");
                bar.Position = -1;
                Check(bar.ProgressWidth == 0, "clamped start");
                foreach (var missing in new[] { 0d, Double.NaN, Double.PositiveInfinity })
                {
                    bar.Duration = missing;
                    Check(!bar.HasDuration && bar.ProgressWidth == 0, "unknown duration");
                }
                Check(PlayerChrome.Clock(3725) == "1:02:05" && PlayerChrome.Clock(9) == "00:09", "time");
            }
        }

        static void Check(bool value, string label)
        {
            if (!value) throw new InvalidOperationException("Player chrome: " + label);
        }
    }
}
