using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace GuoGuo
{
    // Use WebView2's regular on-disk Default profile. Both callers run on
    // the UI thread. Cookies stay with WebView2, including across restarts.
    internal static class BiliProfile
    {
        static string path;
        static Task<CoreWebView2Environment> environment;

        public static Task<CoreWebView2Environment> Open(string folder)
        {
            string full = Path.GetFullPath(folder);
            if (environment == null || environment.IsFaulted || environment.IsCanceled ||
                !String.Equals(path, full, StringComparison.OrdinalIgnoreCase))
            {
                path = full;
                environment = CoreWebView2Environment.CreateAsync(null, full);
            }
            return environment;
        }

        public static void Configure(CoreWebView2 core, bool playback)
        {
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsWebMessageEnabled = playback;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.PermissionRequested += (s, e) => e.State = playback && e.PermissionKind == CoreWebView2PermissionKind.Autoplay
                ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;
            core.LaunchingExternalUriScheme += (s, e) => e.Cancel = true;
        }
    }

    // No player script, form inspection or web-message handler on account pages.
    internal sealed class BiliLoginForm : Form
    {
        internal const string SignIn = "https://passport.bilibili.com/login?gourl=https%3A%2F%2Faccount.bilibili.com%2Faccount%2Fhome";
        readonly string profile;
        readonly WebView2 page = new WebView2 { Dock = DockStyle.Fill };
        readonly Label host = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.FromArgb(39, 78, 76), Text = "正在打开哔哩哔哩登录页…" };

        public BiliLoginForm(string profilePath)
        {
            profile = profilePath;
            Text = "登录哔哩哔哩 · 锅锅";
            BackColor = Color.White;
            Font = new Font("Microsoft YaHei UI", 9);
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(660, 490);
            var available = Screen.FromPoint(Cursor.Position).WorkingArea;
            ClientSize = new Size(Math.Min(1080, available.Width - 60), Math.Min(720, available.Height - 95));
            var bar = new Panel { Dock = DockStyle.Top, Padding = new Padding(14, 8, 14, 8), Height = 50 };
            var done = new Button { Dock = DockStyle.Right, Text = "完成并关闭", Width = 114,
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(0, 137, 113), ForeColor = Color.White };
            done.FlatAppearance.BorderSize = 0;
            done.Click += (s, e) => Close();
            bar.Controls.Add(host);
            bar.Controls.Add(done);
            Controls.Add(page);
            Controls.Add(bar);
            Shown += async delegate { await Initialize(); };
        }

        internal static bool IsOfficial(string address)
        {
            Uri uri;
            return Uri.TryCreate(address, UriKind.Absolute, out uri) &&
                uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo == "" &&
                (uri.Host == "passport.bilibili.com" || uri.Host == "account.bilibili.com" ||
                 uri.Host == "www.bilibili.com" || uri.Host == "security.bilibili.com");
        }

        async Task Initialize()
        {
            try
            {
                var env = await BiliProfile.Open(profile);
                if (IsDisposed || Disposing) return;
                await page.EnsureCoreWebView2Async(env);
                if (IsDisposed || Disposing) return;
                var core = page.CoreWebView2;
                BiliProfile.Configure(core, false);
                core.IsMuted = true;
                core.DownloadStarting += (s,e) => e.Cancel = true;
                core.NewWindowRequested += (s,e) => e.Handled = true;
                core.NavigationStarting += (s, e) =>
                {
                    if (!IsOfficial(e.Uri)) { e.Cancel = true; return; }
                    host.Text = "https://" + new Uri(e.Uri).Host + "    ·    登录后关闭此窗口即可";
                };
                core.NavigationCompleted += (s, e) =>
                {
                    if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                        host.Text = "登录页加载失败，请检查网络后重新打开";
                };
                page.ZoomFactor = Math.Min(1.0, Math.Max(.55, page.Width / 1090d));
                core.Navigate(SignIn);
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing) host.Text = "无法打开登录页 · " + ex.Message;
            }
        }
    }
}
