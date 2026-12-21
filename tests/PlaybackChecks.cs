using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

namespace GuoGuo
{
    internal sealed partial class Launcher
    {
        internal bool CommentsPaused { get { return chat.Paused; } }
    }

    // Optional integration check. All profiles are temporary and game input stays disabled.
    internal static class PlaybackChecks
    {
        internal static void CheckOpacity()
        {
            foreach (double value in new[] { 1d, .95, .8, .15 })
            {
                if (Math.Abs(PlayerForm.DisplayOpacity(value, false, true) - value * .5) > .0001 ||
                    Math.Abs(PlayerForm.DisplayOpacity(value, true, true) - Math.Max(.07, value * .12)) > .0001 ||
                    Math.Abs(PlayerForm.DisplayOpacity(value, true, false) - Math.Max(.07, value * .24)) > .0001 ||
                    PlayerForm.DisplayOpacity(value, false, false) != value)
                    throw new Exception("Immersive and combat opacity");
            }
        }

        internal static async Task Wait(Func<bool> predicate, int count, string operation)
        {
            for (int i=0;i<count;i++) { if(predicate()) return; await Task.Delay(100); }
            throw new TimeoutException(operation);
        }

        static async Task WaitForMode(CoreWebView2 core, bool immersive)
        {
            for (int i = 0; i < 30; i++)
            {
                string current = await core.ExecuteScriptAsync("document.documentElement.dataset.gg === 'immersive'");
                if (current == (immersive ? "true" : "false")) return;
                await Task.Delay(100);
            }
            throw new TimeoutException("Immersive mode " + immersive);
        }

        static async Task<string> CheckLogin(CoreWebView2 launcher)
        {
            await launcher.ExecuteScriptAsync("send('login')");
            await Wait(() => Application.OpenForms.OfType<BiliLoginForm>().Any(), 50, "login window");
            var window = Application.OpenForms.OfType<BiliLoginForm>().First();
            try
            {
                var page = window.Controls.OfType<WebView2>().Single();
                await Wait(() => page.CoreWebView2 != null && BiliLoginForm.IsOfficial(page.CoreWebView2.Source),
                    150, "account navigation");
                var core = page.CoreWebView2;
                if (core.Profile.IsInPrivateModeEnabled || core.Settings.IsWebMessageEnabled ||
                    core.Settings.IsPasswordAutosaveEnabled) throw new Exception("Account isolation");
                return core.Profile.ProfilePath;
            }
            finally { window.Close(); }
        }

        public static async Task Run(Launcher app, string source, string work)
        {
            CheckOpacity();
            await Wait(()=>app.Ready, 150,"launcher");
            bool remote = source.StartsWith("https://",StringComparison.Ordinal);
            if (!remote) await app.CheckHistory(work);
            var ui = app.View.CoreWebView2;
            string profile = remote ? await CheckLogin(ui) : null;
            await ui.ExecuteScriptAsync("send('launch',"+ Store.Json.Serialize(source) +")");
            await Wait(()=>Application.OpenForms.OfType<PlayerForm>().Any(),70,"launch");
            var player = Application.OpenForms.OfType<PlayerForm>().First();
            int chat = 0;
            player.Danmaku += msg => chat++;
            player.Notice += msg => Console.WriteLine("Notice: "+msg);
            player.Subtitle += msg => Console.WriteLine("Cue: "+msg);
            var web = player.Controls.OfType<WebView2>().Single();
            await Wait(()=>web.CoreWebView2!=null,120,"WebView2");
            var core = web.CoreWebView2;
            core.IsMuted = true;
            if (remote)
            {
                if (core.Profile.IsInPrivateModeEnabled || core.Profile.ProfilePath != profile)
                    throw new Exception("Player does not share the login profile");
                Console.WriteLine("PASS shared account profile");
            }
            if (source.StartsWith("https://live.bilibili.com/"))
            {
                player.SetBiliOptions(true, true, true);
                player.SetProjection(true);
                for(int i=0; i<200 && chat==0; i++) await Task.Delay(100);
                Console.WriteLine("Incoming messages: " + chat);
                if (chat==0) throw new Exception("No chat received during sample");
                player.Close();
                return;
            }
            if(!remote)
            {
                var path = Path.Combine(work,"字幕.srt");
                File.WriteAllText(path,"1\n00:00:01,000 --> 00:00:01,700\n左转清怪\n\n" +
                    "2\n00:00:02,000 --> 00:00:03,000\n开宝箱\n\n3\n00:00:03,200 --> 00:00:03,700\n前面点亮机关\n");
                player.ImportSubtitles(path);
            }
            Exception failure = null;
            try
            {
                await Wait(()=>player.Seconds > (remote ? 1.8 : .6), remote?260:90,"progress");
                Console.WriteLine(player.VideoTitle+" / "+player.Seconds);
                if (!remote)
                {
                    await Wait(()=>player.Seconds >= 1,60,"subtitle playback");
                    await Task.Delay(650);
                    if (player.Seconds > 1.55 || player.Opacity > .55 || !app.CommentsPaused ||
                        await core.ExecuteScriptAsync("document.querySelector('video').paused") != "true")
                        throw new Exception("Expected subtitle pause");
                    Console.WriteLine("PASS battle pause at " + player.Seconds);
                    await ui.ExecuteScriptAsync("send('command','toggle')");
                    await Wait(()=>player.Seconds > 2.3 && player.Opacity > .9 && !app.CommentsPaused,50,"resume video and comments");
                    Console.WriteLine("PASS manual resume");
                    // A short cue can disappear well before its deadline.
                    await ui.ExecuteScriptAsync("prefs.pauseKeywords = ['点亮机关']; prefs.pauseDelay = 0.8; save()");
                    await Wait(()=>player.Seconds >= 3.5, 30, "custom cue");
                    if (player.Opacity < .9 || !player.Playing) throw new Exception("Faded before pause deadline");
                    await Wait(()=>!player.Playing && player.Opacity < .55, 25, "delayed pause");
                    if (player.Seconds < 3.95 || player.Seconds > 4.75) throw new Exception("Unexpected delayed pause time");
                    Console.WriteLine("PASS delayed custom pause at " + player.Seconds);
                    await ui.ExecuteScriptAsync("send('command','toggle')");
                    await Wait(()=>player.Playing && player.Opacity > .9, 20, "resume after delayed pause");
                    await ui.ExecuteScriptAsync("prefs.pauseDelay = 0.5; save(); send('cue','点亮机关')");
                    await Task.Delay(150);
                    await core.ExecuteScriptAsync("document.querySelector('video').pause()");
                    await Task.Delay(600);
                    if (player.Playing || player.Opacity < .9) throw new Exception("Pending cue survived manual pause");
                    if (!app.CommentsPaused) throw new Exception("Comments still moving during manual pause");
                    Console.WriteLine("PASS manual pause cancels pending cue and freezes comments");
                    var area = Screen.FromControl(player).WorkingArea;
                    if (Math.Abs(player.Left-area.Left-12)>2 || Math.Abs(player.Bottom-area.Bottom+12)>2)
                        throw new Exception("Bottom left dock");
                }
                else player.Command("pause");
                using (var image = await player.CaptureSourceAsync())
                {
                    if(image==null)throw new Exception("Capture failed");
                    int max = 0, min = 255;
                    for(int y=0;y<image.Height;y+=8)
                    for(int x=0;x<image.Width;x+=8)
                    {
                        int b = image.GetPixel(x,y).G;
                        min = Math.Min(min,b); max = Math.Max(max,b);
                    }
                    if(max - min < 10) throw new Exception("Empty frame");
                    Console.WriteLine("PASS video frame " + image.Size);
                    using (var corner = await player.CaptureSourceAsync(true))
                    {
                        if (corner == null || Frames.Locate(corner.Size, new MapRegion()) !=
                            Frames.Locate(image.Size, new MapRegion())) throw new Exception("Map framing");
                        Console.WriteLine("PASS map frame " + corner.Size);
                    }
                }
                var before = player.Seconds;
                player.Command("forward");
                await Wait(()=> player.Seconds > before + 4,50,"forward");
                player.Command("speed");
                await Task.Delay(400);
                string rate = await core.ExecuteScriptAsync("document.querySelector('video').playbackRate");
                if(rate!="1.25") throw new Exception("Unexpected rate: " + rate);
                Console.WriteLine("Rate " + rate);
                double original = player.Opacity;
                const string changeMode = "document.querySelector('[data-toggle=immersive]').click()";
                await ui.ExecuteScriptAsync(changeMode);
                await Wait(() => Math.Abs(player.Opacity - original * .24) < .01, 30, "immersive fade");
                await WaitForMode(core, true);
                await ui.ExecuteScriptAsync(changeMode);
                await Wait(() => Math.Abs(player.Opacity - original) < .01, 30, "immersive restore");
                await WaitForMode(core, false);
                Console.WriteLine("PASS immersive fade and restore");
                player.Close();
                await Task.Delay(350);
                var item = new Store(work).Data.items.First();
                if(item.seconds < before + 4) throw new Exception("Progress lost");
                Console.WriteLine("PASS persisted " + item.seconds + "s");
            }
            catch (Exception problem) { failure = problem; }
            if (failure != null)
            {
                Console.WriteLine(await core.ExecuteScriptAsync("[location.hostname,document.title,document.querySelector('video')?.readyState,document.querySelector('video')?.paused,document.body?.innerText.slice(0,180)]"));
                throw failure;
            }
            if (!remote)
            {
                var saved = new Store(work).Data.items.First();
                await ui.ExecuteScriptAsync("go('library'); document.querySelector('.secondary[data-act=open]').click()");
                await Wait(() => Application.OpenForms.OfType<PlayerForm>().Any(), 50, "resume button");
                var reopened = Application.OpenForms.OfType<PlayerForm>().Single();
                await Wait(() => reopened.HasProgress, 90, "local playback after resume");
                if (reopened.Source != saved.source || Math.Abs(reopened.Seconds - saved.seconds) > 1)
                    throw new Exception("Did not resume the local file at the saved position");
                reopened.Command("pause");
                reopened.Command("back");
                await Wait(() => reopened.Seconds < saved.seconds - 3, 50, "seek before shutdown");
                double final = reopened.Seconds;
                app.Close();
                var closed = new Store(work).Data.items.First();
                if (closed.source != saved.source || Math.Abs(closed.seconds - final) > .01)
                    throw new Exception("Lost final position on launcher shutdown");
                Console.WriteLine("PASS local resume button and launcher shutdown");
            }
        }
    }
}
