using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace GuoGuo
{
    internal sealed partial class Launcher
    {
        static bool GameRunning()
        {
            foreach (var name in new[] { "YuanShen", "GenshinImpact", "StarRail" })
            {
                Process[] processes = Process.GetProcessesByName(name);
                foreach (var p in processes) p.Dispose();
                if (processes.Length > 0) return true;
            }
            return false;
        }

        static bool GameExecutable(string path)
        {
            return File.Exists(path) && (String.Equals(Path.GetFileName(path), "YuanShen.exe", StringComparison.OrdinalIgnoreCase)
                || String.Equals(Path.GetFileName(path), "GenshinImpact.exe", StringComparison.OrdinalIgnoreCase));
        }

        void StartGame()
        {
            if (GameRunning()) { Notice("已检测到游戏，请切换到游戏窗口"); return; }
            string path = Data.gamePath;
            if (!GameExecutable(path)) { Notice("请先在偏好设置中选择原神程序"); return; }
            if (testing) return;
            using (var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute=true, WorkingDirectory=Path.GetDirectoryName(path) }))
                Notice("已请求启动原神");
        }

        void PickGame()
        {
            using (var picker = new OpenFileDialog { Title="选择原神游戏程序", Filter="原神|YuanShen.exe;GenshinImpact.exe" })
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                if (!GameExecutable(picker.FileName)) { Notice("请选择 YuanShen.exe 或 GenshinImpact.exe"); return; }
                Data.gamePath = picker.FileName;
                Save(); State();
            }
        }

        void LoadAvatar()
        {
            if (Data.avatar == null) { navigator.SetAvatar(null); return; }
            try
            {
                using (var buffer = new MemoryStream(Convert.FromBase64String(Data.avatar)))
                using (var avatar = new Bitmap(buffer)) navigator.SetAvatar(avatar);
            }
            catch (Exception) { Data.avatar = null; navigator.SetAvatar(null); }
        }

        void PickAvatar()
        {
            using (var picker = new OpenFileDialog { Filter="头像图片|*.jpg;*.png;*.jpeg;*.bmp" })
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                if (new FileInfo(picker.FileName).Length > 10*1024*1024) { Notice("请选择 10 MB 以内的头像"); return; }
                using (var original = Image.FromFile(picker.FileName))
                using (var square = new Bitmap(96,96))
                using (var buffer = new MemoryStream())
                {
                    int d = Math.Min(original.Width, original.Height);
                    using (var g = Graphics.FromImage(square))
                    {
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(original, new Rectangle(0,0,96,96),
                            new Rectangle((original.Width-d)/2,(original.Height-d)/2,d,d), GraphicsUnit.Pixel);
                    }
                    square.Save(buffer, ImageFormat.Png);
                    Data.avatar = Convert.ToBase64String(buffer.ToArray());
                    navigator.SetAvatar(square);
                }
                Save(); State(); Notice("已更新雷达头像");
            }
        }
    }
}
