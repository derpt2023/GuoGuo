using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Timer = System.Windows.Forms.Timer;

namespace GuoGuo
{
    // Only the keyboard listener needs to match an elevated game's privileges.
    // Only three fixed notifications can reach the launcher. The browser and
    // all file access remain at the launcher's original integrity level.
    internal sealed class GameKeySession : IDisposable
    {
        readonly Timer timer = new Timer { Interval = 25 };
        readonly EventWaitHandle active, stop, ready, toggle, immersive, chatToggle;
        readonly Func<bool> hasPlayer;
        readonly Action<string> shortcut;
        readonly Action<bool> changed;
        readonly string prefix = @"Local\GuoGuo-" + Guid.NewGuid().ToString("N") + "-";
        readonly Stopwatch startup = new Stopwatch();
        Process child;
        bool enabled, disposed;
        internal bool Ready { get; private set; }
        internal int ReceiverVersion { get; private set; }
        internal string Bindings { get; private set; }

        internal GameKeySession(Func<bool> hasPlayer, Action<string> shortcut, Action<bool> changed)
        {
            this.hasPlayer = hasPlayer;
            this.shortcut = shortcut;
            this.changed = changed;
            active = NewEvent("active");
            stop = NewEvent("stop");
            ready = NewEvent("ready");
            toggle = NewEvent("toggle", EventResetMode.AutoReset);
            immersive = NewEvent("immersive", EventResetMode.AutoReset);
            chatToggle = NewEvent("chatToggle", EventResetMode.AutoReset);
            timer.Tick += Tick;
        }

        EventWaitHandle NewEvent(string name, EventResetMode mode = EventResetMode.ManualReset)
        {
            return new EventWaitHandle(false, mode, prefix + name);
        }

        internal void Start(string bindings)
        {
            if (String.IsNullOrEmpty(bindings)) throw new InvalidOperationException("请先为播放、沉浸或小窗弹幕设置键盘快捷键");
            Bindings = bindings;
            var folder = AppDomain.CurrentDomain.BaseDirectory;
            var exe = Path.Combine(folder, "GuoGuo.Keys.exe");
            if (!File.Exists(exe)) throw new FileNotFoundException("缺少 GuoGuo.Keys.exe，请完整解压锅锅");
            // Original receivers used version zero and supported only playback.
            ReceiverVersion = Math.Max(1, System.Reflection.AssemblyName.GetAssemblyName(exe).Version.Major);
            bindings = MediaBindings.ForVersion(bindings,ReceiverVersion);
            if (bindings.Length == 0)
                throw new InvalidOperationException("该组件不支持当前绑定，请使用随锅锅提供的 GuoGuo.Keys.exe");
            using (var parent = Process.GetCurrentProcess())
            {
                var args = parent.Id + " " + prefix.Substring(prefix.Length - 33, 32) + " " + bindings;
                child = Process.Start(new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = true, Verb = "runas", WorkingDirectory = folder
                });
            }
            if (child == null) throw new InvalidOperationException("游戏热键组件未启动");
            startup.Start();
            timer.Start();
        }

        void Tick(object sender, EventArgs args)
        {
            if (!Ready && ready.WaitOne(0)) { Ready = true; changed(true); }
            if (disposed) return;
            if ((!Ready && startup.ElapsedMilliseconds > 10000) || child.HasExited)
            {
                Dispose();
                changed(false);
                return;
            }
            bool needed = Ready && hasPlayer();
            if (enabled != needed)
            {
                enabled = needed;
                if (enabled) active.Set();
                else active.Reset();
            }
            bool play = toggle.WaitOne(0), mode = immersive.WaitOne(0), chat = chatToggle.WaitOne(0);
            if (!enabled || (!play && !mode && !chat) || GameWindow.ForegroundBounds().IsEmpty) return;
            if (play) shortcut("toggle");
            if (mode && !disposed) shortcut("immersive");
            if (chat && !disposed) shortcut("chatToggle");
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            timer.Dispose();
            stop.Set();
            stop.Dispose();
            ready.Dispose();
            toggle.Dispose();
            immersive.Dispose();
            chatToggle.Dispose();
            active.Dispose();
            if (child != null) child.Dispose();
        }
    }

    internal sealed partial class Launcher
    {
        GameKeySession gameKeys;

        void StopGameKeys()
        {
            if (gameKeys != null) gameKeys.Dispose();
            gameKeys = null;
            if (hotkeys != null) hotkeys.ReceiverVersion = 0;
        }

        void SwitchGameKeys()
        {
            if (testing || hotkeys == null) return;
            if (gameKeys != null) { StopGameKeys(); State(); return; }
            gameKeys = new GameKeySession(() => player != null && !closing,
                action => { WriteTrace(action + " game component"); Shortcut(action); },
                online =>
                {
                    if (online)
                    {
                        hotkeys.ReceiverVersion = gameKeys.ReceiverVersion;
                    }
                    else { StopGameKeys(); Notice("游戏热键组件已退出"); }
                    WriteTrace("game component ready=" + online);
                    State();
                });
            try { gameKeys.Start(hotkeys.PlaybackBindings); }
            catch (Win32Exception ex)
            {
                StopGameKeys();
                if (ex.NativeErrorCode == 1223) Notice("已取消，继续使用普通快捷键");
                else throw;
            }
            catch { StopGameKeys(); throw; }
        }
    }
}
