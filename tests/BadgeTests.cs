using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace GuoGuo
{
    internal static class BadgeTests
    {
        static void Check(bool ok, string name)
        {
            if (!ok) throw new Exception("Badge: " + name);
        }

        public static void Run()
        {
            var prefs = Store.Json.Deserialize<Preferences>("{\"radar\":true}");
            prefs.Validate();
            Check(prefs.badgeOpacity == 100 && prefs.nearBadgeOpacity == 75, "older profiles");
            prefs.badgeOpacity = -2;
            prefs.nearBadgeOpacity = 189;
            prefs.Validate();
            Check(prefs.badgeOpacity == 0 && prefs.nearBadgeOpacity == 100, "limits");

            using (var nav = new Navigator())
            using (var portrait = new Bitmap(96,96))
            {
                using (var g = Graphics.FromImage(portrait)) g.Clear(Color.Crimson);
                nav.SetAvatar(portrait);
                using (var sample = nav.BadgeSample(true))
                    Check(sample.GetPixel(sample.Width/2, 106).ToArgb() == Color.Crimson.ToArgb(), "preview avatar");
                foreach (int h in new[] { 720,1080,2160 }) CheckOpacity(nav,h);
            }
        }

        static void CheckOpacity(Navigator nav, int height)
        {
            var screen = new Rectangle(0,0,height * 16/9,height);
            var map = new Rectangle(50,50,150,150);
            int x = screen.Width/2 + (int)Math.Round(height*.23), y = height/2;
            int label = y + (int)(63 * Math.Max(.72, height/1080.0));
            using (var surface = new Bitmap(screen.Width,height,PixelFormat.Format32bppPArgb))
            using (var g = Graphics.FromImage(surface))
            {
                var style = new Preferences { radar = true };
                nav.Draw(g,screen,map,style,sample:IndicatorSample.Nearby);
                Check(Math.Abs(surface.GetPixel(x,y).A - 191) <= 1, "default nearby " + height);
                g.Clear(Color.Transparent);
                style.badgeOpacity = 0;
                style.nearBadgeOpacity = 40;
                nav.Draw(g,screen,map,style,sample:IndicatorSample.Nearby);
                var centre = surface.GetPixel(x,y);
                Check(Math.Abs(centre.A - 102) <= 1 && centre.R > 210, "whole portrait fades once");
                Check(Math.Abs(surface.GetPixel(x,label).A - 102) <= 1, "distance opacity");
                g.Clear(Color.Transparent);
                style.badgeOpacity = 100;
                style.nearBadgeOpacity = 0;
                nav.Draw(g,screen,map,style,sample:IndicatorSample.Nearby);
                Check(!ProjectionTests.Ink(surface,new Rectangle(x-40,y-40,80,80)), "zero hides nearby");
                Check(!nav.Active && nav.Arrow < 0, "no preview data in tracker");
                g.Clear(Color.Transparent);
                style.badgeOpacity = 40;
                nav.Draw(g,screen,map,style,sample:IndicatorSample.Overview);
                // Locate the portrait by colour, independently of the camera bearing.
                int max = 0;
                for (int iy=0; iy<height/2; iy+=4)
                for (int ix=screen.Width*3/4; ix<screen.Width; ix+=4)
                {
                    Color c = surface.GetPixel(ix,iy);
                    if (c.R > 200 && c.G < 50) max = Math.Max(max,(int)c.A);
                }
                Check(Math.Abs(max - 102) <= 1, "regular independent of nearby " + height);
            }
        }

        public static async Task Preview(CoreWebView2 core, string root)
        {
            await core.ExecuteScriptAsync("go('tools')");
            string loaded = @"Array.from(document.querySelectorAll('.badge-scene img')).filter(i => i.naturalWidth > 0).length";
            for (int i = 0; i < 40 && await core.ExecuteScriptAsync(loaded) != "2"; i++) await Task.Delay(50);
            Check(await core.ExecuteScriptAsync(loaded) == "2", "two native renders");
            string change = @"(()=>{
                const el = document.querySelector('[data-field=nearBadgeOpacity]');
                el.focus();
                el.value = 36;
                el.dispatchEvent(new Event('input', {bubbles:true}));
                const opacity = name => getComputedStyle(document.querySelector('[data-sample=' + name + ']')).opacity;
                const live = opacity('near') === '0.36' && opacity('normal') === '1' && el.nextElementSibling.textContent === '36%';
                el.dispatchEvent(new Event('change', {bubbles:true}));
                return live;
            })()";
            Check(await core.ExecuteScriptAsync(change) == "true", "live opacity and label");
            await Task.Delay(250);
            var prefs = new Store(root).Data.prefs;
            Check(prefs.nearBadgeOpacity == 36 && prefs.badgeOpacity == 100, "saved values");
            Check(await core.ExecuteScriptAsync("document.activeElement.dataset.field === 'nearBadgeOpacity'") == "true", "keyboard focus after save");
            await core.ExecuteScriptAsync(@"{
                const slider = document.querySelector('[data-field=badgeOpacity]');
                slider.value = 0;
                slider.dispatchEvent(new Event('input', {bubbles:true}));
                slider.dispatchEvent(new Event('change', {bubbles:true}));
            }");
            await Task.Delay(250);
            prefs = new Store(root).Data.prefs;
            Check(prefs.badgeOpacity == 0 && prefs.nearBadgeOpacity == 36, "independent values");
            await core.ExecuteScriptAsync("document.querySelector('[data-act=resetBadge]').click()");
            await Task.Delay(250);
            prefs = new Store(root).Data.prefs;
            Check(prefs.badgeOpacity == 100 && prefs.nearBadgeOpacity == 75 && prefs.radar, "reset only opacity");
            Check(await core.ExecuteScriptAsync("$('#page').scrollWidth === $('#page').clientWidth") == "true", "small layout");
            await core.ExecuteScriptAsync("document.querySelector('[data-act=preview][data-value=near]').click()");
            Console.WriteLine("PASS badge samples, sliders, persistence and reset");
        }
    }
}
