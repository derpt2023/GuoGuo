using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace GuoGuo
{
    internal sealed partial class Launcher : Form
    {
        const string Host = "guoguo.local";
        const string Home = "https://guoguo.local/index.html";
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int length);

        readonly Store store;
        Library Data { get { return store.Data; } }
        Preferences P { get { return Data.prefs; } }
        readonly WebView2 browser = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(245,248,249) };
        readonly Timer updates = new Timer { Interval = 500 };
        readonly bool testing;
        internal bool Ready { get; private set; }
        internal WebView2 View { get { return browser; } }
        internal string Error { get; private set; }
        bool closing;
        double dpi;
        Hotkeys hotkeys;
        readonly AutoDialog dialog = new AutoDialog();
        readonly Overlay overlay = new Overlay();

        public Launcher(Store state, bool test = false)
        {
            store = state; testing = test;
            Text = "锅锅 · 跑图助手";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.FromArgb(231,237,238);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            var area = Screen.PrimaryScreen.WorkingArea;
            using (Graphics g = CreateGraphics()) dpi = g.DpiX / 96.0;
            double scale = Math.Min(dpi, Math.Min((area.Width - 20) / 944d, (area.Height - 20) / 640d));
            MinimumSize = new Size((int)(944 * scale), (int)(640 * scale));
            ClientSize = new Size(Math.Min(area.Width - 20, (int)(1120 * dpi)), Math.Min(area.Height - 20, (int)(752 * dpi)));
            Padding = new Padding(2);
            Controls.Add(browser);
            Resize += delegate { Fit(); };
            Shown += async delegate { await Start(); };
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x84 && WindowState == FormWindowState.Normal)
            {
                var p = PointToClient(Cursor.Position);
                bool l = p.X < 3, r = p.X >= Width-3, t = p.Y < 3, b = p.Y >= Height-3;
                if (l || r || t || b) m.Result = (IntPtr)(t ? (l?13:r?14:12) : b ? (l?16:r?17:15) : l?10:11);
            }
        }

        void Fit()
        {
            if (browser.CoreWebView2 == null || WindowState == FormWindowState.Minimized) return;
            browser.ZoomFactor = Math.Min(1, Math.Min(browser.Width / (941 * dpi), browser.Height / (636 * dpi)));
        }

        async Task Start()
        {
            try
            {
                int round = 2;
                DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
                string ui = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "UI");
                if (!File.Exists(Path.Combine(ui, "index.html"))) throw new FileNotFoundException("请完整解压运行，缺少 UI 文件夹。");
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(store.Root, "Launcher"));
                if (closing) return;
                await browser.EnsureCoreWebView2Async(env);
                if (closing) return;
                var core = browser.CoreWebView2;
                core.SetVirtualHostNameToFolderMapping(Host, ui, CoreWebView2HostResourceAccessKind.Deny);
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                core.Settings.IsZoomControlEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.NavigationStarting += (s,e) => { e.Cancel = e.Uri != Home; };
                core.NewWindowRequested += (s,e) => { e.Handled = true; };
                core.WebMessageReceived += (s,e) =>
                {
                    if (e.Source == Home && !closing) HandleMessage(e.WebMessageAsJson);
                };
                Fit();
                StartTrace();
                if (!testing) hotkeys = new Hotkeys(Shortcut, () => player != null);
                SetupTracking();
                LoadAvatar();
                Configure();
                updates.Tick += UpdateState;
                updates.Start();
                cueTimer.Tick += CheckPause;
                anim.Tick += Render;
                anim.Start();
                core.Navigate(Home);
            }
            catch (Exception ex)
            {
                Error = ex.Message;
                if (!closing && !testing) MessageBox.Show(this, Error, "无法加载启动器");
                Close();
            }
        }

        void Send(object obj)
        {
            if (!closing && Ready && browser.CoreWebView2 != null)
                browser.CoreWebView2.PostWebMessageAsJson(Store.Json.Serialize(obj));
        }

        void State(bool clear = false)
        {
            Send(new { type="state", prefs=P, defaultPauseKeywords=Preferences.DefaultPauseKeywords,
                items=Data.items, root=store.Root, clear=clear, hasAvatar=Data.avatar!=null, gamePath=Data.gamePath, mapPath=atlasPath,
                maps = MapState(), update=UpdateStateInfo(),
                gameKeys=gameKeys != null && gameKeys.Ready, gameDialog=RemoteDialog,
                playing=current == null ? "" : current.source });
        }

        void Notice(string text)
        {
            if (String.IsNullOrWhiteSpace(text) || closing) return;
            Send(new { type="toast", text=text });
            banner = text.Length > 45 ? text.Substring(0,45) + "…" : text;
            bannerUntil = DateTime.UtcNow.AddSeconds(2.3);
        }

        void Save()
        {
            try { store.Save(); progressDirty = false; }
            catch (Exception e) { Notice("存储失败，请检查目录权限和空间。" + e.Message); }
        }

        void Configure()
        {
            if (hotkeys != null) hotkeys.Configure(P.keys, P.dialog);
            if (gameKeys != null && gameKeys.Bindings != hotkeys.GameBindings) StopGameKeys();
            if (gameKeys != null) gameKeys.ConfigureDialog(P.dialog, P.selectOptions);
            if (!P.dialog && dialog.Enabled) dialog.Enabled = false;
            dialog.SelectOptions = P.selectOptions;
            if (!P.danmaku) chat.Clear();
            cues.Configure(P);
            if (!cues.Due.HasValue) cueTimer.Stop();
            if (!P.autoPause) cues.Resume(DateTime.UtcNow);
            if (!P.radar) atlas = null;
            CleanFrames();
            ApplyPlayer();
        }

        void Change(Preferences next)
        {
            next.Validate();
            Data.prefs = next;
            Configure();
            Save(); State();
        }

        void ToggleMax()
        {
            MaximizedBounds = Screen.FromControl(this).WorkingArea;
            WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (preparingUpdate) { e.Cancel=true; return; }
            base.OnFormClosing(e);
            if (e.Cancel || closing) return;
            closing = true;
            if (updateRequest != null) updateRequest.Cancel();
            if (mapTransfer != null) mapTransfer.Cancel();
            updates.Dispose(); anim.Dispose(); samples.Dispose();
            StopGameKeys();
            if (hotkeys != null) hotkeys.Dispose();
            StopTrace();
            dialog.Dispose();
            if (player != null) player.Close();
            cueTimer.Dispose();
            chat.Dispose();
            previewChat.Dispose();
            navigator.Dispose();
            overlay.Dispose();
            try { store.Save(); }
            catch (Exception ex) { if (!testing) MessageBox.Show(ex.Message, "未能保存锅锅配置"); }
        }
    }
}
