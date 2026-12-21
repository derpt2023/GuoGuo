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
        static Bitmap Terrain(int seed, int x, int y, int arrow, int view, bool exactPivot = false)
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
                // For co-location tests put the pivot exactly between the
                // middle two pixels. A half-pixel shift is almost a metre.
                if (exactPivot) g.PixelOffsetMode = PixelOffsetMode.Half;
                g.TranslateTransform(96, 96);
                g.RotateTransform(arrow);
                using (var pen = new SolidBrush(Color.FromArgb(0, 212, 245)))
                    g.FillPolygon(pen, new[] { new Point(0, -11), new Point(10, 9),
                        new Point(0, 6), new Point(-10, 9) });
            }
            return b;
        }

        static void CheckCompressedArrow()
        {
            // A bright centre at the rear of the dart survives chroma subsampling.
            // The camera deliberately points away from the character.
            using (var source = Terrain(42, 0, 0, 90, 270))
            using (var encoded = new System.IO.MemoryStream())
            {
                using (var g = Graphics.FromImage(source))
                    g.FillEllipse(Brushes.LightCyan, 88, 93, 6, 6);
                using (var tiny = new Bitmap(source, 72, 72))
                    tiny.Save(encoded, System.Drawing.Imaging.ImageFormat.Jpeg);
                encoded.Position = 0;
                using (var decoded = new Bitmap(encoded))
                {
                    int arrow = MapFrame.Read(decoded).Arrow;
                    Verify(Math.Abs(arrow - 90) <= 15, "compressed arrow " + arrow);
                }
            }
        }

        static void CheckEditedGuide()
        {
            // The guide editor zoomed the map, cropped 10% of its diameter and
            // placed it independently of the game's original HUD.
            using (var game = Terrain(12, 0, 0, 75, 180))
            using (var guide = Terrain(12, 16, -12, 90, 65))
            using (var frame = new Bitmap(1280, 720))
            {
                using (var g = Graphics.FromImage(frame))
                {
                    g.Clear(Color.FromArgb(44, 53, 80));
                    g.DrawImage(guide, new Rectangle(4, 24, 336, 336),
                        new Rectangle(10, 10, 172, 172), GraphicsUnit.Pixel);
                }
                MapFrame remote;
                using (var crop = Frames.GuideMap(frame, new MapRegion(), out remote))
                {
                    Verify(crop.Width >= 300 && Math.Abs(remote.Arrow - 90) <= 15,
                        "automatic magnified guide " + crop.Width + " " + remote.Arrow);
                    var match = MapMatch.Find(MapFrame.Read(game), remote);
                    Verify(match != null && Math.Abs(match.X - 16d/96) < .07 &&
                        Math.Abs(match.Y + 12d/96) < .07, "edited guide terrain");
                    Verify(Math.Abs(match.AtZoom(3).Metres - 12) < 4, "city zoom distance");
                }
                var manual = new MapRegion { x=50, y=50, size=20 };
                using (var crop = Frames.GuideMap(frame, manual, out remote))
                    Verify(crop.Width >= 300 && Math.Abs(remote.Arrow - 90) <= 15, "recover after switching author");
                using (var g = Graphics.FromImage(frame))
                    g.DrawImage(game, new Rectangle(568,288,144,144));
                using (var crop = Frames.GuideMap(frame, manual, out remote))
                    Verify(Math.Abs(remote.Arrow - 75) <= 10, "prefer valid manual calibration");
                using (var g = Graphics.FromImage(frame)) g.Clear(Color.Gray);
                using (var crop = Frames.GuideMap(frame, manual, out remote))
                    Verify(crop.Width == 144 && remote.Arrow < 0, "no fabricated arrow on blank frame");
            }
        }

        static void CheckClippedGuide()
        {
            var manual = new MapRegion { x=14.96, y=26.44, size=55.82 };
            using (var frame = new Bitmap(1920,1080))
            using (var game = Terrain(12, 16, -12, 30, 180, true))
            foreach (int angle in new[] { 0, 45, 115, 180, 265, 270, 300 })
            using (var guide = Terrain(12, 16, -12, angle, 65, true))
            {
                using (var g = Graphics.FromImage(frame))
                {
                    g.Clear(Color.Gray);
                    g.DrawImage(guide, new Rectangle(-10,-24,584,584));
                    g.FillEllipse(Brushes.White,261,308,42,42);
                }
                MapFrame found;
                using (var crop = Frames.GuideMap(frame, manual, out found))
                {
                    int error = Math.Abs(found.Arrow - angle);
                    Verify(found.Arrow >= 0 && Math.Min(error,360-error) <= 15,
                        "clipped " + angle + " got " + found.Arrow);
                    Verify(Math.Abs(found.OffsetX) < 1 && Math.Abs(found.OffsetY) < 1, "centre on pivot");
                    var match = MapMatch.Find(MapFrame.Read(game),found);
                    Verify(match != null && match.Metres <= 1, "co-located with clipped compass " + angle);
                }
            }
        }

        static void CheckLocalDistance()
        {
            using (var game = Terrain(12, 0, 0, 75, 180))
            foreach (int x in new[] { 2, 5, 10, 13, 22, 31 })
            using (var guide = Terrain(12, x, -5, 90, 65))
            {
                var result = MapMatch.Find(MapFrame.Read(game), MapFrame.Read(guide));
                Verify(result != null, "local refinement " + x);
                double dx = result.X - x/96.0, dy = result.Y + 5/96.0;
                double error = Math.Sqrt(dx*dx + dy*dy)*MapMatch.AtlasDiameter*MapMatch.MetresPerPixel/2;
                Verify(error <= 1, "local precision " + x + " error " + error);
            }
        }

        static void CheckTouchingMarker()
        {
            using (var frame = new Bitmap(640,360))
            using (var source = Terrain(12, 0, 0, 260, 310, true))
            {
                using (var g = Graphics.FromImage(frame))
                using (var pin = new SolidBrush(Color.FromArgb(12,142,210)))
                {
                    g.DrawImageUnscaled(source, -2, -7);
                    g.FillEllipse(pin, 95, 97, 13, 14);
                }
                MapFrame guide;
                var old = new MapRegion { x=14.96, y=26.44, size=55.82 };
                using (var crop = Frames.GuideMap(frame, old, out guide))
                    Verify(guide != null && Math.Abs(guide.Arrow-260)<=15, "blue marker touching arrow");
            }
        }

        static void CheckNearBearing()
        {
            // Six metres east. Turn the camera without changing either
            // character's position or the video arrow, checking the actual
            // rendered wave in front, left, behind and right of the avatar.
            var screen = new Rectangle(0,0,960,540);
            using (var source = Terrain(12,3,0,270,65))
            using (var image = new Bitmap(screen.Width,screen.Height))
            using (var g = Graphics.FromImage(image))
            using (var nav = new Navigator())
            foreach (int view in new[] { 0,90,180,270 })
            using (var game = Terrain(12,0,0,75,view))
            {
                var local = MapFrame.Read(game);
                var remote = MapFrame.Read(source);
                var match = MapMatch.Find(local,remote);
                Verify(match != null && match.Nearby && match.ShowBadge, "near match " + view);
                int bearing = match.RelativeBearing(local.View);
                int error = Math.Abs(bearing - (450-view)%360);
                Verify(Math.Min(error,360-error)<15,"relative bearing " + view + " -> " + bearing);

                nav.Observe(local,remote);
                nav.Match(local,remote,null);
                g.Clear(Color.Transparent);
                var radar = new Preferences { radar=true, direction=false };
                nav.Draw(g,screen,Rectangle.Empty,radar,sample:IndicatorSample.Overview);
                Verify(nav.Arrow == remote.Arrow, "preview leaves live heading intact");
                g.Clear(Color.Transparent);
                nav.Draw(g,screen,Rectangle.Empty,radar);
                double theta = bearing*Math.PI/180;
                // Sample the annulus outside the avatar and above the label.
                // At least one of the two moving crests has alpha >= 50%.
                int ahead=0, opposite=0;
                for (int r=22; r<=35; r++)
                foreach (int sign in new[] { 1,-1 })
                {
                    double offset = screen.Height*.23 + sign*r;
                    var pixel = image.GetPixel((int)Math.Round(480+Math.Sin(theta)*offset),
                        (int)Math.Round(270-Math.Cos(theta)*offset));
                    if (pixel.A<50 || pixel.G-pixel.R<65) continue;
                    if (sign>0) ahead++; else opposite++;
                }
                Verify(ahead>0 && opposite==0, "rotating proximity waves " + view);
                g.Clear(Color.Transparent);
                nav.Draw(g,screen,new Rectangle(30,12,108,108),new Preferences { radar=true, nearBadgeOpacity=0 });
                Verify(ProjectionTests.Ink(image,new Rectangle(0,0,160,160)), "zero opacity preserves live heading");
                Verify(!ProjectionTests.Ink(image,new Rectangle(290,70,380,400)), "zero hides live near badge");
            }
        }

        public static void Run()
        {
            CheckCompressedArrow();
            CheckEditedGuide();
            CheckClippedGuide();
            CheckTouchingMarker();
            CheckLocalDistance();
            CheckNearBearing();
            Verify(Navigator.ArcWidth==30,"arc");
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
                nav.Observe(MapFrame.Read(null), MapFrame.Read(null));
                nav.Match(MapFrame.Read(null), MapFrame.Read(null), null);
                Verify(!nav.Active, "missing capture");
                nav.Observe(MapFrame.Read(blank), MapFrame.Read(blank));
                nav.Match(MapFrame.Read(blank), MapFrame.Read(blank), null);
                Verify(!nav.Active, "blank capture");
                long old = nav.Timestamp - Navigator.MaxFixAge - 1;
                nav.Observe(a, a, old);
                nav.Match(a, a, null, old);
                Verify(!nav.Active && nav.Arrow < 0, "late atlas results must not refresh the HUD");
                nav.Observe(MapFrame.Read(game), MapFrame.Read(small));
                nav.Match(MapFrame.Read(game), MapFrame.Read(small), null);
                using (var image = new Bitmap(32, 32)) nav.SetAvatar(image);
                var screen = new Rectangle(0, 0, 960, 540);
                var map = new Rectangle(30, 12, 108, 108);
                var both = new Preferences { radar=true };
                var radar = new Preferences { radar=true, direction=false };
                nav.Draw(g, screen, map, both);
                Verify(nav.Active && ProjectionTests.Ink(target,new Rectangle(0,0,160,160)), "arc");
                Verify(ProjectionTests.Ink(target,new Rectangle(0,250,480,290)), "target east seen from south");
                var player = new Rectangle(12, 250, 322, 278);
                g.Clear(Color.Transparent);
                nav.Draw(g, screen, map, radar, player);
                Verify(!ProjectionTests.Ink(target,player) && ProjectionTests.Ink(target,screen), "badge clear of player");
                nav.SetAvatar(null);
                nav.Observe(MapFrame.Read(game), MapFrame.Read(game));
                nav.Match(MapFrame.Read(game), MapFrame.Read(game), null);
                g.Clear(Color.Transparent);
                nav.Draw(g, screen, map, radar);
                Verify(!ProjectionTests.Ink(target,screen), "co-located badge hidden");
                nav.Draw(g, screen, map, both);
                Verify(ProjectionTests.Ink(target,new Rectangle(0,0,160,160)), "co-location keeps heading");
                nav.Observe(MapFrame.Read(null), MapFrame.Read(null));
                nav.Match(MapFrame.Read(null), MapFrame.Read(null), null);
                nav.Observe(a, null);
                Verify(nav.Arrow == -1,"never show local arrow when video is missing");
                nav.Observe(a, MapFrame.Read(guide));
                Verify(Math.Abs(nav.Arrow-150)<10, "only guide arrow");
                g.Clear(Color.Transparent);
                nav.Draw(g, screen, map, both);
                Verify(nav.Active && ProjectionTests.Ink(target,new Rectangle(0,0,160,160)) &&
                    !ProjectionTests.Ink(target,new Rectangle(0,160,960,380)), "video direction only");
            }
        }
    }
}
