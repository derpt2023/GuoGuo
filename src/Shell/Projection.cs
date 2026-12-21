using System;
using System.Collections.Generic;
using System.Drawing;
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
        bool wasPreview;
        Rectangle game;
        bool Previewing { get { return previewUntil > DateTime.UtcNow; } }

        void Preview(bool sample = true)
        {
            previewUntil = DateTime.UtcNow.AddSeconds(8);
            wasPreview = true;
            if (sample)
            {
                navigator.Preview();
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
            if (!game.IsEmpty && player != null && P.dock) player.AnchorTo(true,game);
            DateTime now = DateTime.UtcNow;
            if (!game.IsEmpty) running = true;
            else if ((now - lastGameCheck).TotalSeconds > 4)
            {
                lastGameCheck = now;
                running = GameRunning();
            }
            if (wasPreview && !Previewing) { chat.Clear(); wasPreview = false; }
            if ((now - lastClean).TotalSeconds >= 2) CleanFrames();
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
            if (P.radar && mapProblem != "") vision += " · " + mapProblem;
            if (P.cacheSeconds > 0 && cacheProblem != "") vision += " · " + cacheProblem;
            TraceStatus(vision);
            Send(new { type="live", game=running, seconds=current==null?0:current.seconds,
                vision=game.IsEmpty ? "等待游戏切到前台 · " + vision : vision,
                talk="自动对话 · " + dialog.Status,
                caption=(P.ocr ? reader.Status : "画面识别已关闭") + " · " + (subtitle == "" ? "等待字幕" : subtitle) });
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
                    var window = Rectangle.Empty;
                    if (player != null && player.Visible)
                    {
                        window = player.Bounds;
                        window.Offset(-bounds.X,-bounds.Y);
                        obstacles.Add(Rectangle.Inflate(window, 8, 8));
                    }
                    if (P.direction || P.radar || demo)
                    {
                        navigator.Draw(g, screen, map, demo || P.direction, demo || P.radar, window);
                        obstacles.AddRange(navigator.Obstacles);
                        if (demo)
                        {
                            using (var pen = new Pen(Color.FromArgb(195, 1, 160, 130), 3))
                                g.DrawEllipse(pen, map);
                        }
                    }
                    obstacles.Add(Rectangle.Inflate(map, 18, 18));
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
