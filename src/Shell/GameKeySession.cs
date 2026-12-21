using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Timer = System.Windows.Forms.Timer;

namespace GuoGuo
{
    // Only the keyboard listener needs to match an elevated game's privileges.
    // Only two fixed notifications can reach the launcher. The browser and
    // all file access remain at the launcher's original integrity level.
    internal sealed class GameKeySession : IDisposable
    {
        readonly Timer timer = new Timer { Interval = 25 };
        readonly EventWaitHandle active, stop, ready, toggle, immersive;
        readonly Func<bool> hasPlayer;
        readonly Action<string> shortcut;
        readonly Action<bool> changed;
        readonly string prefix = @"Local\GuoGuo-" + Guid.NewGuid().ToString("N") + "-";
        readonly Stopwatch startup = new Stopwatch();
        Process child;
        bool enabled, disposed;
        internal bool Ready { get; private set; }
        internal bool HandlesImmersive { get; private set; }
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
            timer.Tick += Tick;
        }

        EventWaitHandle NewEvent(string name, EventResetMode mode = EventResetMode.ManualReset)
        {
            return new EventWaitHandle(false, mode, prefix + name);
        }

        internal void Start(string bindings)
        {
            if (String.IsNullOrEmpty(bindings)) throw new InvalidOperationException("请先为播放或沉浸穿透设置键盘快捷键");
            Bindings = bindings;
            var folder = AppDomain.CurrentDomain.BaseDirectory;
            var exe = Path.Combine(folder, "GuoGuo.Keys.exe");
            if (!File.Exists(exe)) throw new FileNotFoundException("缺少 GuoGuo.Keys.exe，请完整解压锅锅");
            // Read metadata without loading privileged receiver code. Older
            // receivers understand only the first group; keep immersive local.
            HandlesImmersive = System.Reflection.AssemblyName.GetAssemblyName(exe).Version.Major >= 2;
            if (!HandlesImmersive)
            {
                bindings = bindings.Split(':')[0];
                if (bindings.Length == 0)
                    throw new InvalidOperationException("该热键组件仅支持播放，请使用随锅锅提供的 GuoGuo.Keys.exe");
            }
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
            bool play = toggle.WaitOne(0), mode = immersive.WaitOne(0);
            if (!enabled || (!play && !mode) || GameWindow.ForegroundBounds().IsEmpty) return;
            if (play) shortcut("toggle");
            if (mode && !disposed) shortcut("immersive");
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
            if (hotkeys != null) hotkeys.ExternalPlayback = hotkeys.ExternalImmersive = false;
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
                        hotkeys.ExternalPlayback = true;
                        hotkeys.ExternalImmersive = gameKeys.HandlesImmersive;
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
