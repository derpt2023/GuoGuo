using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace GuoGuo
{
    internal sealed partial class PlayerForm : Form
    {
        readonly string profile;
        readonly WebView2 view = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Black };
        readonly JavaScriptSerializer json = new JavaScriptSerializer { RecursionLimit = 5, MaxJsonLength = 8192 };
        SubtitleTrack track;
        string previous = "";
        Uri target;
        string pageAddress, pageSource;
        double resume;
        double[] viewport;
        bool editing, ready, problem, projection;
        bool siteDanmaku = false, siteHighest = true, siteSubtitles = true;
        bool ClosedOrClosing { get { return IsDisposed || Disposing; } }

        public event Action<string> Subtitle, Danmaku, Notice;
        public event Action<bool> PlayingChanged;
        public event Action PlaybackInterrupted, ProjectionReset;
        public event Action<Bitmap> AuthorAvatar;
        public double Seconds { get; private set; }
        public bool HasProgress { get; private set; }
        public bool Playing { get; private set; }
        public string Source { get; private set; }
        public string VideoTitle { get; private set; }
        public bool IsEditing { get { return ContainsFocus && editing; } }

        public PlayerForm(string browserDataPath)
        {
            profile = browserDataPath;
            BuildWindow();
        }

        public void Open(string source, double seconds)
        {
            if (target != null) throw new InvalidOperationException("当前浮窗已经打开视频");
            target = new Uri(source, UriKind.Absolute);
            if (target.IsFile)
            {
                if (target.IsUnc || !File.Exists(source) ||
                    !new[] { ".mp4", ".webm", ".mov", ".m4v", ".mkv", ".ogv" }.Contains(Path.GetExtension(source).ToLowerInvariant()))
                    throw new InvalidDataException("请选择受支持的本地视频");
                VideoTitle = Path.GetFileName(source);
            }
            else if (!Approved(target.AbsoluteUri)) throw new ArgumentException("请打开 B 站链接");
            Source = source;
            resume = seconds > 0 && !Double.IsInfinity(seconds) ? seconds : 0;
            Start();
        }

        bool Approved(string address)
        {
            Uri uri;
            if (!Uri.TryCreate(address, UriKind.Absolute, out uri)) return false;
            if (target.IsFile) return uri.IsFile && uri == target;
            return uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo == "" &&
                (uri.Host == "b23.tv" || uri.Host == "bilibili.com" ||
                uri.Host.EndsWith(".bilibili.com", StringComparison.OrdinalIgnoreCase));
        }

        async void Start()
        {
            try
            {
                var env = await BiliProfile.Open(profile);
                if (ClosedOrClosing) return;
                await view.EnsureCoreWebView2Async(env);
                if (ClosedOrClosing) return;
                var core = view.CoreWebView2;
                BiliProfile.Configure(core, true);
                if (target.Host=="www.bilibili.com" || target.Host=="live.bilibili.com" || target.Host=="b23.tv")
                {
                    // Set autoplay for the requested player origin before the
                    // first media element is created. Some runtimes reject its
                    // initial play() before PermissionRequested is delivered.
                    try
                    {
                        await core.Profile.SetPermissionStateAsync(CoreWebView2PermissionKind.Autoplay,
                            target.Host=="b23.tv" ? "https://www.bilibili.com" : target.GetLeftPart(UriPartial.Authority),
                            CoreWebView2PermissionState.Allow);
                    }
                    catch (NotImplementedException) { }
                    catch (NotSupportedException) { }
                    catch (System.Runtime.InteropServices.COMException) { }
                    if (ClosedOrClosing) return;
                }
                core.DownloadStarting += (s,e) => {
                    e.Cancel = true;
                    if (target.IsFile) Alert("系统暂不支持此视频格式，请换用 H.264 MP4");
                };
                core.NewWindowRequested += (s,e) => { e.Handled = true; };
                core.NavigationStarting += (s,e) =>
                {
                    if (!Approved(e.Uri)) { e.Cancel = true; return; }
                    ready = problem = editing = Playing = false;
                    InterruptPlayback();
                    if (projection && ProjectionReset != null) ProjectionReset();
                    viewport = null;
                    previous = "";
                };
                // SourceChanged also covers history.pushState navigation without a page reload.
                core.SourceChanged += (s,e) =>
                {
                    pageAddress = core.Source;
                    string prior = pageSource;
                    pageSource = target.IsFile ? Source : BiliPage.HistoryLink(pageAddress);
                    if (pageSource == null && pageAddress == target.AbsoluteUri) pageSource = target.AbsoluteUri;
                    if (prior != null && prior != pageSource)
                    {
                        previous = "";
                        InterruptPlayback();
                    }
                    ChangeAuthorPage(pageAddress);
                };
                core.NavigationCompleted += (s,e) =>
                {
                    // Direct media navigations can be handed to the internal player as ConnectionAborted.
                    if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled &&
                        !(target.IsFile && e.WebErrorStatus == CoreWebView2WebErrorStatus.ConnectionAborted))
                        Alert("网页加载失败 · " + e.WebErrorStatus);
                };
                core.WebMessageReceived += Receive;
                string script;
                using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream("GuoGuo.Player.bridge.js"))
                using (var reader = new StreamReader(input)) script = reader.ReadToEnd();
                await core.AddScriptToExecuteOnDocumentCreatedAsync(script);
                if (!ClosedOrClosing) core.Navigate(target.AbsoluteUri);
            }
            catch (Exception ex)
            {
                if (!ClosedOrClosing) Alert("无法启动播放器 · " + ex.Message);
            }
        }

        // Incoming observations have no shell, file or input access.
        sealed class Report
        {
            public string kind { get; set; }
            public string title { get; set; }
            public string caption { get; set; }
            public string text { get; set; }
            public bool enabled { get; set; }
            public bool mediaReady { get; set; }
            public double seconds { get; set; }
            public double duration { get; set; }
            public double speed { get; set; }
            public double[] viewport { get; set; }
            public bool playing { get; set; }
            public bool editing { get; set; }
            public bool muted { get; set; }
            public int error { get; set; }
        }

        void Receive(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (ClosedOrClosing || !Approved(e.Source)) return;
            Report data;
            try { data = json.Deserialize<Report>(e.WebMessageAsJson); }
            catch (Exception) { return; }
            if (data == null) return;
            switch (data.kind)
            {
                case "ready":
                    ready = true;
                    Post(new { mode = Mode, resume, siteDanmaku, siteHighest, siteSubtitles, projection });
                    break;
                case "editing":
                    editing = data.editing;
                    break;
                case "blocked":
                    Alert("请点击浮窗里的播放键开始播放");
                    break;
                case "mutedStart":
                    Alert("已静音播放，点击扬声器图标开启声音");
                    break;
                case "chatSwitched":
                    Alert(!data.enabled ? "已关闭 B 站弹幕" :
                        projection ? "已开启弹幕 · 投射到游戏" : "已开启小窗弹幕");
                    break;
                case "chatUnavailable":
                    Alert("未找到弹幕开关，请等待 B 站播放器加载");
                    break;
                case "author":
                    if (AuthorAvatar != null && authorPage != null && AuthorPage(e.Source) == authorPage)
                        LoadAuthor(data.text);
                    break;
                case "resetChat":
                    if (projection && ProjectionReset != null) ProjectionReset();
                    break;
                case "resetCues":
                    if (e.Source == pageAddress)
                    {
                        previous = "";
                        InterruptPlayback();
                    }
                    break;
                case "chat":
                    if (projection && data.playing && data.enabled && authorPage != null && AuthorPage(e.Source) == authorPage &&
                        Danmaku != null && !String.IsNullOrWhiteSpace(data.text) && data.text.Length <= 250)
                        Danmaku(data.text);
                    break;
                case "progress":
                    if (!ready || e.Source != pageAddress) return;
                    if (data.error != 0 && !problem)
                    {
                        problem = true;
                        Alert("媒体错误 " + data.error + " · 请确认网络或视频编码");
                    }
                    editing = data.editing;
                    viewport = data.viewport;
                    // Keep the last complete observation during navigation and buffering.
                    // In particular, zero is a valid position only on a loaded video.
                    if (data.mediaReady && data.error == 0 && pageSource != null &&
                        data.seconds >= 0 && data.seconds < 1e9)
                    {
                        Source = pageSource;
                        Seconds = data.seconds;
                        if (!target.IsFile) VideoTitle = data.title;
                        HasProgress = true;
                        resume = 0;
                    }
                    if (Playing != data.playing)
                    {
                        Playing = data.playing;
                        if (!Playing) InterruptPlayback();
                        if (PlayingChanged != null) PlayingChanged(Playing);
                    }
                    string line = track != null ? track.At(Seconds) : data.caption ?? "";
                    if (Playing && data.mediaReady && line != previous)
                    {
                        previous = line;
                        if (line.Length > 0 && line.Length <= 300 && Subtitle != null) Subtitle(line);
                    }
                    UpdateToolbar(data, track != null ? line : "");
                    break;
            }
        }

        void Alert(string text)
        {
            if (ClosedOrClosing) return;
            ShowStatus(text);
            if (Notice != null) Notice(text);
        }

        void Post(object message)
        {
            if (!ready || ClosedOrClosing) return;
            try { view.CoreWebView2.PostWebMessageAsJson(json.Serialize(message)); }
            catch (InvalidOperationException) { ready = false; }
        }

        public void SetBiliOptions(bool danmaku, bool highest, bool subtitles)
        {
            if (siteDanmaku == danmaku && siteHighest == highest && siteSubtitles == subtitles) return;
            siteDanmaku = danmaku;
            siteHighest = highest;
            siteSubtitles = subtitles;
            Post(new { siteDanmaku, siteHighest, siteSubtitles });
        }

        public void SetProjection(bool enabled)
        {
            if (projection == enabled) return;
            projection = enabled;
            if (!enabled && ProjectionReset != null) ProjectionReset();
            Post(new { projection });
        }

        void InterruptPlayback()
        {
            if (PlaybackInterrupted != null) PlaybackInterrupted();
        }

        public void Command(string action)
        {
            if (action == "back" || action == "forward" || action == "pause" || (action == "toggle" && Playing))
                InterruptPlayback();
            switch (action)
            {
                case "chatToggle":
                    if (target == null || target.IsFile) Alert("小窗弹幕仅适用于 B 站视频和直播");
                    else if (!ready) Alert("请等待 B 站播放器加载");
                    else Post(new { action });
                    break;
                case "toggle": case "play": case "pause": case "back": case "forward": case "speed": case "mute":
                    Post(new { action });
                    break;
            }
        }

        public void ImportSubtitles(string file)
        {
            track = SubtitleTrack.Load(file);
            InterruptPlayback();
            previous = "";
            Alert("已加载字幕 · " + Path.GetFileName(file));
        }

        public async Task<Bitmap> CaptureAsync()
        {
            var bounds = viewport;
            if (!ready || ClosedOrClosing || bounds == null || bounds.Length != 4 ||
                bounds.Any(x => Double.IsNaN(x) || x < -0.01 || x > 1.01) ||
                bounds[0] + bounds[2] > 1.01 || bounds[1] + bounds[3] > 1.01) return null;
            try
            {
                using (var stream = new MemoryStream())
                {
                    await view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, stream);
                    if (ClosedOrClosing || stream.Length == 0) return null;
                    stream.Position = 0;
                    using (var image = new Bitmap(stream))
                    {
                        var crop = new Rectangle((int)Math.Round(bounds[0] * image.Width), (int)Math.Round(bounds[1] * image.Height),
                            (int)Math.Round(bounds[2] * image.Width), (int)Math.Round(bounds[3] * image.Height));
                        crop.Intersect(new Rectangle(Point.Empty, image.Size));
                        if (crop.Width < 32 || crop.Height < 32) return null;
                        return image.Clone(crop, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    }
                }
            }
            catch (InvalidOperationException) { return null; }
            catch (System.Runtime.InteropServices.COMException) { return null; }
        }
    }
}
