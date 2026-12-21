using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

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
            using (var chat = new Danmaku())
            // Use the same premultiplied surface as the layered window.
            using (var radar = new Bitmap(screen.Width,screen.Height,PixelFormat.Format32bppPArgb))
            using (var composite = new Bitmap(screen.Width,screen.Height,PixelFormat.Format32bppPArgb))
            using (var hud = Graphics.FromImage(radar))
            using (var g = Graphics.FromImage(composite))
            {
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

        static void CheckMotion(Rectangle screen)
        {
            var prefs = new Preferences { chatSpeed = 50 };
            using (var chat = new Danmaku())
            using (var image = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppPArgb))
            using (var g = Graphics.FromImage(image))
            {
                chat.Enqueue("M");
                double first = 0;
                for (int frame = 0; frame <= 4; frame++)
                {
                    g.Clear(Color.Transparent);
                    chat.Draw(g, screen, prefs, Rectangle.Empty, Rectangle.Empty, frame == 0 ? 2 : .005);
                    double weighted = 0, alpha = 0;
                    for (int y = 18; y < 56; y++)
                    for (int x = 530; x < 590; x++)
                    {
                        int a = image.GetPixel(x, y).A;
                        weighted += x * a;
                        alpha += a;
                    }
                    if (frame == 0) first = weighted / alpha;
                    Check(Math.Abs(first - weighted / alpha - frame * .25) < .05, "quarter-pixel motion " + frame);
                }
                prefs.chatOpacity = 10;
                prefs.chatSize = 48;
                g.Clear(Color.Transparent);
                chat.Draw(g, screen, prefs, Rectangle.Empty, Rectangle.Empty, .005);
                Check(Ink(image, new Rectangle(530, 56, 100, 28)), "rebuild active text after size change");
                for (int y = 18; y < 84; y++)
                for (int x = 530; x < 630; x++)
                    Check(image.GetPixel(x,y).A < 60, "opacity invalidates cached pixels");
                chat.Draw(g, screen, prefs, Rectangle.Empty, Rectangle.Empty, 20);
                Check(!chat.Busy, "remove offscreen comments");
            }
        }

        static void CheckDensity(Rectangle screen)
        {
            var p = Store.ParseLibrary("{\"prefs\":{\"chatArea\":\"bottom\"}}").prefs;
            Check(p.chatDensity == 38 && Danmaku.Band(screen, p).Bottom == screen.Bottom - 18, "old lower band");
            p = Store.ParseLibrary("{\"prefs\":{\"chatArea\":\"full\"}}").prefs;
            Check(p.chatDensity == 100 && Danmaku.Band(screen, p).Height == screen.Height - 36, "old full screen");
            p.chatDensity = -1;
            p.Validate();
            Check(p.chatDensity == 5 && Danmaku.Band(screen, p).Height == p.chatSize + 14, "at least one row");
            using (var chat = new Danmaku())
            using (var image = new Bitmap(screen.Width, screen.Height))
            using (var g = Graphics.FromImage(image))
            {
                for (int i = 0; i < 5; i++) chat.Enqueue("一行弹幕");
                chat.Draw(g, screen, p, Rectangle.Empty, Rectangle.Empty, .6);
                Check(Ink(image, new Rectangle(570,18,70,38)) &&
                    !Ink(image, new Rectangle(570,56,70,304)), "low density restricts rows");
                p.chatArea = "bottom";
                p.chatDensity = 25;
                g.Clear(Color.Transparent);
                chat.Draw(g, screen, p, Rectangle.Empty, Rectangle.Empty, .6);
                var band = Danmaku.Band(screen, p);
                Check(band.Top == 252 && Ink(image, new Rectangle(570,290,70,38)) &&
                    !Ink(image, new Rectangle(0,0,640,252)), "lower quarter and second row");
            }
        }

        static void CheckPause(Rectangle screen)
        {
            var p = new Preferences { chatSpeed = 100 };
            using (var chat = new Danmaku())
            using (var image = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppPArgb))
            using (var g = Graphics.FromImage(image))
            {
                chat.Enqueue("暂停");
                chat.Draw(g, screen, p, Rectangle.Empty, Rectangle.Empty, 1.005);
                chat.Enqueue("等待");
                chat.Paused = true;
                chat.Enqueue("忽略");
                using (var before = (Bitmap)image.Clone())
                {
                    // While stationary, the text must still react to a moving player.
                    g.Clear(Color.Transparent);
                    chat.Draw(g, screen, p, Rectangle.Empty, screen, 5);
                    Check(chat.Busy && !Ink(image, screen), "paused behind player");
                    chat.Draw(g, screen, p, Rectangle.Empty, Rectangle.Empty, 10);
                    Check(Ink(image, new Rectangle(535,18,65,38)), "paused text still visible");
                    for (int y = 18; y < 56; y++)
                    for (int x = 535; x < 600; x++)
                        Check(image.GetPixel(x,y) == before.GetPixel(x,y), "freeze at exact position");

                    chat.Paused = false;
                    g.Clear(Color.Transparent);
                    chat.Draw(g, screen, p, Rectangle.Empty, Rectangle.Empty, .5);
                    for (int y = 18; y < 56; y++)
                    for (int x = 535; x < 600; x++)
                        Check(image.GetPixel(x-50,y) == before.GetPixel(x,y), "resume by one frame only");
                    Check(Ink(image, new Rectangle(590,56,50,38)) &&
                        !Ink(image, new Rectangle(590,94,50,38)), "only the pre-pause queue resumes");
                }
                chat.Paused = true;
                chat.Clear();
                Check(!chat.Busy, "seek while paused");
            }
        }

        public static void Run()
        {
            CheckDistances();
            var screen = new Rectangle(0,0,640,360);
            var prefs = new Preferences { chatSpeed=320, chatSize=24 };
            CheckMotion(screen);
            CheckPause(screen);
            CheckDensity(screen);
            CheckForeground(screen,prefs);
            using (var lines = new Danmaku())
            using (var control = new Danmaku())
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

        public static async Task Preview(CoreWebView2 core, string root)
        {
            await core.ExecuteScriptAsync("go('tools'); $('[data-value=chat]').click()");
            await Task.Delay(150);
            using (var file = File.Create(".cache/chat.png"))
                await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file);
            Check(await core.ExecuteScriptAsync(@"(()=>{
                const el = $('[data-field=chatDensity]');
                if (el.value !== '38') return false;
                el.value = 25;
                el.dispatchEvent(new Event('input', { bubbles:true }));
                const band = $('.chat-screen span');
                const ok = el.nextElementSibling.textContent === '25%' && band.style.height === '25%' &&
                    band.offsetWidth === band.parentNode.clientWidth;
                el.dispatchEvent(new Event('change', { bubbles:true }));
                return ok && $('#page').scrollWidth === $('#page').clientWidth;
            })()") == "true", "density live preview");
            await Task.Delay(250);
            Check(new Store(root).Data.prefs.chatDensity == 25, "saved density");
            await core.ExecuteScriptAsync("$('[data-act=preview]').click()");
            await Task.Delay(600);
            Console.WriteLine("PASS comment density preview and persistence");
        }
    }
}
