using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace GuoGuo
{
    internal sealed partial class Launcher
    {
        const string Guide = "https://www.bilibili.com/video/BV0000000000/";

        static void ServeGuide(CoreWebView2 core)
        {
            const string html = @"<!doctype html><video></video><script>
              const initial = location.search === '?p=2';
              document.title = initial ? 'P2' : 'P4';
              window.v = document.querySelector('video');
              Object.defineProperties(v, {
                videoWidth:{value:640}, videoHeight:{value:360}, readyState:{value:4},
                duration:{value:120}, paused:{value:false}, currentSrc:{value:'blob:guide'},
                currentTime:{value:initial ? 17 : 0, writable:true}
              });
            </script>";
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += (s, e) =>
            {
                e.Response = e.ResourceContext == CoreWebView2WebResourceContext.Document
                    ? core.Environment.CreateWebResourceResponse(new MemoryStream(Encoding.UTF8.GetBytes(html)),
                        200, "OK", "Content-Type: text/html; charset=utf-8")
                    : core.Environment.CreateWebResourceResponse(null, 404, "Unavailable", "");
            };
        }

        async Task<CoreWebView2> OpenGuide(bool resume)
        {
            if (resume)
            {
                string selected = await View.CoreWebView2.ExecuteScriptAsync(
                    "document.querySelector('.secondary[data-act=open]')?.dataset.value");
                if (selected != Store.Json.Serialize(Guide + "?p=4"))
                    throw new Exception("Incorrect resume button link");
                Item("open", Store.Json.Deserialize<string>(selected));
            }
            else Launch(Guide + "?p=2");

            // On this same UI turn, intercept requests before EnsureCoreWebView2Async
            // completes and the real player starts its first navigation.
            var view = player.Controls.OfType<WebView2>().Single();
            Exception failure = null;
            if (view.CoreWebView2 != null) ServeGuide(view.CoreWebView2);
            else view.CoreWebView2InitializationCompleted += (sender, args) =>
            {
                if (!args.IsSuccess) { failure = args.InitializationException; return; }
                try { ServeGuide(view.CoreWebView2); }
                catch (Exception ex)
                {
                    view.CoreWebView2.NavigationStarting += (s, e) => e.Cancel = true;
                    failure = ex;
                }
            };
            await PlaybackChecks.Wait(() => failure != null || player.HasProgress, 160, "offline video");
            if (failure != null) throw new InvalidOperationException("Offline player initialization", failure);
            return view.CoreWebView2;
        }

        static Entry SavedGuide(string work, double seconds)
        {
            var item = new Store(work).Data.items.Single();
            if (!item.favorite || item.source != Guide + "?p=4" || item.title != "P4" || item.seconds != seconds)
                throw new Exception("Unexpected history: " + item.source + " / " + item.title + " / " + item.seconds);
            return item;
        }

        internal async Task CheckHistory(string work)
        {
            var core = await OpenGuide(false);
            await PlaybackChecks.Wait(() => current.seconds == 17, 40, "initial P2 position");
            var ui = View.CoreWebView2;
            await ui.ExecuteScriptAsync("document.querySelector('[data-act=favorite]').click()");
            await PlaybackChecks.Wait(() => current.favorite, 40, "favorite P2");

            P.pauseDelay = 10;
            Configure();
            await core.ExecuteScriptAsync(@"v.currentTime=5;
                window.line = document.body.appendChild(document.createElement('div'));
                line.className='subtitle-item-text'; line.textContent='镇守'");
            await PlaybackChecks.Wait(() => cues.Due.HasValue, 30, "P2 pending pause");
            var deadline = cues.Due;
            await core.ExecuteScriptAsync("v.currentTime=17; v.dispatchEvent(new Event('seeking'))");
            await PlaybackChecks.Wait(() => cues.Due > deadline && player.Seconds == 17, 30, "same cue after seek");

            // The address and title change one report before the old media clock resets.
            bool switched = false;
            core.WebMessageReceived += (s, e) => { if (e.WebMessageAsJson.Contains("\"title\":\"P4\"")) switched = true; };
            await core.ExecuteScriptAsync("line.remove(); history.pushState({}, '', '?p=4&cid=222&t=17'); document.title='P4'");
            await PlaybackChecks.Wait(() => switched, 40, "part transition");
            if (cues.Due.HasValue || cueTimer.Enabled) throw new Exception("Pending pause crossed parts");
            P.pauseDelay = 0;
            Configure();
            Console.WriteLine("PASS repeated caption after seek and cancel on part change");
            if (player.Source != Guide + "?p=2" || player.Seconds != 17)
                throw new Exception("P4 inherited P2's position");
            await core.ExecuteScriptAsync("v.currentTime=0");
            await PlaybackChecks.Wait(() => current.source == Guide + "?p=4" && current.seconds == 0,
                40, "P4 at zero");
            await core.ExecuteScriptAsync("history.replaceState({}, '', '?p=4'); v.currentTime=31.5");
            await PlaybackChecks.Wait(() => player.Seconds == 31.5, 10, "same part after removing cid");
            await Task.Delay(9500);
            await PlaybackChecks.Wait(() => new Store(work).Data.items.Single().seconds == 31.5,
                40, "periodic save before close");
            SavedGuide(work, 31.5);
            await ui.ExecuteScriptAsync("go('library')");
            if (await ui.ExecuteScriptAsync("document.querySelector('[data-act=open]').title") !=
                Store.Json.Serialize(Guide + "?p=4") ||
                await ui.ExecuteScriptAsync("document.querySelector('#playing-title').textContent") != "\"P4\"")
                throw new Exception("The displayed history does not match P4");

            await core.ExecuteScriptAsync("v.currentTime=47.25");
            await PlaybackChecks.Wait(() => player.Seconds == 47.25, 40, "final position");
            player.Close();
            Data.items[0] = SavedGuide(work, 47.25);
            core = await OpenGuide(true);
            if (core.Source != Guide + "?p=4" || await core.ExecuteScriptAsync("v.currentTime") != "47.25")
                throw new Exception("History did not resume P4 at the saved position");

            bool loading = false;
            core.WebMessageReceived += (s, e) => { if (e.WebMessageAsJson.Contains("Loading")) loading = true; };
            await core.ExecuteScriptAsync("v.remove(); history.pushState({}, '', '?p=5'); document.title='Loading'");
            await PlaybackChecks.Wait(() => loading, 40, "empty player during navigation");
            player.Close();
            SavedGuide(work, 47.25);
            core = await OpenGuide(true);
            await core.ExecuteScriptAsync(@"history.pushState({}, '', '/video/av123/');
              document.title='Other'; v.currentTime=0");
            await PlaybackChecks.Wait(() => Data.items.Count == 2, 40, "another guide keeps the bookmark");
            player.Close();
            var previous = new Store(work).Data.Find(Guide + "?p=4");
            if (previous == null || !previous.favorite || previous.seconds != 47.25)
                throw new Exception("Another guide overwrote the P4 bookmark");
            await ui.ExecuteScriptAsync("go('home')");
            Console.WriteLine("PASS offline P2 to P4, periodic save, close, resume, empty player");
        }
    }
}
