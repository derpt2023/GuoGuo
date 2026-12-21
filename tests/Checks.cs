using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace GuoGuo
{
    internal static class Checks
    {
        static readonly string work = Path.Combine(Path.GetTempPath(),"GuoGuo-tests-" + Guid.NewGuid().ToString("N"));
        static Exception error;
        static void Expect(bool ok,string name) { if (!ok) throw new Exception(name); }

        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                if (args.Length == 0)
                {
                    InputTests.Run(); Console.WriteLine("PASS input");
                    VisionTests.Run(); Console.WriteLine("PASS vision");
                    PlayerTests.Run(); Console.WriteLine("PASS player");
                    PlayerChromeTests.Run(); Console.WriteLine("PASS floating toolbar");
                    Unit(); Console.WriteLine("PASS storage, cues, projection, source validation");
                    Ocr().GetAwaiter().GetResult();
                }
                else
                {
                    using (var app = new Launcher(new Store(work), true))
                    {
                        app.Shown += async delegate
                        {
                            try
                            {
                                if (args[0]=="--preview") await Preview(app);
                                else if (args[0]=="--updates") await CheckRelease(app);
                                else if (args[0]=="--maps") await MapInstallerTests.Online(app,work);
                                else await PlaybackChecks.Run(app, args[0], work);
                            }
                            catch (Exception e) { error = e; }
                            finally { app.Close(); }
                        };
                        Application.Run(app);
                        if (app.Error != null) throw new Exception(app.Error);
                        if (error != null) throw error;
                    }
                }
                return 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
            finally
            {
                if (Directory.Exists(work))
                {
                    for (int i=0;i<20;i++)
                    {
                        try { Directory.Delete(work,true); break; }
                        catch (IOException) { System.Threading.Thread.Sleep(100); }
                    }
                }
            }
        }

        static void Unit()
        {
            var store = new Store(work);
            var link = new Entry { source="https://www.bilibili.com/video/BV1ssmozgE9k/" };
            string prompt = Launcher.RemovalPrompt(link,false);
            Expect(prompt.Contains("链接") && !prompt.Contains("本地视频") && !prompt.Contains("收藏"), "online history");
            var local = new Entry { source=@"C:\test.mp4", favorite=true };
            prompt = Launcher.RemovalPrompt(local,true);
            Expect(prompt.Contains("本地视频") && prompt.Contains("取消收藏") && prompt.Contains("浮窗"), "local history");
            var legacy = Store.Json.Deserialize<Preferences>("{\"radar\":true}");
            Expect(!legacy.autoGameKeys && !store.Data.prefs.autoGameKeys, "game component opt-in for old and new profiles");
            Expect(!legacy.biliDanmaku && legacy.biliSubtitles && legacy.highest && legacy.dock && legacy.cacheSeconds==30,"legacy settings defaults");
            var previous = Store.ParseLibrary("{\"prefs\":{\"biliDanmaku\":true,\"highest\":false}}");
            Expect(!previous.prefs.biliDanmaku && previous.prefs.biliSubtitles && !previous.prefs.highest,"0.2.0 video defaults");
            previous.prefs.biliDanmaku = true;
            previous.prefs.biliSubtitles = false;
            var manual = Store.ParseLibrary(Store.Json.Serialize(previous));
            Expect(manual.prefs.biliDanmaku && !manual.prefs.biliSubtitles, "keep manual video choices on reload");
            store.Data.Visit("demo").favorite = true;
            store.Data.prefs.autoGameKeys = true;
            store.Save();
            Expect(new Store(work).Data.prefs.autoGameKeys, "start game component on next launch");
            store.Data.prefs.autoGameKeys = false;
            for(int i=0;i<162;i++) store.Data.Visit("x"+i);
            store.Data.Visit("x1").seconds = 32;
            store.Save();
            var loaded = new Store(work);
            Expect(!loaded.Data.prefs.autoGameKeys, "game component startup opt-out persisted");
            Expect(loaded.Data.items.Count == 151 && loaded.Data.Find("demo").favorite,"history cap");
            Expect(loaded.Data.Find("x1").seconds == 32,"time");
            File.WriteAllText(Path.Combine(store.Root,"library.json"),"{bad");
            var recovered = new Store(work);
            Expect(recovered.Warning != null && recovered.Data.Find("demo").favorite, "recover backup");
            string newRoot = Path.Combine(work,"new");
            recovered.Choose(newRoot,false);
            Expect(new Store(work).Root == newRoot && new Store(work).Data.Find("demo").favorite, "move");
            Expect(File.Exists(Path.Combine(newRoot,"library.json")), "library");
            CueTests.Run();
            FrameCacheTests.Run();
            PlaybackChecks.CheckOpacity();
            AtlasTests.Run();
            MapInstallerTests.Offline(work);
            ProjectionTests.Run();
            BadgeTests.Run();
            UpdateTests.Run(work);
            Expect(Launcher.Normalize("BV1ssmozgE9k").EndsWith("/video/BV1ssmozgE9k/"), "bv");
            Expect(Launcher.Normalize("https://www.bilibili.com/video/BV1ssmozgE9k?spm_id_from=333&p=3")
                .EndsWith("/video/BV1ssmozgE9k/?p=3"),"keep part number");
            Expect(Launcher.Normalize("分享 https://b23.tv/abc 测试").EndsWith("/abc"),"share text");
            foreach (var value in new[]{"https://bilibili.com.example.org/b","file:///C:/Windows","javascript:alert(0)","https://bilibili.com@foo.com"})
            {
                try { Launcher.Normalize(value); throw new Exception("unexpected scheme " + value); }
                catch (ArgumentException) {}
            }
        }

        static async Task Ocr()
        {
            using (var frame = new Bitmap(960,540))
            using (var g = Graphics.FromImage(frame))
            using (var f = new Font("Microsoft YaHei UI",28))
            {
                g.Clear(Color.Black);
                g.DrawString("清怪之后开宝箱",f,Brushes.White,240,436);
                var reader = new FrameReader();
                string text = await reader.Read(frame);
                Console.WriteLine("OCR: " + reader.Status + " " + text);
                if (!reader.Status.Contains("缺少")) Expect(text.Contains("宝箱"),"OCR");
            }
        }

        static async Task CheckRelease(Launcher app)
        {
            for (int i=0;i<150 && !app.Ready;i++) await Task.Delay(100);
            Expect(app.Ready,"launcher did not start");
            var core=app.View.CoreWebView2;
            for (int i=0;i<30 && await core.ExecuteScriptAsync("!!data")!="true";i++) await Task.Delay(100);
            await core.ExecuteScriptAsync("go('settings');document.querySelector('[data-act=checkUpdate]').click()");
            for (int i=0;i<240;i++)
            {
                await Task.Delay(100);
                if (await core.ExecuteScriptAsync("!!data.update.status && !data.update.busy")=="true") break;
            }
            string message=await core.ExecuteScriptAsync("data.update.status");
            Console.WriteLine("GitHub via launcher "+message);
            Expect(message.Contains("已是最新版本") || message.Contains("暂未找到公开发布的版本") ||
                message.Contains("可更新至"), "GitHub metadata");
        }

        static async Task Preview(Launcher app)
        {
            for (int i = 0; i < 130 && !app.Ready; i++) await Task.Delay(100);
            Expect(app.Ready, "WebView2 load");
            var core = app.View.CoreWebView2;
            await PlayerTests.CheckSiteControls(core.Environment);
            Directory.CreateDirectory("docs/assets");
            PlayerChromeTests.Preview();
            await Task.Delay(700);
            Size original = app.Size;
            foreach (string page in new[]{"home","tools","library","settings","keys","help"})
            {
                app.Size = page=="tools" ? new Size(original.Width, (int)(original.Height*1.6)) : original;
                if (page=="tools") app.View.ZoomFactor=.79;
                await core.ExecuteScriptAsync("go('"+page+"')");
                await Task.Delay(200);
                string dimensions = await core.ExecuteScriptAsync(
                    "(()=>{let e=document.querySelector('#page');return [innerWidth,innerHeight,e.scrollWidth-e.clientWidth,e.scrollHeight-e.clientHeight,document.querySelectorAll('.tile').length]})()");
                Console.WriteLine(page+" "+dimensions);
                int[] d = Store.Json.Deserialize<int[]>(dimensions);
                Expect(d[2] == 0 && (page != "home" || d[4] == 6), "layout " + page);
                string path=(page=="home"||page=="tools"?"docs/assets/":".cache/")+page+".png";
                using (var file = File.Create(path)) await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
            }
            const string startup = "document.querySelector('[data-toggle=autoGameKeys]')";
            await core.ExecuteScriptAsync("go('keys')");
            Expect(await core.ExecuteScriptAsync(startup + ".getAttribute('aria-checked') === 'false'") == "true",
                "game component startup off by default");
            foreach (bool enabled in new[] { true, false })
            {
                await core.ExecuteScriptAsync(startup + ".click()");
                await Task.Delay(350);
                Expect(new Store(work).Data.prefs.autoGameKeys == enabled, "game component startup switch saved");
                Expect(await core.ExecuteScriptAsync(startup + ".getAttribute('aria-checked') === String(prefs.autoGameKeys) && !data.gameKeys") == "true",
                    "startup preference independent of active session");
            }
            await core.ExecuteScriptAsync("go('settings');document.querySelector('[data-toggle=autoUpdate]').click()");
            await Task.Delay(350);
            Expect(!new Store(work).Data.prefs.autoUpdate, "update opt-out persisted");
            Expect(await core.ExecuteScriptAsync("!!document.querySelector('[data-act=checkUpdate]')")=="true","manual update available");
            await core.ExecuteScriptAsync("go('home');document.querySelector('[data-toggle=radar]').click()");
            await Task.Delay(300);
            Expect(await core.ExecuteScriptAsync("prefs.radar") == "true", "preference bridge");
            Expect(new Store(work).Data.prefs.radar, "saved to disk");
            app.Size = app.MinimumSize;
            await Task.Delay(250);
            string dim = await core.ExecuteScriptAsync("document.querySelector('#page').scrollWidth-document.querySelector('#page').clientWidth");
            Expect(dim=="0","small screen");
            using (var file = File.Create(".cache/small.png")) await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
            await ProjectionTests.Preview(core, work);
            await CuePanelTests.Preview(core, work);
            await BadgeTests.Preview(core, work);
            await Task.Delay(400);
            Expect(Application.OpenForms.OfType<Overlay>().Any(x => x.Visible), "native HUD rendering");
            Console.WriteLine("PASS WebView2 layout, preference bridge & overlay");
        }
    }
}
