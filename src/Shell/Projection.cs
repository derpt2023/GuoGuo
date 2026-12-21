using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GuoGuo
{
    internal sealed partial class Launcher
    {
        Navigator navigator = new Navigator();
        readonly FrameReader reader = new FrameReader();
        readonly Danmaku chat = new Danmaku();
        readonly Timer anim = new Timer { Interval = 95 };
        DateTime previewUntil, bannerUntil, lastGameCheck;
        bool running;
        string banner = "", frameProblem = "";
        IndicatorSample previewSample;
        readonly Danmaku previewChat = new Danmaku();
        Rectangle game;
        bool Previewing { get { return previewUntil > DateTime.UtcNow; } }

        void Preview(IndicatorSample sample)
        {
            previewUntil = DateTime.UtcNow.AddSeconds(8);
            previewSample = sample;
            // Active lines stop moving while the sample owns the overlay.
            // Drop them now so they cannot resume eight seconds out of sync.
            chat.Clear();
            previewChat.Clear();
            if (sample == IndicatorSample.Overview)
            {
                previewChat.Enqueue("前方有宝箱");
                previewChat.Enqueue("沿着河边往北走");
                previewChat.Enqueue("从左边绕过去");
                Notice("投影预览 · 8 秒后自动关闭");
            }
            if (sample == IndicatorSample.Nearby)
                Notice(P.nearBadgeOpacity == 0 ? "近距离不透明度为 0%，徽章已隐藏" : "近距离预览 · 8 秒后自动关闭");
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
            if ((now - lastClean).TotalSeconds >= 2) CleanFrames();
            if (faded != (P.fade && cues.Combat)) ApplyPlayer();
            UpdateHistory(now);
            string vision = String.IsNullOrEmpty(frameProblem) ? navigator.Status : frameProblem;
            if (P.radar && mapProblem != "") vision += " · " + mapProblem;
            if (P.cacheSeconds > 0 && cacheProblem != "") vision += " · " + cacheProblem;
            TraceStatus(vision);
            string caption = P.ocr ? reader.Status : "画面识别已关闭";
            if (cues.Due.HasValue)
                caption = Math.Max(0, (cues.Due.Value-now).TotalSeconds).ToString("0.0") + " 秒后暂停";
            Send(new { type="live", game=running, seconds=current==null?0:current.seconds,
                vision=game.IsEmpty ? "等待游戏切到前台 · " + vision : vision,
                talk="自动对话 · " + DialogStatus,
                caption=caption + " · " + (subtitle == "" ? "等待字幕" : subtitle) });
        }

        [DllImport("dwmapi.dll")] static extern int DwmFlush();

        // Wait off the UI thread, with only one frame in flight. On very fast
        // displays skip whole refreshes rather than racing the compositor.
        static void WaitForFrame(long start)
        {
            for (int i = 0; i < 3; i++)
            {
                if (DwmFlush() != 0) break;
                if (Stopwatch.GetTimestamp() - start >= Stopwatch.Frequency / 180) return;
            }
            // Some remote desktops have no compositor clock.
            System.Threading.Thread.Sleep(15);
        }

        async void Render(object sender, EventArgs e)
        {
            if (closing || !anim.Enabled) return;
            long start = Stopwatch.GetTimestamp();
            if (!RenderFrame(0)) return;
            anim.Stop();
            try
            {
                do
                {
                    await Task.Run(() => WaitForFrame(start));
                    if (closing) return;
                    long next = Stopwatch.GetTimestamp();
                    // Don't jump across the screen after a long UI stall.
                    double elapsed = Math.Min(.04, (next - start) / (double)Stopwatch.Frequency);
                    start = next;
                    if (!RenderFrame(elapsed)) break;
                } while (!closing);
            }
            finally { if (!closing) anim.Start(); }
        }

        bool RenderFrame(double elapsed)
        {
            var now = DateTime.UtcNow;
            bool demo = Previewing;
            if (!demo && previewChat.Busy) previewChat.Clear();
            Rectangle bounds = demo && game.IsEmpty ? Screen.FromControl(this).WorkingArea : game;
            bool toast = bannerUntil > now;
            var sample = demo ? previewSample : IndicatorSample.None;
            var comments = demo ? previewChat : chat;
            bool chatting = comments.Busy && (P.danmaku || demo);
            bool talking = DialogRunning;
            if (bounds.IsEmpty || ((!navigator.Active || (!P.direction && !P.radar)) && !chatting && !demo && !toast && !talking))
            {
                if (overlay.Visible) overlay.Clear();
                if (!demo && bounds.IsEmpty) chat.ExpireHidden();
                return false;
            }
            if (!demo && GameWindow.ForegroundBounds() != bounds) { overlay.Clear(); chat.ExpireHidden(); return false; }
            var screen = new Rectangle(Point.Empty, bounds.Size);
            var map = Frames.Locate(bounds.Size, P.gameMap);
            // Most of the time only the compass needs a surface. Avoid updating a
            // full-screen bitmap every frame while playing on a high-DPI display.
            var area = screen;
            if (!demo && !P.radar)
            {
                if (chatting)
                {
                    area = Rectangle.Inflate(Danmaku.Band(screen, P), 0, 18);
                    if (P.direction && navigator.Active) area = Rectangle.Union(area, Rectangle.Inflate(map, 52, 52));
                    if (toast || talking) area = Rectangle.Union(area, new Rectangle(0, 0, screen.Width, 80));
                    area.Intersect(screen);
                }
                else if (!toast && !talking) area = Rectangle.Intersect(screen, Rectangle.Inflate(map, 52, 52));
            }
            var target = area;
            target.Offset(bounds.Location);
            try
            {
                overlay.Present(target, g =>
                {
                    g.TranslateTransform(-area.X, -area.Y);
                    var window = Rectangle.Empty;
                    if (player != null && player.Visible && player.WindowState != FormWindowState.Minimized)
                    {
                        window = player.Bounds;
                        window.Offset(-bounds.X,-bounds.Y);
                    }
                    // Paint the scrolling layer first. Our own indicators
                    // naturally cover only their actual pixels, not a box.
                    if (chatting) comments.Draw(g, screen, P, map, window, elapsed);
                    if (P.direction || P.radar || demo)
                    {
                        navigator.Draw(g, screen, map, P, window, sample);
                        if (sample == IndicatorSample.Overview)
                        {
                            using (var pen = new Pen(Color.FromArgb(195, 1, 160, 130), 3))
                                g.DrawEllipse(pen, map);
                        }
                    }
                    if (toast || talking)
                    {
                        using (var font = new Font("Microsoft YaHei UI", 16, FontStyle.Bold, GraphicsUnit.Pixel))
                        using (var bg = new SolidBrush(Color.FromArgb(210, 20, 52, 58)))
                        {
                            string title = toast ? banner : "自动对话 · " + DialogStatus;
                            int w = (int)g.MeasureString(title,font).Width + 32;
                            var box = new Rectangle((bounds.Width - w)/2, 30, w, 41);
                            g.FillRectangle(bg, box);
                            g.DrawString(title, font, Brushes.White, box.X+16, box.Y+9);
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                overlay.Clear();
                comments.Clear();
                frameProblem = "投影失败 · " + ex.Message;
                return false;
            }
            // Frozen lines still need fresh clipping as the player or HUD moves.
            return chatting && !comments.Paused;
        }
    }
}
