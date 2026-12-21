using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace GuoGuo
{
    // All positions are relative to the frame, not tied to a specific monitor or resolution.
    internal sealed class MapRegion
    {
        public double x = 8.75, y = 11.57, size = 19.8;
        [ScriptIgnore] public bool DefaultLayout { get { return x==8.75 && y==11.57 && size==19.8; } }
        public void Validate()
        {
            x = Math.Max(0, Math.Min(100, x));
            y = Math.Max(0, Math.Min(100, y));
            size = Math.Max(4, Math.Min(65, size));
        }
    }

    internal sealed class Preferences
    {
        public bool direction = true, radar = false, immersive, hole = true, dodge = false;
        public bool autoPause = true, fade = true, ocr = true, pinned = true;
        public static string[] DefaultPauseKeywords { get { return new[] { "暂停", "清怪", "镇守" }; } }
        public const int MaxKeywordLength = 32;
        public string[] pauseKeywords = DefaultPauseKeywords;
        public double pauseDelay;
        public bool dock = true, biliDanmaku = false, biliSubtitles = true, highest = true;
        public int cacheSeconds = 30;
        public bool autoUpdate = true, autoGameKeys = false;
        public bool danmaku = false, dialog, selectOptions, minimize = false, global = false;
        public const int DefaultBadgeOpacity = 100, DefaultNearBadgeOpacity = 75;
        public int badgeOpacity = DefaultBadgeOpacity, nearBadgeOpacity = DefaultNearBadgeOpacity;
        public int opacity = 95, chatOpacity = 90, chatSize = 24, chatSpeed = 125, chatDensity = 38;
        public string chatArea = "top";
        public MapRegion gameMap = new MapRegion(), videoMap = new MapRegion();
        public Dictionary<string,string> keys = Hotkeys.Defaults;
        public void Validate()
        {
            if (keys == null || gameMap == null || videoMap == null) throw new InvalidDataException("配置项缺失");
            // Preserve custom bindings in older profiles, including aliases
            // such as D8. Explicitly unbound actions stay unbound.
            if (!keys.ContainsKey("chatToggle"))
            {
                keys["chatToggle"] = Hotkeys.Defaults["chatToggle"];
                if (Hotkeys.Validate(keys) != null) keys["chatToggle"] = "";
            }
            string problem = Hotkeys.Validate(keys);
            if (problem != null) throw new InvalidDataException(problem);
            gameMap.Validate(); videoMap.Validate();
            // Preserve the player's spelling and order, including an explicitly empty list.
            pauseKeywords = (pauseKeywords ?? DefaultPauseKeywords)
                .Select(word => (word ?? "").Trim()).Where(word => word.Length <= MaxKeywordLength)
                .GroupBy(Cues.Normalize, StringComparer.OrdinalIgnoreCase).Where(group => group.Key.Length > 0)
                .Take(10).Select(group => group.First()).ToArray();
            pauseDelay = Double.IsNaN(pauseDelay) ? 0 :
                Math.Round(Math.Max(0, Math.Min(60, pauseDelay)), 1, MidpointRounding.AwayFromZero);
            cacheSeconds = Math.Max(0, Math.Min(120, cacheSeconds));
            opacity = Math.Max(15, Math.Min(100, opacity));
            badgeOpacity = Math.Max(0, Math.Min(100, badgeOpacity));
            nearBadgeOpacity = Math.Max(0, Math.Min(100, nearBadgeOpacity));
            chatOpacity = Math.Max(10, Math.Min(100, chatOpacity));
            chatSize = Math.Max(14, Math.Min(54, chatSize));
            chatSpeed = Math.Max(50, Math.Min(360, chatSpeed));
            // The former full-screen preset is the upper end of the new slider.
            chatDensity = chatArea == "full" ? 100 : Math.Max(5, Math.Min(100, chatDensity));
            if (chatArea != "bottom") chatArea = "top";
        }
    }

    internal sealed class Entry
    {
        public string source, title, date;
        public double seconds;
        public bool favorite;
    }

    internal sealed class Library
    {
        public Preferences prefs = new Preferences();
        public string avatar, gamePath, mapPath, mapFolder;
        public List<Entry> items = new List<Entry>();
        public int left, top, width, height;
        public Entry Find(string source) { return items.Find(x => x.source == source); }
        public Entry Visit(string source)
        {
            Entry entry = Find(source) ?? new Entry { source = source, title = source };
            items.Remove(entry);
            entry.date = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            items.Insert(0, entry);
            foreach (var old in items.Where(x => !x.favorite).Skip(150).ToArray()) items.Remove(old);
            return entry;
        }

        public void UpdatePlayback(Entry entry, string source, string title, double seconds)
        {
            if (entry.source != source)
            {
                // A part opened separately may already be bookmarked.
                Entry other = Find(source);
                if (other != null)
                {
                    entry.favorite |= other.favorite;
                    items.Remove(other);
                }
                entry.source = entry.title = source;
            }
            if (!String.IsNullOrWhiteSpace(title) && title != "about:blank")
                entry.title = title.Substring(0, Math.Min(180, title.Length));
            entry.seconds = seconds;
        }

        public void Validate()
        {
            if (prefs == null || items == null || items.Any(x => x == null || String.IsNullOrWhiteSpace(x.source)))
                throw new InvalidDataException("攻略记录格式不正确");
            prefs.Validate();
        }
    }

    internal sealed class Store
    {
        internal static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 8388608 };
        readonly string location;
        public string Root { get; private set; }
        public string Warning { get; private set; }
        public Library Data { get; private set; }
        public Store(string local)
        {
            location = Path.Combine(local, "location.txt");
            Root = File.Exists(location) ? File.ReadAllText(location).Trim() : Path.Combine(local, "Data");
            if (!Path.IsPathRooted(Root)) throw new InvalidDataException("存储位置无效，请检查 " + location);
            Directory.CreateDirectory(Root);
            string file = Path.Combine(Root, "library.json");
            if (File.Exists(file))
            {
                try { Data = Read(file); }
                catch (Exception)
                {
                    string bad = file + ".invalid-" + DateTime.Now.ToString("yyyyMMddHHmmssfff");
                    File.Move(file, bad);
                    try { Data = Read(file + ".bak"); } catch (Exception) { Data = new Library(); }
                    Warning = "已恢复可用配置，损坏的记录已另存到 " + bad;
                }
            }
            else Data = new Library();
        }

        static Library Read(string path)
        {
            return ParseLibrary(File.ReadAllText(path));
        }

        internal static Library ParseLibrary(string text)
        {
            var raw = Json.Deserialize<Dictionary<string,object>>(text);
            object options;
            var prefs = raw.TryGetValue("prefs", out options) ? options as Dictionary<string,object> : null;
            // 0.2.0 persisted the old default even when it was never changed.
            // New saves always include biliSubtitles, so manual choices survive.
            if (prefs != null && !prefs.ContainsKey("biliSubtitles")) prefs["biliDanmaku"] = false;
            Library value = Json.ConvertToType<Library>(raw);
            value.Validate();
            return value;
        }

        static void AtomicWrite(string path, string text)
        {
            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tmp, text, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(tmp, path, path + ".bak", true);
                else File.Move(tmp, path);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }

        public void Save() { AtomicWrite(Path.Combine(Root, "library.json"), Json.Serialize(Data)); }

        // Don't copy locked browser profiles or overwrite existing libraries.
        public bool Choose(string target, bool useExisting)
        {
            target = Path.GetFullPath(target);
            if (String.Equals(target, Root, StringComparison.OrdinalIgnoreCase)) return false;
            Directory.CreateDirectory(target);
            string file = Path.Combine(target, "library.json");
            if (File.Exists(file))
            {
                if (!useExisting) throw new IOException("目标位置已有攻略库");
                Read(file);
            }
            else File.WriteAllText(file, Json.Serialize(Data), new UTF8Encoding(false));
            Directory.CreateDirectory(Path.GetDirectoryName(location));
            AtomicWrite(location, target);
            return true;
        }
    }
}
