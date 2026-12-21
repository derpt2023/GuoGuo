using System;
using System.Diagnostics;
using System.Drawing;

namespace GuoGuo
{
    internal sealed partial class Navigator : IDisposable
    {
        readonly object gate = new object();
        readonly Stopwatch clock = Stopwatch.StartNew();
        internal const int MaxFixAge = 750;
        internal long Timestamp { get { return clock.ElapsedMilliseconds; } }
        MapMatch position;
        long expires, arrowUntil;
        int heading = -1, camera = -1;
        string report = "等待小地图";
        Bitmap avatar;
        TeyvatAtlas.Fix lastGame, lastVideo;
        long retryGame, retryVideo;

        public bool Active
        {
            get { lock(gate) return clock.ElapsedMilliseconds < arrowUntil ||
                (clock.ElapsedMilliseconds < expires && position != null); }
        }
        internal int Arrow { get { lock(gate) return clock.ElapsedMilliseconds < arrowUntil ? heading : -1; } }
        public string Status
        {
            get
            {
                lock (gate)
                {
                    string value = clock.ElapsedMilliseconds < expires ? report : "等待小地图";
                    return Arrow >= 0 ? "视频箭头 " + Arrow + "° · " + value : value;
                }
            }
        }

        // Arrow observations are independent from the slower atlas lookup. Do not
        // substitute the user's heading, the guide's camera or the radar bearing.
        public void Observe(MapFrame game, MapFrame guide, long? captured = null)
        {
            lock(gate)
            {
                camera = game == null ? -1 : game.View;
                if (guide != null && guide.Arrow >= 0)
                {
                    heading = guide.Arrow;
                    arrowUntil = (captured ?? Timestamp) + 650;
                }
                else if (guide == null) arrowUntil = 0;
            }
        }

        public void Preview()
        {
            lock(gate)
            {
                heading = 45;
                arrowUntil = clock.ElapsedMilliseconds + 8000;
                camera = 0;
                position = MapMatch.FromAtlas(16, -9);
                expires = arrowUntil;
            }
        }

        // Called by a single background matcher. On loss of lock, rate-limit
        // full-map scans, but keep trying nearby texture on the next observation.
        TeyvatAtlas.Fix Locate(TeyvatAtlas atlas, MapFrame map, ref TeyvatAtlas.Fix last, ref long retry,
            bool edited = false, TeyvatAtlas.Fix reference = null)
        {
            if (map == null || (last == null && clock.ElapsedMilliseconds < retry)) return null;
            last = atlas.Search(map, MapMatch.AtlasDiameter, last, edited, reference);
            if (last == null) retry = clock.ElapsedMilliseconds + 1450;
            return last;
        }

        public void Match(MapFrame game, MapFrame guide, TeyvatAtlas atlas, long? captured = null)
        {
            long deadline = (captured ?? Timestamp) + MaxFixAge;
            MapMatch result = null;
            string info = atlas == null ? "未选择全图" : "正在定位";
            if (atlas != null && game != null && guide != null)
            {
                var a = Locate(atlas, game, ref lastGame, ref retryGame);
                var b = Locate(atlas, guide, ref lastVideo, ref retryVideo, true, a);
                if (a != null && b != null)
                {
                    result = MapMatch.Between(a,b);
                    string layer = result.DifferentLayers ? "异层 · 水平距离" :
                        a.IsFloor ? "地下" : a.Scale > 1 ? "城镇" : "提瓦特";
                    info = layer + " · 约 " + result.Metres + " 米";
                }
                else info = a == null && b == null ? "双方尚未定位" :
                    a == null ? "等待游戏地图定位" : "等待视频地图定位";
            }
            if (result == null)
            {
                result = MapMatch.Find(game,guide);
                if (result != null)
                {
                    var reference = lastGame ?? lastVideo;
                    if (reference != null) result = result.AtZoom(reference.Scale);
                    info = "局部匹配 · 约 " + result.Metres + " 米";
                }
            }
            lock (gate)
            {
                // A cold atlas load can take seconds. Its fix may seed the
                // next search but must never become a fresh on-screen badge.
                if (Timestamp >= deadline) return;
                report = info;
                expires = deadline;
                // Keep matching and reporting the layer even when the radar
                // is hidden. The independent video heading remains visible.
                position = result != null && result.ShowBadge ? result : null;
            }
        }

        public void SetAvatar(Bitmap image)
        {
            var old = avatar;
            avatar = image == null ? null : new Bitmap(image, 96, 96);
            if (old != null) old.Dispose();
        }

        public void Dispose() { SetAvatar(null); }
    }
}
