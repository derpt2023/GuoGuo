using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace GuoGuo
{
    // Only stable releases and exact filenames for this build are eligible.
    // Always use the repository's own download URL, never a URL from the UI.
    internal sealed class ReleaseInfo
    {
        internal const string Repository = "derpt2023/GuoGuo";
        internal const string Page = "https://github.com/" + Repository + "/releases";
        internal static readonly Version Current = Assembly.GetExecutingAssembly().GetName().Version;
#if GG_ARM64
        internal const string Architecture = "arm64";
#else
        internal static readonly string Architecture = Environment.Is64BitProcess ? "x64" : "x86";
#endif
        internal readonly Version Version;
        internal readonly string Url, Hash;
        internal readonly int Size;

        ReleaseInfo(Version version, string url, string hash, int size)
        {
            Version=version; Url=url; Hash=hash; Size=size;
        }

        sealed class Asset
        {
            public string name { get; set; }
            public string digest { get; set; }
            public string browser_download_url { get; set; }
            public long size { get; set; }
        }

        sealed class Release
        {
            public string tag_name { get; set; }
            public bool draft { get; set; }
            public bool prerelease { get; set; }
            public Asset[] assets { get; set; }
        }

        internal static ReleaseInfo Parse(string json, Version installed, string arch)
        {
            var data = new JavaScriptSerializer { MaxJsonLength=1024*1024, RecursionLimit=16 }.Deserialize<Release>(json);
            if (data == null || data.draft || data.prerelease ||
                !Regex.IsMatch(data.tag_name ?? "",@"\Av[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z"))
                throw new InvalidDataException("没有可识别的正式版本");
            var version = new Version(data.tag_name.Substring(1)+".0");
            if (version <= installed) return null;
            string name = "GuoGuo_" + version.ToString(3) + "_windows-" + arch + ".zip";
            string url = Page + "/download/" + data.tag_name + "/" + name;
            var asset = (data.assets ?? new Asset[0]).SingleOrDefault(a => a.name == name);
            if (asset == null || asset.browser_download_url != url || asset.size<=0 ||
                asset.size>UpdatePackage.MaxZip || !Regex.IsMatch(asset.digest ?? "",@"\Asha256:[0-9a-fA-F]{64}\z"))
                throw new InvalidDataException("新版缺少适用于本机的安装包或校验信息");
            return new ReleaseInfo(version,url,asset.digest.Substring(7), (int)asset.size);
        }
    }

    internal static class ReleaseClient
    {
        const string Latest = "https://api.github.com/repos/" + ReleaseInfo.Repository + "/releases/latest";

        static HttpClient Client(int limit)
        {
            var client = new HttpClient(new HttpClientHandler { UseCookies=false, MaxAutomaticRedirections=4 }) {
                MaxResponseContentBufferSize=limit, Timeout=TimeSpan.FromSeconds(limit<=1024*1024 ? 18 : 90)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("GuoGuo/" + ReleaseInfo.Current.ToString(3));
            return client;
        }

        internal static async Task<ReleaseInfo> Check(CancellationToken token)
        {
            using (var client = Client(1024*1024))
            using (var response = await client.GetAsync(Latest,token).ConfigureAwait(false))
            {
                if (response.StatusCode==HttpStatusCode.NotFound)
                    throw new InvalidDataException("暂未找到公开发布的版本");
                if (response.StatusCode==HttpStatusCode.Forbidden || (int)response.StatusCode==429)
                    throw new InvalidDataException("GitHub 暂时限制了请求，请稍后再试");
                response.EnsureSuccessStatusCode();
                string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return ReleaseInfo.Parse(json,ReleaseInfo.Current,ReleaseInfo.Architecture);
            }
        }

        internal static async Task<byte[]> Download(ReleaseInfo release,CancellationToken token)
        {
            using (var client = Client(UpdatePackage.MaxZip))
            using (var response = await client.GetAsync(release.Url,token).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                byte[] zip = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if (zip.Length != release.Size) throw new InvalidDataException("安装包下载不完整");
                UpdatePackage.Verify(zip,release.Hash);
                return zip;
            }
        }
    }
}
