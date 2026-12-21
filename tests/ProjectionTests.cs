using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace GuoGuo
{
    internal static class ProjectionTests
    {
        static void Check(bool ok, string name)
        {
            if (!ok) throw new Exception("Projection: " + name);
        }

        internal static bool Ink(Bitmap image, Rectangle area)
        {
            for (int y=area.Top; y<area.Bottom; y++)
            for (int x=area.Left; x<area.Right; x++)
                if (image.GetPixel(x,y).A!=0) return true;
            return false;
        }

        static void CheckDistances()
        {
            foreach (bool layers in new[] { false,true })
            {
                foreach (double metres in new[] { 0,.25,1,2,6,48 })
                {
                    MapMatch fix = MapMatch.FromAtlas(metres/4,0,layers);
                    Check(fix.ShowBadge==(metres>1), "one metre threshold");
                    Check(fix.DifferentLayers==layers, "layer retained");
                }
            }
            MapMatch east = MapMatch.FromAtlas(1.5,0);
            Check(east.RelativeBearing(-1)==90 && east.RelativeBearing(120)==330, "north-up fallback and wrap");
        }

        // Compare the composite against the two layers rendered separately.
        // Opaque indicator pixels must win, including the distance label.
        // Empty space around the avatar should still show moving text.
        static void CheckForeground(Rectangle screen, Preferences prefs)
        {
            using (var nav = new Navigator())
            using (var radar = new Bitmap(screen.Width,screen.Height))
            using (var composite = new Bitmap(screen.Width,screen.Height))
            using (var hud = Graphics.FromImage(radar))
            using (var g = Graphics.FromImage(composite))
            {
                var chat = new Danmaku();
                for (int i=0; i<3; i++) chat.Enqueue(new string('M',12));
                chat.Draw(g,screen,prefs,Rectangle.Empty,Rectangle.Empty,.6f);
                nav.Draw(hud,screen,Rectangle.Empty,prefs,sample:IndicatorSample.Overview);
                using (var background = (Bitmap)composite.Clone())
                {
                    nav.Draw(g,screen,Rectangle.Empty,prefs,sample:IndicatorSample.Overview);
                    int covered=0, clear=0;
                    for (int y=20; y<114; y++)
                    for (int x=500; x<576; x++)
                    {
                        var glyph = background.GetPixel(x,y);
                        if (glyph.A==0) continue;
                        var top = radar.GetPixel(x,y);
                        var pixel = composite.GetPixel(x,y);
                        if (top.A==255) { Check(pixel==top,"radar covers comments"); covered++; }
                        if (top.A==0) { Check(pixel==glyph,"no rectangular hole around radar"); clear++; }
                    }
                    Check(covered>40 && clear>40,"glyph intersection with radar");
                }
            }
        }

        public static void Run()
        {
            CheckDistances();
            var screen = new Rectangle(0,0,640,360);
            var prefs = new Preferences { chatSpeed=320, chatSize=24 };
            CheckForeground(screen,prefs);
            var lines = new Danmaku();
            using (var surface = new Bitmap(screen.Width,screen.Height))
            using (var g = Graphics.FromImage(surface))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                for (int i=0; i<3; i++) lines.Enqueue("test " + i);
                lines.Draw(g,screen,prefs,Rectangle.Empty,Rectangle.Empty,.2f);
                for (int i=0; i<3; i++)
                    Check(Ink(surface,new Rectangle(576,18+i*38,64,38)), "parallel rows " + i);
                lines.Clear();
                Check(!lines.Busy,"projection reset");

                // The same long line crosses both foreground surfaces.
                // Its origin at frame 9 is x=64, independent of masking.
                var map = new Rectangle(120,20,140,140);
                var player = new Rectangle(365,10,93,95);
                var control = new Danmaku();
                string message = new string('M',25);
                lines.Enqueue(message); control.Enqueue(message);
                using (var reference = new Bitmap(screen.Width,screen.Height))
                using (var other = Graphics.FromImage(reference))
                {
                    other.SmoothingMode = g.SmoothingMode;
                    for (int frame=1; frame<=11; frame++)
                    {
                        g.Clear(Color.Transparent);
                        other.Clear(Color.Transparent);
                        Rectangle window = frame==10 ? screen : frame==11 ? Rectangle.Empty : player;
                        lines.Draw(g,screen,prefs,frame==11 ? Rectangle.Empty : map,window,.2f);
                        control.Draw(other,screen,prefs,Rectangle.Empty,Rectangle.Empty,.2f);
                        if (frame==9)
                        {
                            var centre = new Rectangle(184,26,12,16);
                            Check(Ink(reference,centre) && !Ink(surface,centre), "under minimap");
                            Check(Ink(surface,new Rectangle(120,25,13,16)), "visible in circular map corner");
                            Check(Ink(reference,player) && !Ink(surface,player), "under player");
                            Check(Ink(surface,new Rectangle(310,20,55,30)) &&
                                Ink(surface,new Rectangle(458,20,55,30)), "visible on both sides");
                            Check(!Ink(surface,new Rectangle(0,56,640,100)), "no change of row");
                            Check(g.IsVisible(190,32) && g.IsVisible(400,32), "HUD clip restored");
                        }
                        if (frame==10) Check(lines.Busy && !Ink(surface,screen), "fully covered and moving");
                    }
                    Check(Ink(surface,new Rectangle(0,18,160,38)), "visible after passing");
                    for (int y=18; y<56; y++)
                    for (int x=0; x<screen.Width; x++)
                        Check(surface.GetPixel(x,y)==reference.GetPixel(x,y), "uninterrupted horizontal motion");
                }
            }
        }
    }
}
