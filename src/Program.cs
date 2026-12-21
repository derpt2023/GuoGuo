using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

[assembly: AssemblyTitle("锅锅")]
[assembly: AssemblyProduct("GuoGuo")]
[assembly: AssemblyDescription("视频跑图助手")]
[assembly: AssemblyVersion("0.2.1.0")]
[assembly: AssemblyFileVersion("0.2.1.0")]

namespace GuoGuo
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool first;
            using (var mutex = new Mutex(true, @"Local\GuoGuo.Launcher", out first))
            {
                if (!first) { MessageBox.Show("锅锅已经在运行，请从任务栏打开。", "锅锅"); return; }
                try
                {
                    CoreWebView2Environment.GetAvailableBrowserVersionString();
                    string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GuoGuo");
                    using (var app = new Launcher(new Store(path))) Application.Run(app);
                }
                catch (WebView2RuntimeNotFoundException)
                {
                    if (MessageBox.Show("锅锅需要 Microsoft Edge WebView2 运行时。是否打开微软官方下载页？",
                        "锅锅", MessageBoxButtons.YesNo) == DialogResult.Yes)
                        System.Diagnostics.Process.Start("https://developer.microsoft.com/microsoft-edge/webview2/");
                }
                catch (Exception e) { MessageBox.Show(e.Message, "锅锅启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }
}
