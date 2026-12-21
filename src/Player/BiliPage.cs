using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace GuoGuo
{
    // Only the browser's document address can identify a playing video.
    internal static class BiliPage
    {
        public static string VideoLink(Uri uri, bool keepStart)
        {
            if (uri.Host != "www.bilibili.com" && uri.Host != "m.bilibili.com" && uri.Host != "bilibili.com")
                return null;
            Match id = Regex.Match(uri.AbsolutePath, @"^/video/(BV[0-9a-zA-Z]{10}|av[0-9]+)/?$");
            if (!id.Success) return null;
            var fields = uri.Query.TrimStart('?').Split('&');
            // A previous cid can survive a part change. An explicit p takes precedence.
            string part = fields.FirstOrDefault(x => Regex.IsMatch(x, @"^p=[1-9][0-9]*$")) ??
                fields.FirstOrDefault(x => Regex.IsMatch(x, @"^cid=[1-9][0-9]*$"));
            var query = fields.Where(x => keepStart && Regex.IsMatch(x, @"^(t|start_progress)=[0-9]+(\.[0-9]+)?$"));
            if (part != null) query = new[] { part }.Concat(query);
            string suffix = String.Join("&", query);
            return "https://www.bilibili.com/video/" + id.Groups[1].Value + "/" +
                (suffix == "" ? "" : "?" + suffix);
        }

        public static string HistoryLink(string address)
        {
            Uri uri;
            if (!Uri.TryCreate(address, UriKind.Absolute, out uri) || uri.Scheme != Uri.UriSchemeHttps ||
                !uri.IsDefaultPort || uri.UserInfo.Length != 0) return null;
            if (uri.Host == "live.bilibili.com" && Regex.IsMatch(uri.AbsolutePath, @"^/[0-9]+/?$"))
                return uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
            return VideoLink(uri, false);
        }

        public static bool DifferentGuide(string previous, string next)
        {
            string from = HistoryLink(previous), to = HistoryLink(next);
            // Resolve shared links and av-to-BV redirects in the original row.
            if (from == null || to == null ||
                (from.Contains("/video/av") && to.Contains("/video/BV"))) return false;
            return from.Split('?')[0] != to.Split('?')[0];
        }
    }
}
