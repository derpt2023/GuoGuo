using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GuoGuo
{
    internal sealed partial class Launcher
    {
        // Keep video extraction, OCR, matching and cache I/O off the hotkey path.
        readonly Timer samples = new Timer { Interval = 160 };
        FrameCache cache;
        string atlasPath, mapProblem = "", cacheProblem = "";
        TeyvatAtlas atlas;
        DateTime lastClean, lastCapture, lastOcr, retryAtlas;
        bool reading, matching, cleaning;

        void SetupTracking()
        {
            cache = new FrameCache(store.Root);
            atlasPath = TeyvatAtlas.Discover(Data.mapPath);
            samples.Tick += Sample;
            if (!testing) samples.Start();
        }

        void ChooseAtlas(bool automatic)
        {
            string path = null;
            if (!automatic)
            {
                using (var picker = new OpenFileDialog { Title = "选择提瓦特 256 全图",
                    Filter = "BetterGI 提瓦特地图|Teyvat_0_256.png|PNG 地图|*.png" })
                {
                    if (picker.ShowDialog(this) != DialogResult.OK) return;
                    path = picker.FileName;
                    using (var bitmap = new Bitmap(path))
                        TeyvatAtlas.CheckSize(bitmap.Width, bitmap.Height);
                }
            }
            Data.mapPath = path;
            atlasPath = TeyvatAtlas.Discover(path);
            atlas = null;
            retryAtlas = DateTime.MinValue;
            mapProblem = "";
            Save(); State();
            if (String.IsNullOrEmpty(atlasPath)) Notice("未发现提瓦特地图，请选择 Teyvat_0_256.png");
        }

        async void CleanFrames()
        {
            if (cleaning || cache == null) return;
            cleaning = true;
            lastClean = DateTime.UtcNow;
            int ttl = P.cacheSeconds;
            try { await Task.Run(() => cache.Clean(ttl)); }
            catch (Exception ex) { cacheProblem = "缓存清理失败 · " + ex.Message; }
            finally { cleaning = false; }
        }

        async void Sample(object sender, EventArgs e)
        {
            var movie = player;
            if (closing || reading || movie == null || !movie.Visible ||
                movie.WindowState == FormWindowState.Minimized) return;
            int session = generation;
            var prefs = P;
            var now = DateTime.UtcNow;
            var target = GameWindow.ForegroundBounds();
            bool maps = !target.IsEmpty && (prefs.direction || prefs.radar);
            bool ocr = prefs.ocr && prefs.autoPause && !cues.Combat && reader.Available &&
                (now-lastTrack).TotalSeconds > 3 && (now-lastOcr).TotalMilliseconds >= 400;
            if (!maps && !ocr) return;
            reading = true;
            try
            {
                bool cornerOnly = maps && !ocr && prefs.videoMap.DefaultLayout;
                using (var frame = await movie.CaptureSourceAsync(cornerOnly))
                {
                    if (closing || session != generation || prefs != P) return;
                    if (frame == null)
                    {
                        frameProblem = "等待攻略视频画面";
                        return;
                    }
                    if (maps && target == GameWindow.ForegroundBounds())
                    {
                        var nav = navigator;
                        var pair = await Task.Run(() => ReadMaps(nav, prefs, target, frame, now));
                        if (closing || session != generation || prefs != P) return;
                        if (pair != null && prefs.radar && !matching) MatchPair(nav, pair.Item1, pair.Item2);
                    }
                    if (ocr)
                    {
                        lastOcr = now;
                        string text = await Task.Run(() => reader.Read(frame));
                        if (!closing && session == generation && prefs == P &&
                            (DateTime.UtcNow-lastTrack).TotalSeconds>3) Cue(text,false);
                    }
                    frameProblem = "";
                }
            }
            catch (Exception ex) { frameProblem = "取帧暂不可用 · " + ex.Message; }
            finally { reading = false; }
        }

        Tuple<MapFrame,MapFrame> ReadMaps(Navigator nav, Preferences prefs, Rectangle target, Bitmap frame, DateTime now)
        {
            if (GameWindow.ForegroundBounds() != target) return null;
            using (var local = prefs.radar ? Frames.CopyMap(target,prefs.gameMap) : null)
            {
                // Never persist the desktop if focus changed during BitBlt.
                if (local != null && GameWindow.ForegroundBounds() != target) return null;
                MapFrame guide;
                using (var remote = Frames.GuideMap(frame,prefs.videoMap,out guide))
                {
                    var gameMap = MapFrame.Read(local);
                    nav.Observe(gameMap,guide);
                    if (prefs.radar && prefs.cacheSeconds > 0 && (now-lastCapture).TotalSeconds >= 1)
                    {
                        lastCapture = now;
                        try { cache.Save(local,remote,prefs.cacheSeconds); cacheProblem = ""; }
                        catch (Exception ex) { cacheProblem = "截图保存失败 · " + ex.Message; }
                    }
                    return Tuple.Create(gameMap,guide);
                }
            }
        }

        async void MatchPair(Navigator nav, MapFrame local, MapFrame remote)
        {
            matching = true;
            string path = atlasPath;
            var loaded = atlas;
            try
            {
                if (loaded == null && !String.IsNullOrEmpty(path) && DateTime.UtcNow >= retryAtlas)
                {
                    try
                    {
                        loaded = await Task.Run(() => new TeyvatAtlas(path));
                        if (closing || path != atlasPath || !P.radar) return;
                        atlas = loaded;
                        mapProblem = "";
                    }
                    catch (Exception ex)
                    {
                        retryAtlas = DateTime.UtcNow.AddSeconds(30);
                        mapProblem = "全图加载失败 · " + ex.Message;
                    }
                }
                if (closing || navigator != nav || !P.radar) return;
                await Task.Run(() => nav.Match(local,remote,loaded));
            }
            catch (Exception ex) { mapProblem = "地图匹配失败 · " + ex.Message; }
            finally { matching = false; }
        }
    }
}
