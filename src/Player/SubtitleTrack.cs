using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace GuoGuo
{
    // Imported captions never enter the remote site's DOM.
    internal sealed class SubtitleTrack
    {
        sealed class Line
        {
            public double Start, End;
            public string Text;
        }

        const int Limit = 4 * 1024 * 1024;
        readonly List<Line> lines = new List<Line>();
        static readonly Regex Timing = new Regex(
            @"^\s*((?:[0-9]{1,3}:)?[0-5]?\d:[0-5]\d(?:[,.]\d{1,3})?)\s*-->\s*((?:[0-9]{1,3}:)?[0-5]?\d:[0-5]\d(?:[,.]\d{1,3})?)(?:\s|$)");

        public static SubtitleTrack Load(string file)
        {
            if (new FileInfo(file).Length > Limit) throw new InvalidDataException("字幕文件超过 4 MB");
            string content;
            try { content = File.ReadAllText(file, new UTF8Encoding(false, true)); }
            catch (DecoderFallbackException) { content = File.ReadAllText(file, Encoding.GetEncoding(936)); }
            return Parse(content);
        }

        public static SubtitleTrack Parse(string content)
        {
            var track = new SubtitleTrack();
            content = content.TrimStart('\uFEFF', ' ', '\t', '\n', '\r');
            if (content.StartsWith("{"))
            {
                var serializer = new JavaScriptSerializer { MaxJsonLength = Limit, RecursionLimit = 8 };
                var root = serializer.Deserialize<Dictionary<string, object>>(content);
                object body;
                if (root.TryGetValue("body", out body) && body is System.Collections.IList)
                foreach (object item in (System.Collections.IList)body)
                {
                    var row = item as Dictionary<string, object>;
                    if (row != null && row.ContainsKey("from") && row.ContainsKey("to") && row.ContainsKey("content"))
                        track.Add(Convert.ToDouble(row["from"], CultureInfo.InvariantCulture),
                            Convert.ToDouble(row["to"], CultureInfo.InvariantCulture), row["content"] as string);
                }
            }
            else
            {
                string[] rows = content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                for (int i = 0; i < rows.Length; i++)
                {
                    Match mark = Timing.Match(rows[i]);
                    if (!mark.Success) continue;
                    int first = ++i;
                    while (i < rows.Length && !String.IsNullOrWhiteSpace(rows[i]) && !Timing.IsMatch(rows[i])) i++;
                    track.Add(Time(mark.Groups[1].Value), Time(mark.Groups[2].Value),
                        String.Join(" ", rows, first, i - first));
                    i--;
                }
            }
            if (track.lines.Count == 0) throw new InvalidDataException("没有有效字幕，请使用 SRT、VTT 或 B 站 JSON 字幕");
            track.lines.Sort((a, b) => a.Start.CompareTo(b.Start));
            return track;
        }

        static double Time(string s)
        {
            return s.Replace(',', '.').Split(':').Aggregate(0d, (total, part) =>
                total * 60 + Double.Parse(part, CultureInfo.InvariantCulture));
        }

        void Add(double start, double end, string text)
        {
            if (!(start >= 0 && end > start) || String.IsNullOrWhiteSpace(text)) return;
            text = WebUtility.HtmlDecode(Regex.Replace(text, @"<[^<>]{0,200}>", "")).Trim();
            if (text.Length > 0) lines.Add(new Line { Start = start, End = end, Text = text.Substring(0, Math.Min(text.Length, 300)) });
        }

        public string At(double seconds)
        {
            int lo = 0, hi = lines.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (seconds < lines[mid].Start) hi = mid;
                else lo = mid + 1;
            }
            return lo > 0 && seconds < lines[lo - 1].End ? lines[lo - 1].Text : "";
        }
    }
}
