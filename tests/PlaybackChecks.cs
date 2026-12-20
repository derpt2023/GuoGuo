using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

namespace GuoGuo
{
    // Optional integration check. All profiles are temporary and game input stays disabled.
    internal static class PlaybackChecks
    {
        static async Task Wait(Func<bool> predicate, int count, string operation)
        {
            for (int i=0;i<count;i++) { if(predicate()) return; await Task.Delay(100); }
            throw new TimeoutException(operation);
        }

        public static async Task Run(Launcher app, string source, string work)
        {
            await Wait(()=>app.Ready, 150,"launcher");
            bool remote = source.StartsWith("https://",StringComparison.Ordinal);
            var ui = app.View.CoreWebView2;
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
            if (source.StartsWith("https://live.bilibili.com/"))
            {
                for(int i=0; i<200 && chat==0; i++) await Task.Delay(100);
                Console.WriteLine("Incoming messages: " + chat);
                if (chat==0) throw new Exception("No chat received during sample");
                player.Close();
                return;
            }
            if(!remote)
            {
                var path = Path.Combine(work,"字幕.srt");
                File.WriteAllText(path,"1\n00:00:00,200 --> 00:00:01,700\n左转清怪\n\n2\n00:00:02,000 --> 00:00:03,500\n开宝箱\n");
                player.ImportSubtitles(path);
            }
            Exception failure = null;
            try
            {
                await Wait(()=>player.Seconds > 0.6, remote?260:90,"progress");
                Console.WriteLine(player.VideoTitle+" / "+player.Seconds);
                if (!remote)
                {
                    await Wait(()=>player.Seconds >= 2,60,"subtitle playback");
                    await Task.Delay(650);
                    if (player.Seconds > 2.55 || await core.ExecuteScriptAsync("document.querySelector('video').paused") != "true")
                        throw new Exception("Expected subtitle pause");
                    Console.WriteLine("PASS battle pause at " + player.Seconds);
                }
                else player.Command("pause");
                using (var image = await player.CaptureAsync())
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
                }
                var before = player.Seconds;
                player.Command("forward");
                await Wait(()=> player.Seconds > before + 4,50,"forward");
                player.Command("speed");
                await Task.Delay(400);
                string rate = await core.ExecuteScriptAsync("document.querySelector('video').playbackRate");
                if(rate!="1.25") throw new Exception("Unexpected rate: " + rate);
                Console.WriteLine("Rate " + rate);
                await ui.ExecuteScriptAsync("document.querySelector('[data-toggle=immersive]').click()");
                await Task.Delay(500);
                if (await core.ExecuteScriptAsync("document.documentElement.dataset.gg")!="\"immersive\"")
                    throw new Exception("Immersive mode");
                Console.WriteLine("PASS immersive");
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
        }
    }
}
