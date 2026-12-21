using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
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

        // Exercise the embedded script in a throw-away, network-free WebView.
        // The account gate starts visible. Unlock only the synthetic menu.
        internal static async Task CheckSiteControls(CoreWebView2Environment environment)
        {
            const string markup = @"<!doctype html><div class='bpx-player-container'>
              <video></video>
              <input class='bui-danmaku-switch-input' type='checkbox' checked>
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
              Object.defineProperty(document.querySelector('video'),'videoWidth',{value:640});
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
                    bool cue = false;
                    core.WebMessageReceived += (s, e) =>
                    {
                        if (e.WebMessageAsJson.Contains("ready"))
                            core.PostWebMessageAsJson("{\"mode\":\"focus\",\"siteDanmaku\":false,\"siteSubtitles\":true,\"siteHighest\":false}");
                        if (e.WebMessageAsJson.Contains("test-cue")) cue = true;
                    };
                    using (var reader = new StreamReader(Assembly.GetExecutingAssembly()
                        .GetManifestResourceStream("GuoGuo.Player.bridge.js")))
                        await core.AddScriptToExecuteOnDocumentCreatedAsync(reader.ReadToEnd());
                    core.NavigateToString(markup);
                    string check = "document.querySelector('input')?.checked === false";
                    for (int i=0; i<60 && await core.ExecuteScriptAsync(check)!="true"; i++) await Task.Delay(100);
                    Expect(await core.ExecuteScriptAsync(check)=="true", "danmaku default");
                    Expect(await core.ExecuteScriptAsync("picks.length")=="0", "locked subtitles");
                    await core.ExecuteScriptAsync("document.getElementById('gate').style.display='none'");
                    for (int i=0; i<60 && !cue; i++) await Task.Delay(100);
                    Expect(cue && await core.ExecuteScriptAsync("picks.join()")=="\"zh-Hans\"", "select and report Chinese");
                    await core.ExecuteScriptAsync("document.getElementById('caption').textContent=''");
                    core.PostWebMessageAsJson("{\"siteDanmaku\":true,\"siteSubtitles\":true,\"siteHighest\":false}");
                    await Task.Delay(1300);
                    Expect(await core.ExecuteScriptAsync("picks.length")=="1", "leave manual subtitle changes alone");
                    Console.WriteLine("PASS WebView2 Chinese tracks and danmaku defaults");
                }
                finally { controller.Close(); }
            }
        }

        static void Expect(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException("PlayerTests: " + name);
        }
    }
}
