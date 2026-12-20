using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace GuoGuo
{
    internal sealed partial class Launcher
    {
        PlayerForm player;
        Entry current;
        readonly Cues cues = new Cues();
        DateTime lastSave, lastCue, lastTrack;
        string subtitle = "";
        bool faded;
        int generation;

        internal static string Normalize(string input)
        {
            string s = (input ?? "").Trim().Trim('"');
            if (s.Length > 4096 || s.Length == 0) throw new ArgumentException("请输入有效的视频地址");
            if (Regex.IsMatch(s, @"^[a-zA-Z]:[\\/]"))
            {
                string ext = Path.GetExtension(s).ToLowerInvariant();
                if (!new[] { ".mp4",".m4v",".webm",".mov",".mkv",".ogv" }.Contains(ext))
                    throw new ArgumentException("请选择支持的本地视频");
                if (!File.Exists(s)) throw new FileNotFoundException("找不到视频，请确认路径后重新选择。");
                return Path.GetFullPath(s);
            }
            Match bv = Regex.Match(s, @"^(?i:bv)([0-9a-zA-Z]{10})$");
            if (bv.Success) return "https://www.bilibili.com/video/BV" + bv.Groups[1].Value + "/";
            if (Regex.IsMatch(s, @"^(?i:av)\d+$")) return "https://www.bilibili.com/video/" + s.ToLowerInvariant() + "/";
            Match share = Regex.Match(s, @"https?://[^\s<>""，。]+", RegexOptions.IgnoreCase);
            Uri uri;
            if (!Uri.TryCreate(share.Success ? share.Value : "https://" + s, UriKind.Absolute, out uri)
                || !uri.IsDefaultPort || !String.IsNullOrEmpty(uri.UserInfo)
                || !(uri.Host == "b23.tv" || uri.Host == "bilibili.com" || uri.Host.EndsWith(".bilibili.com", StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("请粘贴 B 站视频或直播链接、BV 号，或选择本地视频。");
            var link = new UriBuilder(uri) { Scheme="https", Port=-1 };
            Match id = Regex.Match(uri.AbsolutePath, @"^/video/(BV[0-9a-zA-Z]{10}|av\d+)/?$");
            if (id.Success && (uri.Host=="www.bilibili.com" || uri.Host=="m.bilibili.com" || uri.Host=="bilibili.com"))
            {
                link.Host = "www.bilibili.com";
                link.Path = "/video/" + id.Groups[1].Value + "/";
                link.Query = String.Join("&", uri.Query.TrimStart('?').Split('&')
                    .Where(part => Regex.IsMatch(part, @"^(p|t|start_progress|cid)=\d+(\.\d+)?$")));
            }
            return link.Uri.AbsoluteUri;
        }

        void Launch(string value)
        {
            string src = Normalize(value);
            if (player != null) player.Close();
            var next = new PlayerForm(Path.Combine(store.Root, "Browser"));
            player = next;
            generation++;
            if (Data.width >= 220 && Data.height >= 125)
            {
                var rect = new Rectangle(Data.left, Data.top, Data.width, Data.height);
                if (Screen.AllScreens.Any(screen => screen.WorkingArea.Contains(new Rectangle(rect.Left, rect.Top, 150, 54))))
                {
                    next.StartPosition = FormStartPosition.Manual;
                    next.Bounds = rect;
                }
            }
            next.Icon = Icon;
            next.Subtitle += text => { if (player == next) Cue(text, true); };
            next.Danmaku += text => { if (player == next && P.danmaku && !GameWindow.ForegroundBounds().IsEmpty) chat.Enqueue(text); };
            next.Notice += text => { if (player == next) Notice(text); };
            next.FormClosing += delegate
            {
                if (player != next) return;
                CaptureProgress();
                current = null;
                generation++;
                player = null;
                ResetSession();
                Save(); State();
            };
            try
            {
                next.Show();
                next.Open(src, Data.Find(src) == null ? 0 : Data.Find(src).seconds);
                current = Data.Visit(src);
                if (File.Exists(src)) current.title = Path.GetFileName(src);
                ApplyPlayer();
                Save(); State(true);
                if (P.minimize) WindowState = FormWindowState.Minimized;
            }
            catch { next.Close(); throw; }
        }

        void ResetSession()
        {
            cues.Reset(); chat.Clear();
            navigator.Dispose();
            navigator = new Navigator();
            if (!closing) LoadAvatar();
            lastCue = lastTrack = DateTime.MinValue;
            subtitle = "";
        }

        void CaptureProgress()
        {
            if (player == null || current == null) return;
            if (player.WindowState == FormWindowState.Normal)
            {
                Data.left = player.Left; Data.top = player.Top;
                Data.width = player.Width; Data.height = player.Height;
            }
            if (player.Seconds >= 0 && !Double.IsInfinity(player.Seconds) && (player.Seconds > 0 || current.seconds < 1))
                current.seconds = player.Seconds;
            string title = player.VideoTitle;
            if (!String.IsNullOrWhiteSpace(title) && title != "about:blank")
                current.title = title.Substring(0, Math.Min(180, title.Length));
        }

        void ApplyPlayer()
        {
            faded = P.fade && cues.Combat;
            if (player != null) player.Configure(P.opacity / 100d, P.pinned, P.immersive, P.hole, P.dodge, faded);
        }

        void FocusPlayer()
        {
            if (player == null) return;
            if (!player.Visible) player.Show();
            player.WindowState = FormWindowState.Normal;
            player.BringToFront();
            if (!P.immersive) player.Activate();
        }

        void Shortcut(string action)
        {
            if (closing) return;
            if (action == "stop")
            {
                dialog.Enabled = false;
                if (player != null) player.Command("pause");
                previewUntil = DateTime.MinValue;
                P.immersive = false;
                ResetSession(); Change(P); FocusPlayer();
                Notice("已停止自动对话，暂停播放并退出沉浸");
                return;
            }
            bool inGame = !GameWindow.ForegroundBounds().IsEmpty;
            if (!inGame && (ContainsFocus || (player != null && player.IsEditing)
                || (!P.global && (player == null || !player.ContainsFocus)))) return;
            if (action == "dialog")
            {
                if (!P.dialog) { Notice("请先在跑图辅助中允许自动对话"); return; }
                if (inGame)
                {
                    dialog.Enabled = !dialog.Enabled;
                    Notice(dialog.Enabled ? "自动对话已开启" : "自动对话 · " + dialog.Status);
                }
                return;
            }
            if (player == null) return;
            if (action == "visibility")
            {
                if (player.Visible) player.Hide();
                else player.Reveal();
            }
            else if (action == "immersive")
            {
                P.immersive = !P.immersive; Change(P);
                Notice(P.immersive ? "已开启沉浸穿透" : "已退出沉浸穿透");
            }
            else
            {
                if (action == "back" || action == "forward") { ResetSession(); ApplyPlayer(); }
                player.Command(action);
            }
        }

        void Cue(string text, bool track)
        {
            if (closing || String.IsNullOrWhiteSpace(text)) return;
            var now = DateTime.UtcNow;
            if (track) lastTrack = now;
            if (text == subtitle && (now - lastCue).TotalSeconds < 8) { lastCue = now; return; }
            subtitle = text; lastCue = now;
            navigator.SetCue(text);
            if (cues.Accept(text, now) && P.autoPause)
            {
                if (player != null) player.Command("pause");
                Notice(player == null ? "已匹配暂停规则" : "已暂停 · 打完怪后继续播放");
            }
            if (faded != (P.fade && cues.Combat)) ApplyPlayer();
        }
    }
}
