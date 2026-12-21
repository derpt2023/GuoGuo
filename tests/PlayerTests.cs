using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace GuoGuo
{
    internal static class PlayerTests
    {
        public static void Run()
        {
            using (Stream bridge = Assembly.GetExecutingAssembly().GetManifestResourceStream("GuoGuo.Player.bridge.js"))
                Expect(bridge != null && bridge.Length > 0, "missing embedded script");
            Expect(BiliLoginForm.IsOfficial(BiliLoginForm.SignIn), "login page");
            Expect(BiliLoginForm.IsOfficial("https://account.bilibili.com/account/home"), "login return");
            foreach (string fake in new[] { "http://passport.bilibili.com/login", "https://passport.bilibili.com.invalid/",
                "https://www.bilibili.com:9443/", "https://passport.bilibili.com@elsewhere.invalid/",
                "https://elsewhere.invalid@passport.bilibili.com/", "file:///C:/tmp/signin.html" })
                Expect(!BiliLoginForm.IsOfficial(fake), "unsafe account page " + fake);
            Expect(PlayerForm.IsMediaPage("https://www.bilibili.com/video/BV1CMHQzsEJV/?p=4") &&
                PlayerForm.IsMediaPage("https://live.bilibili.com/24393"), "public Bilibili players");
            foreach (var fake in new[] { "https://www.bilibili.com/", "https://space.bilibili.com/24393",
                "https://live.bilibili.com.invalid/24393", "https://example.org@live.bilibili.com/24393",
                "http://www.bilibili.com/video/av123/", "file:///C:/video/av123",
                "https://www.bilibili.com:8080/video/av123/?p=4", "https://passport.bilibili.com/video/av123/" })
                Expect(!PlayerForm.IsMediaPage(fake), "unrelated player origin " + fake);
            CheckHistory();
            string face = new string('a', 40) + ".jpg";
            Expect(PlayerForm.FaceUrl(face) == "https://i0.hdslb.com/bfs/face/" + face + "@128w_128h_1c.jpg",
                "bounded uploader CDN thumbnail");
            foreach (var fake in new[] { null, "https://example.org/" + face, "../" + face, face + "\n",
                face + "?x", face + "#", face + "@128w.jpg", new string('b', 40) + ".svg" })
                Expect(PlayerForm.FaceUrl(fake) == null, "untrusted face key " + fake);
            using (var image = new Bitmap(64,48))
            using (var stream = new MemoryStream())
            {
                image.Save(stream, ImageFormat.Jpeg);
                byte[] bytes = stream.ToArray();
                Expect(PlayerForm.ValidSourceJpeg(bytes), "source frame");
                int start = 2;
                while (bytes[start + 1] != 192)
                    start += 2 + bytes[start + 2] * 256 + bytes[start + 3];
                bytes[start + 7] = 8;
                Expect(!PlayerForm.ValidSourceJpeg(bytes), "oversized source frame");
                bytes[start + 7] = 0;
                bytes[start + 5] = 5;
                Expect(!PlayerForm.ValidSourceJpeg(bytes), "oversized frame height");
                Array.Resize(ref bytes, start + 6);
                Expect(!PlayerForm.ValidSourceJpeg(bytes), "truncated source frame");
            }
            var srt = SubtitleTrack.Parse("\uFEFF1\r\n00:00:05,200 --> 00:00:06,500\r\n开宝箱\r\n\r\n" +
                "2\r\n00:00:01,000 --> 00:00:03,000\r\n<i>请</i>\r\n清怪\r\n");
            Expect(srt.At(0) == "" && srt.At(1) == "请 清怪", "SRT boundary");
            Expect(srt.At(3) == "" && srt.At(5.199) == "" && srt.At(5.2) == "开宝箱", "SRT precision");
            Expect(srt.At(99) == "" && srt.At(1.5) == "请 清怪", "seek backwards");
            var vtt = SubtitleTrack.Parse("WEBVTT\n\n00:01.000 --> 00:04.001 align:center\n<b>左转</b> &amp; 往前\n" +
                "\n01:01:01.5 --> 01:01:05.0\n右转");
            Expect(vtt.At(1) == "左转 & 往前" && vtt.At(3661.5) == "右转", "VTT styling");
            var bili = SubtitleTrack.Parse("{\"body\":[{\"from\":1.5,\"to\":23.2,\"content\":\"向北\"}]}");
            Expect(bili.At(1.499) == "" && bili.At(23) == "向北" && bili.At(23.2) == "", "Bilibili JSON");
            foreach (var invalid in new[] { "", "plain text", "00:02 --> 00:01\nbad", "00:01 --> 00:10\n\n", "{}" })
            {
                try { SubtitleTrack.Parse(invalid); }
                catch (InvalidDataException) { continue; }
                throw new Exception("Accepted invalid subtitle " + invalid);
            }
        }

        static void CheckHistory()
        {
            const string video = "https://www.bilibili.com/video/BV1CMHQzsEJV/";
            string link = video + "?t=42&cid=222&p=4&start_progress=73000&spm_id_from=123#reply";
            Expect(Launcher.Normalize(link) == video + "?p=4&t=42&start_progress=73000", "explicit launch time");
            Expect(BiliPage.HistoryLink(link) == video + "?p=4", "save part without old cid or start time");
            Expect(BiliPage.HistoryLink(video + "?cid=444") == video + "?cid=444", "cid only");
            Expect(BiliPage.HistoryLink(video) == video, "first part");
            Expect(BiliPage.HistoryLink("https://m.bilibili.com/video/av123?p=5") ==
                "https://www.bilibili.com/video/av123/?p=5", "mobile link");
            Expect(BiliPage.HistoryLink("https://live.bilibili.com/123/?from=abc") ==
                "https://live.bilibili.com/123", "live room without tracking");
            Expect(!BiliPage.DifferentGuide("https://b23.tv/example", link) &&
                !BiliPage.DifferentGuide(video + "?p=2", link) &&
                BiliPage.DifferentGuide(video, "https://www.bilibili.com/video/BV0000000000/") &&
                BiliPage.DifferentGuide("https://live.bilibili.com/123", "https://live.bilibili.com/321"),
                "distinguish part changes and short links from other guides");

            var library = new Library();
            library.Visit(video + "?p=4").favorite = true;
            var entry = library.Visit(video + "?p=2");
            library.UpdatePlayback(entry, entry.source, "P2", 98);
            library.UpdatePlayback(entry, video + "?p=4", "P4", 0);
            Expect(library.items.Count == 1 && library.items[0] == entry && entry.favorite &&
                entry.title == "P4" && entry.seconds == 0, "merge bookmark and clear previous time");
            library.UpdatePlayback(entry, entry.source, "P4", 21.25);
            var saved = Store.ParseLibrary(Store.Json.Serialize(library)).items[0];
            Expect(saved.source == video + "?p=4" && saved.seconds == 21.25 && saved.favorite,
                "persist the current part and time together");
            library.UpdatePlayback(entry, video, null, 0);
            Expect(entry.source == video && entry.title == video && entry.favorite, "no stale title on return to P1");
        }

        // Exercise the embedded script in a throw-away, network-free WebView.
        // The account gate starts visible. Unlock only the synthetic menu.
        internal static async Task CheckSiteControls(CoreWebView2Environment environment)
        {
            const string room = @"<!doctype html><div class='live-player-mounter'>
              <video></video><div id='layer' class='web-player-danmaku'></div>
              <div id='controls' class='live-web-player-controller'></div></div>
              <script>
                window.clicks=0;
                window.v=document.querySelector('video');
                Object.defineProperties(v,{videoWidth:{value:640}, readyState:{value:4}, paused:{value:false}});
                window.mount=()=>{
                  controls.innerHTML='<div class=right-area><div class=tip-wrap><span class=tip>开启弹幕</span>'+
                    '<button class=icon></button></div></div>';
                  controls.querySelector('.icon').onclick=()=>{
                    controls.querySelector('.tip').textContent=(++clicks%2?'关闭':'开启')+'弹幕';
                  };
                };
              </script>";
            const string markup = @"<!doctype html><div class='bpx-player-container'>
              <video></video>
              <input class='bui-danmaku-switch-input' type='checkbox' checked>
              <div id='layer' class='bpx-player-render-dm-wrap' style='opacity:.67'></div>
              <div class='bpx-player-ctrl-subtitle'>
                <div id='gate' class='bpx-player-ctrl-subtitle-language-unlogin'>登录可享</div>
                <div class='bpx-player-ctrl-subtitle-language'><div class='bpx-player-ctrl-subtitle-major-inner'>
                  <div class='bpx-player-ctrl-subtitle-language-item' data-lan='en-US'>English</div>
                  <div class='bpx-player-ctrl-subtitle-language-item' data-lan='zh-Hant'>繁體</div>
                  <div class='bpx-player-ctrl-subtitle-language-item' data-lan='ai-zh'>中文（AI）</div>
                  <div class='bpx-player-ctrl-subtitle-language-item' data-lan='zh-Hans'>中文（简体）</div>
                </div></div>
              </div>
              <div id='caption' class='bili-subtitle-x-subtitle-panel-major-group'></div>
            </div>
            <script>
              window.__INITIAL_STATE__ = {videoData:{bvid:'BV0000000000',
                owner:{face:'https://i0.hdslb.com/bfs/face/'+'a'.repeat(40)+'.jpg'},
                pages:[{page:1,cid:111},{page:2,cid:222}]}};
              window.v = document.querySelector('video');
              Object.defineProperties(v,{videoWidth:{value:640}, readyState:{value:4}, duration:{value:123.5,writable:true},
                currentTime:{value:0,writable:true}, paused:{value:false,writable:true}});
              v.pause=()=>{v.paused=true; v.dispatchEvent(new Event('pause'))};
              v.play=async ()=>{v.paused=false; v.dispatchEvent(new Event('play'))};
              if (location.search.startsWith('?startup')) {
                window.attempts=0;
                v.paused=true;
                v.pause=()=>{v.paused=true};
                v.play=async ()=>{
                  if (++attempts===1) throw new DOMException('autoplay','NotAllowedError');
                  v.paused=false;
                  if (attempts===2) setTimeout(()=>{v.muted=false;v.paused=true},50);
                };
              }
              window.row = (text,target=layer) => {
                const el=document.createElement('div'); el.className='bili-danmaku-x-dm';
                el.textContent=text; target.append(el);
              };
              window.picks = [];
              document.addEventListener('click', e => {
                if (!e.target.dataset.lan) return;
                picks.push(e.target.dataset.lan);
                document.getElementById('caption').textContent='清怪 test-cue';
              });
            </script>";
            using (var host = new Control())
            {
                var controller = await environment.CreateCoreWebView2ControllerAsync(host.Handle);
                try
                {
                    controller.Bounds = new Rectangle(0, 0, 640, 360);
                    controller.IsVisible = true;
                    var core = controller.CoreWebView2;
                    bool cue = false, duration = false, liveDuration = false, playing = false;
                    int chats = 0, resets = 0, authors = 0;
                    string latest = "";
                    // Exercise the real origin checks without making any HTTP requests.
                    core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
                    core.WebResourceRequested += (s,e) => {
                        if (e.ResourceContext == CoreWebView2WebResourceContext.Document)
                            e.Response = environment.CreateWebResourceResponse(new MemoryStream(Encoding.UTF8.GetBytes(
                                new Uri(e.Request.Uri).Host=="live.bilibili.com" ? room : markup)),
                                200, "OK", "Content-Type: text/html; charset=utf-8");
                        else e.Response = environment.CreateWebResourceResponse(null, 404, "Unavailable", "");
                    };
                    core.WebMessageReceived += (s, e) =>
                    {
                        if (e.WebMessageAsJson.Contains("ready"))
                            core.PostWebMessageAsJson("{\"mode\":\"focus\",\"siteDanmaku\":false,\"siteSubtitles\":true,\"siteHighest\":false}");
                        if (e.WebMessageAsJson.Contains("test-cue")) cue = true;
                        if (e.WebMessageAsJson.Contains("\"progress\"")) playing = e.WebMessageAsJson.Contains("\"playing\":true");
                        if (e.WebMessageAsJson.Contains("\"duration\":123.5")) duration = true;
                        if (duration && e.WebMessageAsJson.Contains("\"duration\":0")) liveDuration = true;
                        if (e.WebMessageAsJson.Contains("\"chat\"")) { chats++; latest = e.WebMessageAsJson; }
                        if (e.WebMessageAsJson.Contains("\"resetChat\"")) resets++;
                        if (e.WebMessageAsJson.Contains("\"author\"") && e.WebMessageAsJson.Contains(new string('a',40))) authors++;
                    };
                    using (var reader = new StreamReader(Assembly.GetExecutingAssembly()
                        .GetManifestResourceStream("GuoGuo.Player.bridge.js")))
                        await core.AddScriptToExecuteOnDocumentCreatedAsync(reader.ReadToEnd());
                    core.Navigate("https://www.bilibili.com/video/BV0000000000/");
                    string check = "document.querySelector('input')?.checked === false";
                    for (int i=0; i<60 && await core.ExecuteScriptAsync(check)!="true"; i++) await Task.Delay(100);
                    Expect(await core.ExecuteScriptAsync(check)=="true", "danmaku default");
                    const string toggle = "{\"action\":\"chatToggle\"}";
                    core.PostWebMessageAsJson(toggle);
                    await WaitFor(core, "document.querySelector('input').checked", "site shortcut without projection");
                    core.PostWebMessageAsJson(toggle);
                    await WaitFor(core, check, "site shortcut second press");
                    Expect(await core.ExecuteScriptAsync("picks.length")=="0", "locked subtitles");
                    await core.ExecuteScriptAsync("document.getElementById('gate').style.display='none'");
                    for (int i=0; i<60 && !cue; i++) await Task.Delay(100);
                    Expect(cue && await core.ExecuteScriptAsync("picks.join()")=="\"zh-Hans\"", "select and report Chinese");
                    await core.ExecuteScriptAsync("document.getElementById('caption').textContent=''");
                    core.PostWebMessageAsJson("{\"siteDanmaku\":true,\"siteSubtitles\":true,\"siteHighest\":false}");
                    await Task.Delay(1300);
                    Expect(await core.ExecuteScriptAsync("picks.length")=="1", "leave manual subtitle changes alone");
                    Console.WriteLine("PASS WebView2 Chinese tracks and danmaku defaults");
                    const string visibleLayer = "getComputedStyle(layer).opacity==='0.67'";
                    const string projected = "getComputedStyle(layer).opacity==='0' && document.querySelector('input').checked";
                    Expect(duration && await core.ExecuteScriptAsync(visibleLayer)=="true", "duration and native opacity");
                    core.PostWebMessageAsJson("{\"action\":\"seek\",\"fraction\":0.5}");
                    await Task.Delay(200);
                    Expect(await core.ExecuteScriptAsync("v.currentTime===61.75")=="true", "toolbar seek");
                    await core.ExecuteScriptAsync("v.currentTime=0");
                    await core.ExecuteScriptAsync("row('external-off')");
                    core.PostWebMessageAsJson("{\"projection\":true}");
                    for (int i=0; i<30 && await core.ExecuteScriptAsync(projected)!="true"; i++) await Task.Delay(100);
                    Expect(await core.ExecuteScriptAsync(projected + @" &&
                        [v,caption,document.querySelector('input')].every(node =>
                          getComputedStyle(node).opacity==='1' && getComputedStyle(node).visibility==='visible' &&
                          !node.closest('[data-gg-projected]'))")=="true", "only the projected layer disappears");
                    core.PostWebMessageAsJson("{\"mode\":\"immersive\"}");
                    await Task.Delay(350);
                    core.PostWebMessageAsJson(toggle);
                    await WaitFor(core, check + " && " + visibleLayer, "shortcut clears projected comments");
                    core.PostWebMessageAsJson(toggle);
                    await WaitFor(core, projected, "shortcut starts projection in immersive mode");
                    await core.ExecuteScriptAsync("row('discard',document.body); row('first'); row('first')");
                    for (int i=0; i<30 && chats==0; i++) await Task.Delay(100);
                    Expect(chats==1 && latest.Contains("first") && authors==1, "isolated player layer and uploader");
                    const string playback = "{\"action\":\"toggle\"}";
                    int before = chats, resetCount = resets;
                    core.PostWebMessageAsJson(playback);
                    await WaitFor(core, "v.paused", "pause shortcut");
                    await core.ExecuteScriptAsync("row('paused')");
                    await Task.Delay(300);
                    Expect(!playing && chats==before && resets==resetCount && await core.ExecuteScriptAsync(projected)=="true",
                        "pause preserves projection and ignores incoming rows");
                    core.PostWebMessageAsJson(playback);
                    await WaitFor(core, "!v.paused", "resume shortcut");
                    await core.ExecuteScriptAsync("row('resumed')");
                    for (int i=0; i<30 && chats==before; i++) await Task.Delay(100);
                    Expect(playing && chats==before+1 && latest.Contains("resumed") && resets==resetCount,
                        "resume keeps the projected rows and accepts new ones");
                    before = chats;
                    await core.ExecuteScriptAsync("document.querySelector('input').click(); row('site-off')");
                    await Task.Delay(300);
                    Expect(chats==before && resets>resetCount && await core.ExecuteScriptAsync(visibleLayer)=="true",
                        "site switch stops projection and removes the override");

                    // Switch to a different part with a canvas-only renderer.
                    await core.ExecuteScriptAsync(@"history.pushState({},'', '?p=2');
                      layer.replaceChildren(document.createElement('canvas')); window.requests=0;
                      window.fetch=async (url,options)=>{
                        requests++;
                        if (!url.endsWith('oid=222') || options.credentials!=='omit') throw Error();
                        return new Response('<i><d p=""3,1"">timed</d><d p=""4,1"">skipped</d><d p=""12,1"">later</d></i>',
                          {headers:{'content-type':'text/xml'}});
                      }");
                    for (int i=0; i<50 && await core.ExecuteScriptAsync("requests")!="1"; i++) await Task.Delay(100);
                    Expect(await core.ExecuteScriptAsync("requests")=="1" && authors==1, "one request for current part");
                    Expect(await core.ExecuteScriptAsync(projected)=="true", "canvas part follows the projection setting");
                    await core.ExecuteScriptAsync("v.currentTime=3.05");
                    for (int i=0; i<30 && chats==before; i++) await Task.Delay(100);
                    Expect(chats==before+1 && latest.Contains("timed"), "timed canvas projection");
                    before = chats;
                    resetCount = resets;
                    // Pause within 100 ms of a cue so rewinding the cursor would emit it twice.
                    await core.ExecuteScriptAsync("v.pause(); v.play()");
                    await Task.Delay(300);
                    Expect(chats==before && resets==resetCount, "resume does not replay a timed comment");
                    await core.ExecuteScriptAsync("v.currentTime=11; v.dispatchEvent(new Event('seeking'));");
                    await Task.Delay(350);
                    Expect(chats==before && resets>resetCount, "clear and skip missed comments when seeking");
                    await core.ExecuteScriptAsync("v.currentTime=12.1");
                    for (int i=0; i<30 && chats==before; i++) await Task.Delay(100);
                    Expect(chats==before+1 && latest.Contains("later"), "resume at seek target");
                    before = chats;
                    resetCount = resets;
                    await core.ExecuteScriptAsync("v.pause(); v.dispatchEvent(new Event('ended'))");
                    for (int i=0; i<30 && resets==resetCount; i++) await Task.Delay(100);
                    Expect(resets>resetCount, "end of playback clears projected comments");
                    resetCount = resets;
                    core.PostWebMessageAsJson("{\"projection\":false,\"mode\":\"page\"}");
                    await Task.Delay(350);
                    await core.ExecuteScriptAsync("v.play(); row('disabled'); v.duration=Infinity");
                    for (int i=0; i<30 && !liveDuration; i++) await Task.Delay(100);
                    Expect(chats==before && resets>resetCount, "external switch stops projection");
                    Expect(liveDuration && await core.ExecuteScriptAsync(visibleLayer +
                        " && document.querySelector('input').checked")=="true", "restore site settings and report live duration");
                    Console.WriteLine("PASS uploader, duration, projected pause/resume, multi-part canvas timing, seek and end");
                    core.Navigate("https://live.bilibili.com/123/");
                    await WaitFor(core, "typeof window.mount==='function'", "live player");
                    core.PostWebMessageAsJson("{\"projection\":true}");
                    core.PostWebMessageAsJson(toggle);
                    await Task.Delay(200); // Simulate live mounting controls after a pointer move.
                    await core.ExecuteScriptAsync("mount()");
                    await WaitFor(core, "clicks===1 && layer.hasAttribute('data-gg-projected')", "live shortcut on");
                    await Task.Delay(650);
                    Expect(await core.ExecuteScriptAsync("clicks===1")=="true", "startup defaults cannot undo shortcut");
                    core.PostWebMessageAsJson(toggle);
                    await WaitFor(core, "clicks===2 && !layer.hasAttribute('data-gg-projected')", "live shortcut off");
                    // Some live players mount controls only briefly after a
                    // mouse move. Restore the default in that short window.
                    await core.ExecuteScriptAsync(@"controls.replaceChildren();
                      v.addEventListener('mousemove',()=>{setTimeout(mount,30);
                      setTimeout(()=>controls.replaceChildren(),350)}, {once:true});");
                    core.PostWebMessageAsJson("{\"siteDanmaku\":true,\"siteSubtitles\":true,\"siteHighest\":false}");
                    await WaitFor(core, "clicks===3 && layer.hasAttribute('data-gg-projected')", "temporary live switch");
                    Console.WriteLine("PASS video and delayed live danmaku shortcut with independent projection");
                    core.Navigate("https://www.bilibili.com/video/BV0000000000/?startup");
                    await WaitFor(core,"window.attempts===2 && v.paused","volume reset");
                    await WaitFor(core,"attempts===3 && v.muted && !v.paused","retry initial playback");
                    core.Navigate("https://www.bilibili.com/video/BV0000000000/?startup-pause");
                    await WaitFor(core,"window.attempts===2 && v.paused","second volume reset");
                    core.PostWebMessageAsJson("{\"action\":\"pause\"}");
                    await Task.Delay(1650);
                    Expect(await core.ExecuteScriptAsync("attempts===2 && v.paused")=="true","manual pause wins");
                    Console.WriteLine("PASS muted autoplay recovery and explicit pause");
                }
                finally { controller.Close(); }
            }
        }

        static async Task WaitFor(CoreWebView2 core, string expression, string name)
        {
            for (int i=0; i<30; i++)
            {
                if (await core.ExecuteScriptAsync(expression)=="true") return;
                await Task.Delay(100);
            }
            throw new InvalidOperationException("PlayerTests: " + name);
        }

        static void Expect(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException("PlayerTests: " + name);
        }
    }
}
