using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Timer = System.Windows.Forms.Timer;

namespace GuoGuo
{
    // The launcher owns preferences and playback. Only flags and fixed action
    // notifications cross the boundary to the optional game input component.
    internal sealed class GameKeySession : IDisposable
    {
        readonly Timer timer = new Timer { Interval = 25 };
        readonly EventWaitHandle active, stop, ready;
        EventWaitHandle allowDialog, selectOptions, cancelDialog, talking;
        readonly Dictionary<string,EventWaitHandle> signals = new Dictionary<string,EventWaitHandle>();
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
        internal bool HandlesDialog { get { return Ready && !disposed && talking != null; } }
        internal bool Talking { get { return HandlesDialog && talking.WaitOne(0); } }

        internal GameKeySession(Func<bool> hasPlayer, Action<string> shortcut, Action<bool> changed)
        {
            this.hasPlayer = hasPlayer;
            this.shortcut = shortcut;
            this.changed = changed;
            try
            {
                active = NewEvent("active");
                stop = NewEvent("stop");
                ready = NewEvent("ready");
                timer.Tick += Tick;
            }
            catch { Dispose(); throw; }
        }

        EventWaitHandle NewEvent(string name, EventResetMode mode = EventResetMode.ManualReset)
        {
            return new EventWaitHandle(false, mode, prefix + name);
        }

        internal void ConfigureDialog(bool allow, bool options)
        {
            if (!HandlesDialog) return;
            if (!allow) { allowDialog.Reset(); cancelDialog.Set(); }
            if (allow && options) selectOptions.Set(); else selectOptions.Reset();
            if (allow) allowDialog.Set();
        }

        internal void CancelDialog()
        {
            if (HandlesDialog) cancelDialog.Set();
        }

        internal void Start(string bindings)
        {
            if (String.IsNullOrEmpty(bindings)) throw new InvalidOperationException("请检查快捷键绑定");
            Bindings = bindings;
            var folder = AppDomain.CurrentDomain.BaseDirectory;
            var exe = Path.Combine(folder, "GuoGuo.Keys.exe");
            if (!File.Exists(exe)) throw new FileNotFoundException("缺少 GuoGuo.Keys.exe，请完整解压锅锅");
            // Original receivers used version zero and supported only playback.
            ReceiverVersion = Math.Max(1, System.Reflection.AssemblyName.GetAssemblyName(exe).Version.Major);
            if (ReceiverVersion >= MediaBindings.FullVersion)
            {
                allowDialog = NewEvent("allowDialog");
                selectOptions = NewEvent("selectOptions");
                cancelDialog = NewEvent("cancelDialog");
                talking = NewEvent("talking");
            }
            bindings = MediaBindings.ForVersion(bindings,ReceiverVersion);
            if (bindings.Length == 0)
                throw new InvalidOperationException("该组件不支持当前绑定，请使用随锅锅提供的 GuoGuo.Keys.exe");
            foreach (string name in MediaBindings.Names)
                if (MediaBindings.Handles(name, ReceiverVersion))
                    signals.Add(name, NewEvent(MediaBindings.EventName(name), EventResetMode.AutoReset));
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
            if (disposed) return;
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
            if (HandlesDialog && signals["stop"].WaitOne(0))
            {
                // Emergency stop has priority even during focus loss or player close.
                foreach (var signal in signals)
                    if (signal.Key != "stop") signal.Value.WaitOne(0);
                shortcut("stop");
                return;
            }
            foreach (var signal in signals)
            {
                if (signal.Key == "stop" || !signal.Value.WaitOne(0) || !Ready) continue;
                // Dialogue is already toggled in the receiver, including when
                // there is no video. The launcher only presents its status.
                if (signal.Key == "dialog")
                {
                    if (HandlesDialog) shortcut("dialog");
                    continue;
                }
                if (!enabled || !hasPlayer() || GameWindow.HotkeyTarget() == IntPtr.Zero) continue;
                shortcut(signal.Key);
                if (disposed) return;
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            timer.Dispose();
            if (stop != null) { stop.Set(); stop.Dispose(); }
            if (ready != null) ready.Dispose();
            if (allowDialog != null) allowDialog.Dispose();
            if (selectOptions != null) selectOptions.Dispose();
            if (cancelDialog != null) cancelDialog.Dispose();
            if (talking != null) talking.Dispose();
            foreach (var signal in signals.Values) signal.Dispose();
            if (active != null) active.Dispose();
            if (child != null) child.Dispose();
        }
    }

    internal sealed partial class Launcher
    {
        GameKeySession gameKeys;
        bool gameKeysRequested;
        bool RemoteDialog { get { return gameKeys != null && gameKeys.HandlesDialog; } }
        bool DialogRunning { get { return RemoteDialog ? gameKeys.Talking : dialog.Enabled; } }
        string DialogStatus { get { return RemoteDialog ? (gameKeys.Talking ? "运行中" : "已关闭") : dialog.Status; } }

        void StopGameKeys()
        {
            if (gameKeys != null) gameKeys.Dispose();
            gameKeys = null;
            if (hotkeys != null) hotkeys.ReceiverVersion = 0;
        }

        void SwitchGameKeys(bool startup = false)
        {
            if (testing || closing || preparingUpdate || hotkeys == null) return;
            // A manual attempt (even if cancelled) supersedes a queued startup request.
            if (startup && (gameKeysRequested || !P.autoGameKeys)) return;
            gameKeysRequested = true;
            if (gameKeys != null)
            {
                if (gameKeys.Ready) { StopGameKeys(); State(); }
                return;
            }
            try { StartGameKeys(); }
            catch (Exception ex)
            {
                StopGameKeys();
                var win32 = ex as Win32Exception;
                Notice(win32 != null && win32.NativeErrorCode == 1223
                    ? "已取消，继续使用普通快捷键" : "游戏热键组件未启动 · " + ex.Message);
            }
        }

        void StartGameKeys()
        {
            gameKeys = new GameKeySession(() => player != null && !closing,
                action =>
                {
                    WriteTrace(action + " game component");
                    if (action == "dialog") Notice(DialogRunning ? "自动对话已开启" : "自动对话已关闭");
                    else Shortcut(action);
                },
                online =>
                {
                    if (online)
                    {
                        if (gameKeys.HandlesDialog)
                        {
                            dialog.Enabled = false;
                            gameKeys.ConfigureDialog(P.dialog, P.selectOptions);
                        }
                        else Notice("旧版组件仅接收部分播放器按键，请更新 GuoGuo.Keys.exe");
                        hotkeys.ReceiverVersion = gameKeys.ReceiverVersion;
                    }
                    else { StopGameKeys(); Notice("游戏热键组件已退出"); }
                    WriteTrace("game component ready=" + online);
                    State();
                });
            gameKeys.Start(hotkeys.GameBindings);
        }
    }
}
