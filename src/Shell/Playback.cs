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
        BiliLoginForm login;
        Entry current;
        readonly Cues cues = new Cues();
        readonly Timer cueTimer = new Timer();
        DateTime lastSave, lastTrack;
        string subtitle = "";
        bool faded, progressDirty;
        int generation;
        string Profile { get { return Path.Combine(store.Root, "Browser"); } }

        void Login()
        {
            if (login == null || login.IsDisposed)
            {
                login = new BiliLoginForm(Profile);
                login.Icon = Icon;
                login.Show(this);
            }
            else
            {
                login.WindowState = FormWindowState.Normal;
                login.Activate();
            }
        }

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
            return BiliPage.VideoLink(link.Uri, true) ?? link.Uri.AbsoluteUri;
        }

        void Launch(string value)
        {
            string src = Normalize(value);
            if (player != null) player.Close();
            var next = new PlayerForm(Profile);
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
            next.PlayingChanged += playing =>
            {
                if (player != next) return;
                chat.Paused = !playing;
                if (playing && cues.Combat) RestoreOpacity();
            };
            next.PlaybackInterrupted += () =>
            {
                if (player != next) return;
                generation++; // Discard any OCR result from before the pause or seek.
                cueTimer.Stop();
                cues.CancelPending();
            };
            next.SetBiliOptions(P.biliDanmaku, P.highest, P.biliSubtitles);
            next.Subtitle += text => { if (player == next) Cue(text, true); };
            next.AuthorAvatar += image => { if (player == next) SetAuthorAvatar(image); };
            next.ProjectionReset += () => { if (player == next) chat.Clear(); };
            next.Danmaku += text => { if (player == next && P.danmaku && !GameWindow.ForegroundBounds().IsEmpty) chat.Enqueue(text); };
            next.Notice += text => { if (player == next) Notice(text); };
            next.FormClosing += delegate
            {
                if (player != next) return;
                CaptureProgress();
                current = null;
                generation++;
                player = null;
                SetAuthorAvatar(null);
                ResetSession();
                if (!closing) { Save(); State(); }
            };
            try
            {
                next.Show();
                // Older records can include both p and cid in a different order.
                Entry prior = Data.Find(value) ?? Data.Find(src);
                next.Open(src, prior == null ? 0 : prior.seconds);
                current = Data.Visit(prior == null ? src : prior.source);
                progressDirty = false;
                if (File.Exists(src)) current.title = Path.GetFileName(src);
                ApplyPlayer();
                Save(); lastSave = DateTime.UtcNow;
                State(true);
                if (P.minimize) WindowState = FormWindowState.Minimized;
            }
            catch { next.Close(); throw; }
        }

        void ResetSession()
        {
            cueTimer.Stop();
            cues.Reset(); chat.Clear();
            navigator.Dispose();
            navigator = new Navigator();
            if (!closing) LoadAvatar();
            lastTrack = DateTime.MinValue;
            subtitle = "";
        }

        void CaptureProgress()
        {
            if (player == null || current == null) return;
            if (!P.dock && player.WindowState == FormWindowState.Normal)
            {
                Data.left = player.Left; Data.top = player.Top;
                Data.width = player.Width; Data.height = player.Height;
            }
            if (!player.HasProgress) return;
            if (current.source != player.Source && BiliPage.DifferentGuide(current.source, player.Source))
                current = Data.Visit(player.Source);
            Data.UpdatePlayback(current, player.Source, player.VideoTitle, player.Seconds);
        }

        void UpdateHistory(DateTime now)
        {
            if (current == null) return;
            string oldTitle = current.title, oldSource = current.source;
            double oldTime = current.seconds;
            CaptureProgress();
            bool switched = current.source != oldSource;
            if (switched) State();
            else if (current.title != oldTitle)
                Send(new { type="title", title=current.title, source=current.source });

            progressDirty |= switched || current.seconds != oldTime || current.title != oldTitle;
            if (switched || (progressDirty && (now - lastSave).TotalSeconds >= 10))
            {
                Save();
                lastSave = now;
            }
        }

        void ApplyPlayer()
        {
            faded = P.fade && cues.Combat;
            if (player == null) return;
            player.SetBiliOptions(P.biliDanmaku, P.highest, P.biliSubtitles);
            player.SetProjection(P.danmaku);
            player.Configure(P.opacity / 100d, P.pinned, P.immersive, P.hole, P.dodge && !P.dock, faded);
            player.AnchorTo(P.dock, game);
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
                if (gameKeys != null) gameKeys.CancelDialog();
                dialog.Enabled = false;
                if (player != null) player.Command("pause");
                previewUntil = DateTime.MinValue;
                P.immersive = false;
                ResetSession(); Change(P); FocusPlayer();
                Notice("已停止自动对话，暂停播放并退出沉浸");
                return;
            }
            bool inGame = !GameWindow.ForegroundBounds().IsEmpty;
            if (!inGame && (ContainsFocus || (login != null && !login.IsDisposed && login.ContainsFocus) || (player != null && player.IsEditing)
                || (!P.global && (player == null || !player.ContainsFocus)))) return;
            if (action == "dialog")
            {
                if (RemoteDialog) return;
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
            else Transport(action);
        }

        void RestoreOpacity()
        {
            cues.Resume(DateTime.UtcNow);
            ApplyPlayer();
        }

        void Transport(string action)
        {
            if (player == null) return;
            if (action == "back" || action == "forward") { ResetSession(); ApplyPlayer(); }
            if (action == "toggle" && cues.Combat)
            {
                RestoreOpacity();
                action = "play";
            }
            player.Command(action);
        }

        void Cue(string text, bool track, bool test = false)
        {
            if (closing) return;
            if (String.IsNullOrWhiteSpace(text))
            {
                if (test) Notice("请输入一句攻略字幕");
                return;
            }
            var now = DateTime.UtcNow;
            if (test && cues.Due.HasValue)
            {
                Notice("正在等待暂停，请稍后再测试");
                return;
            }
            if (track) lastTrack = now;
            subtitle = text;
            if (test && (player == null || !player.Playing))
            {
                // A dry run must never leave a pending pause for the next video.
                var probe = new Cues();
                probe.Configure(P);
                Notice(probe.Accept(text, now) ? "已匹配 · 立即暂停" : probe.Due.HasValue ?
                    "已匹配 · 延迟 " + P.pauseDelay + " 秒暂停" : "这句字幕未触发暂停");
                return;
            }
            if (!P.autoPause || player == null || !player.Playing) return;
            if (cues.Accept(text, now)) PauseGuide();
            else if (cues.Due.HasValue)
            {
                if (!cueTimer.Enabled) SchedulePause();
                if (test) Notice("已匹配 · " + P.pauseDelay + " 秒后暂停");
            }
            else if (test) Notice("这句字幕未触发暂停");
        }

        void SchedulePause()
        {
            double ms = (cues.Due.Value - DateTime.UtcNow).TotalMilliseconds;
            cueTimer.Interval = (int)Math.Max(1, Math.Min(60000, Math.Ceiling(ms)));
            cueTimer.Start();
        }

        void CheckPause(object sender, EventArgs e)
        {
            cueTimer.Stop();
            if (closing || !cues.Due.HasValue) return;
            if (!P.autoPause || player == null || !player.Playing) cues.CancelPending();
            else if (cues.Tick(DateTime.UtcNow)) PauseGuide();
            else SchedulePause();
        }

        void PauseGuide()
        {
            player.Command("pause");
            Notice("已暂停 · 按播放键继续");
            ApplyPlayer();
        }
    }
}
