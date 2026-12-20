using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace GuoGuo
{
    internal static class VisionTests
    {
        static void Verify(bool ok, string name)
        {
            if (!ok) throw new Exception("Vision: " + name);
        }

        // Generate the same terrain at two positions with independent HUD layers.
        static Bitmap Terrain(int seed, int x, int y, int arrow, int view)
        {
            var b = new Bitmap(192, 192);
            using (var g = Graphics.FromImage(b))
            {
                var random = new Random(seed);
                g.Clear(Color.FromArgb(110, 146, 78));
                g.SmoothingMode = SmoothingMode.AntiAlias;
                for (int i = 0; i < 180; i++)
                {
                    using (var brush = new SolidBrush(Color.FromArgb(random.Next(48, 150),
                        random.Next(60, 165), random.Next(65, 159))))
                        g.FillEllipse(brush, random.Next(-80, 250) - x, random.Next(-80, 250) - y,
                            random.Next(8, 52), random.Next(8, 52));
                }
                using (var light = new SolidBrush(Color.FromArgb(58, Color.White)))
                    g.FillPie(light, 0, 0, 192, 192, view - 135, 90);
                g.TranslateTransform(96, 96);
                g.RotateTransform(arrow);
                using (var pen = new SolidBrush(Color.FromArgb(0, 212, 245)))
                    g.FillPolygon(pen, new[] { new Point(0, -11), new Point(10, 9),
                        new Point(0, 6), new Point(-10, 9) });
            }
            return b;
        }

        public static void Run()
        {
            Verify(Navigator.ParseCue("然后向东北方向走", 0) == 45, "东北");
            Verify(Navigator.ParseCue("左转", 30) == 300, "turn across north");
            Verify(Navigator.ParseCue("向右前方走", 330) == 15, "relative diagonal");
            Verify(Navigator.ParseCue("往右转60度", 90) == 150, "relative angle");
            Verify(Navigator.ParseCue("往 270° 看", 90) == 270, "absolute angle");
            Verify(Navigator.ParseCue("这里有东西", 0) == -1, "irrelevant text");
            Verify(Navigator.ParseCue("不要左转", 0) == -1, "negated command");
            using (var game = Terrain(12, 0, 0, 75, 180))
            using (var guide = Terrain(12, 32, -20, 150, 90))
            using (var small = new Bitmap(guide, 64, 64))
            using (var other = Terrain(302, 0, 0, 75, 180))
            using (var blank = new Bitmap(192, 192))
            using (var target = new Bitmap(960, 540))
            using (var g = Graphics.FromImage(target))
            using (var nav = new Navigator())
            {
                var a = MapFrame.Read(game);
                Verify(Math.Abs(a.Arrow - 75) < 10, "arrow " + a.Arrow);
                Verify(Math.Abs(a.Camera - 180) < 10, "camera " + a.Camera);
                var m = MapMatch.Find(a, MapFrame.Read(small));
                Verify(m != null && Math.Abs(m.X - 32.0 / 96) < .05 && Math.Abs(m.Y + 20.0 / 96) < .05, "offset");
                Verify(MapMatch.Find(a, MapFrame.Read(other)) == null, "unrelated terrain");
                Verify(MapMatch.Find(a, a).Distance == 0, "near");
                nav.Analyze(null, null);
                Verify(!nav.Active, "missing capture");
                nav.Analyze(blank, blank);
                Verify(!nav.Active, "blank capture");
                nav.Analyze(game, small);
                using (var image = new Bitmap(32, 32)) nav.SetAvatar(image);
                var screen = new Rectangle(0, 0, 960, 540);
                var map = new Rectangle(30, 12, 108, 108);
                nav.Draw(g, screen, map, true, true);
                Verify(nav.Active && nav.Obstacles.Length == 2, "arc and badge");
                Verify(nav.Obstacles[1].Right < 480, "target east seen from south");
                nav.SetAvatar(null);
                nav.Analyze(game, game);
                nav.Draw(g, screen, map, false, true);
                Verify(nav.Obstacles.Length == 1 && nav.Obstacles[0].Top > 270, "near ripple");
                nav.Analyze(null, null);
                nav.SetCue("向东北");
                nav.Draw(g, screen, map, true, true);
                Verify(nav.Active && nav.Status.Contains("东北") && nav.Obstacles.Length == 1, "caption only");
            }
        }
    }
}
