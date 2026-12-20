using System;
using System.Diagnostics;
using System.Drawing;
using System.Text.RegularExpressions;

namespace GuoGuo
{
    internal sealed partial class Navigator : IDisposable
    {
        static readonly string[] Compass = { "北", "东北", "东", "东南", "南", "西南", "西", "西北" };
        readonly object gate = new object();
        readonly Stopwatch clock = Stopwatch.StartNew();
        MapMatch position;
        long expires, cueExpires;
        int heading = -1, camera = -1, cue = -1;
        string report = "等待小地图";
        Bitmap avatar;

        public Navigator() { Obstacles = new Rectangle[0]; }
        public Rectangle[] Obstacles { get; private set; }
        public bool Active
        {
            get
            {
                lock (gate)
                    return clock.ElapsedMilliseconds < cueExpires ||
                        (clock.ElapsedMilliseconds < expires && (heading >= 0 || position != null));
            }
        }
        public string Status
        {
            get
            {
                lock (gate)
                {
                    long now = clock.ElapsedMilliseconds;
                    string value = now < expires ? report : "等待小地图";
                    return now < cueExpires ? "字幕 " + Describe(cue) + " · " + value : value;
                }
            }
        }

        static string Describe(int angle)
        {
            return Compass[((angle + 22) / 45) % 8] + " " + angle + "°";
        }

        public void Analyze(Bitmap gameMap, Bitmap videoMap)
        {
            var game = MapFrame.Read(gameMap);
            var video = MapFrame.Read(videoMap);
            var match = MapMatch.Find(game, video);
            int view = game == null ? -1 : game.View;
            int guide = video == null ? -1 : video.Arrow >= 0 ? video.Arrow : video.Camera;
            string info = view < 0 ? "未识别游戏小地图" :
                (game.Arrow >= 0 ? "角色 " + Describe(game.Arrow) : "") +
                (game.Camera >= 0 ? " 视野 " + Describe(game.Camera) : "");
            if (guide >= 0) info += " · 主播 " + Describe(guide);
            if (match != null)
                info += match.Distance < .13 ? " · 已靠近" : " · 位于" + Describe(match.Bearing);
            else if (videoMap != null)
                info += guide < 0 ? " · 未识别视频小地图" : " · 地图未匹配";
            lock (gate)
            {
                report = info.Trim();
                expires = clock.ElapsedMilliseconds + 2000;
                camera = view;
                position = match;
                heading = match != null && match.Distance >= .13 ? match.Bearing :
                    guide >= 0 ? guide : game != null && game.Arrow >= 0 ? game.Arrow : view;
            }
        }

        internal static int ParseCue(string text, int view)
        {
            if (String.IsNullOrWhiteSpace(text)) return -1;
            text = Regex.Replace(text, @"\s+", "");
            if (Regex.IsMatch(text, @"(?:不要|不用|别|不必)(?:往|向)?[左右]")) return -1;
            var degrees = Regex.Match(text, @"(?<!\d)([0-9]{1,3})(?:度|°)");
            int amount = degrees.Success ? int.Parse(degrees.Groups[1].Value) : 90;
            if (amount > 360) return -1;
            // Relative turns are anchored to the view at caption time.
            if (Regex.IsMatch(text, @"(?:向|往|朝|转到|转向)左|左(?:转|拐|边走|侧走|前方|后方)"))
                return (view + 360 - (text.Contains("左前") ? 45 : text.Contains("左后") ? 135 : amount)) % 360;
            if (Regex.IsMatch(text, @"(?:向|往|朝|转到|转向)右|右(?:转|拐|边走|侧走|前方|后方)"))
                return (view + (text.Contains("右前") ? 45 : text.Contains("右后") ? 135 : amount)) % 360;
            if (Regex.IsMatch(text, "回头|掉头|转身|往后走")) return (view + 180) % 360;
            if (degrees.Success) return amount % 360;
            var point = Regex.Match(text, @"东北|东南|西南|西北|(?<=[向往朝正偏])[东西南北](?!西)|[东西南北](?=边|方|侧|面|走|转)|^[东西南北]$");
            if (point.Success) return Array.IndexOf(Compass, point.Value) * 45;
            return Regex.IsMatch(text, "直走|往前走|向前走") ? view : -1;
        }

        public void SetCue(string text)
        {
            lock (gate)
            {
                long now = clock.ElapsedMilliseconds;
                int target = ParseCue(text, now < expires && camera >= 0 ? camera : 0);
                if (target < 0) return;
                cue = target;
                cueExpires = now + 8000;
            }
        }

        // Avatar and drawing live on the UI thread. No input bitmap is retained.
        public void SetAvatar(Bitmap image)
        {
            var old = avatar;
            avatar = image == null ? null : new Bitmap(image, 96, 96);
            if (old != null) old.Dispose();
        }

        public void Dispose() { SetAvatar(null); }
    }
}
