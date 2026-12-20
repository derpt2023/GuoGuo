using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GuoGuo
{
    internal sealed partial class Launcher
    {
        Navigator navigator = new Navigator();
        readonly FrameReader reader = new FrameReader();
        readonly Danmaku chat = new Danmaku();
        readonly Timer anim = new Timer();
        DateTime previewUntil, bannerUntil, rendered, lastFrame, lastGameCheck;
        bool running;
        string banner = "", frameProblem = "";
        bool reading, wasPreview;
        Rectangle game;
        bool Previewing { get { return previewUntil > DateTime.UtcNow; } }

        void Preview(bool sample = true)
        {
            previewUntil = DateTime.UtcNow.AddSeconds(8);
            wasPreview = true;
            if (sample)
            {
                navigator.SetCue("向东北方向走");
                chat.Enqueue("前方有宝箱");
                chat.Enqueue("沿着河边往北走");
                chat.Enqueue("从左边绕过去");
                Notice("投影预览 · 8 秒后自动关闭");
            }
        }

        void UpdateState(object sender, EventArgs e)
        {
            if (closing) return;
            game = GameWindow.ForegroundBounds();
            DateTime now = DateTime.UtcNow;
            if (!game.IsEmpty) running = true;
            else if ((now - lastGameCheck).TotalSeconds > 4)
            {
                lastGameCheck = now;
                running = GameRunning();
            }
            if (wasPreview && !Previewing) { chat.Clear(); wasPreview = false; }
            if (faded != (P.fade && cues.Combat)) ApplyPlayer();
            if (current != null)
            {
                string oldTitle = current.title;
                CaptureProgress();
                if (current.title != oldTitle && Ready)
                    Send(new { type="title", title=current.title, source=current.source });
                if ((now - lastSave).TotalSeconds > 12) { Save(); lastSave = now; }
            }
            string vision = String.IsNullOrEmpty(frameProblem) ? navigator.Status : frameProblem;
            Send(new { type="live", game=running, seconds=current==null?0:current.seconds,
                vision=game.IsEmpty ? "等待游戏切到前台 · " + vision : vision,
                talk="自动对话 · " + dialog.Status,
                caption=(P.ocr ? reader.Status : "画面识别已关闭") + " · " + (subtitle == "" ? "等待字幕" : subtitle) });
            if (!reading && !testing && (player != null || !game.IsEmpty)) Analyze(game);
        }

        async void Analyze(Rectangle target)
        {
            var nav = navigator;
            var prefs = P;
            var session = generation;
            var movie = player;
            bool map = movie != null && !target.IsEmpty && (prefs.direction || prefs.radar);
            bool ocr = prefs.ocr && (prefs.autoPause || prefs.fade || prefs.direction)
                && (DateTime.UtcNow - lastTrack).TotalSeconds > 3;
            bool video = movie != null && movie.Visible && movie.WindowState != FormWindowState.Minimized &&
                (ocr || map);
            if (!map && !video) return;
            reading = true;
            try
            {
                using (var frame = video ? await movie.CaptureAsync() : null)
                {
                    if (closing || session != generation) return;
                    string result = await Task.Run(async delegate
                    {
                        if (map && GameWindow.ForegroundBounds() == target)
                        {
                            using (var a = Frames.CopyMap(target, prefs.gameMap))
                            using (var b = frame == null ? null : frame.Clone(Frames.Locate(frame.Size, prefs.videoMap), PixelFormat.Format32bppArgb))
                                nav.Analyze(a, b);
                        }
                        if (ocr && frame != null) return await reader.Read(frame);
                        return "";
                    });
                    if (closing || session != generation || movie != player) return;
                    frameProblem = "";
                    if ((DateTime.UtcNow - lastTrack).TotalSeconds > 3) Cue(result, false);
                }
            }
            catch (Exception ex) { frameProblem = "取帧暂不可用 · " + ex.Message; }
            finally { reading = false; }
        }

        void Render(object sender, EventArgs e)
        {
            if (closing) return;
            var now = DateTime.UtcNow;
            bool demo = Previewing;
            Rectangle bounds = demo && game.IsEmpty ? Screen.FromControl(this).WorkingArea : game;
            bool toast = bannerUntil > now;
            bool chatting = chat.Busy && (P.danmaku || demo);
            int ms = chatting ? 33 : 95;
            if (anim.Interval != ms) anim.Interval = ms;
            if (bounds.IsEmpty || ((!navigator.Active || (!P.direction && !P.radar)) && !chatting && !demo && !toast && !dialog.Enabled))
            {
                if (overlay.Visible) overlay.Clear();
                if (!demo && bounds.IsEmpty) chat.Clear();
                return;
            }
            if (!demo && GameWindow.ForegroundBounds() != bounds) { overlay.Clear(); return; }
            if (!chatting && (now - lastFrame).TotalMilliseconds < 90) return;
            lastFrame = now;
            var screen = new Rectangle(Point.Empty, bounds.Size);
            var map = Frames.Locate(bounds.Size, P.gameMap);
            // Most of the time only the compass needs a surface. Avoid updating a
            // full-screen bitmap every frame while playing on a high-DPI display.
            var area = screen;
            if (!demo && !toast && !dialog.Enabled && !chatting && !P.radar)
                area = Rectangle.Intersect(screen, Rectangle.Inflate(map, 52, 52));
            var target = area;
            target.Offset(bounds.Location);
            float dt = Math.Max(0, Math.Min(.2f,(float)(now - rendered).TotalSeconds));
            rendered = now;
            try
            {
                overlay.Present(target, g =>
                {
                    g.TranslateTransform(-area.X, -area.Y);
                    var obstacles = new List<Rectangle>();
                    if (P.direction || P.radar || demo)
                    {
                        navigator.Draw(g, screen, map, demo || P.direction, demo || P.radar);
                        obstacles.AddRange(navigator.Obstacles);
                        if (demo)
                        {
                            using (var pen = new Pen(Color.FromArgb(195, 1, 160, 130), 3))
                                g.DrawEllipse(pen, map);
                        }
                    }
                    obstacles.Add(Rectangle.Inflate(map, 18, 18));
                    if (player != null && player.Visible)
                    {
                        var window = player.Bounds;
                        window.Offset(-bounds.X,-bounds.Y);
                        obstacles.Add(Rectangle.Inflate(window, 8, 8));
                    }
                    if (toast || dialog.Enabled)
                    {
                        using (var font = new Font("Microsoft YaHei UI", 16, FontStyle.Bold, GraphicsUnit.Pixel))
                        using (var bg = new SolidBrush(Color.FromArgb(210, 20, 52, 58)))
                        {
                            string title = toast ? banner : "自动对话 · " + dialog.Status;
                            int w = (int)g.MeasureString(title,font).Width + 32;
                            var box = new Rectangle((bounds.Width - w)/2, 30, w, 41);
                            g.FillRectangle(bg, box);
                            g.DrawString(title, font, Brushes.White, box.X+16, box.Y+9);
                            obstacles.Add(box);
                        }
                    }
                    if (chatting) chat.Draw(g, screen, P, obstacles, dt);
                });
            }
            catch (Exception ex) { overlay.Clear(); frameProblem = "投影失败 · " + ex.Message; }
        }
    }
}
