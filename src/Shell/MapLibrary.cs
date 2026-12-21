using System;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GuoGuo
{
    internal sealed partial class Launcher
    {
        CancellationTokenSource mapTransfer;
        int mapPercent;
        string mapMessage = "";

        string MapFolder
        {
            get { return String.IsNullOrWhiteSpace(Data.mapFolder) ? Path.Combine(store.Root, "Maps") : Data.mapFolder; }
        }

        object MapState()
        {
            return new {
                folder = MapFolder, version = MapCatalog.Version,
                installed = MapCatalog.Installed(MapFolder) != null,
                busy = mapTransfer != null, percent = mapPercent, message = mapMessage
            };
        }

        string DiscoverAtlas(string configured)
        {
            // Manual choices take precedence, then GuoGuo's verified pack,
            // then existing BetterGI installs. Discovery itself is offline.
            if (!String.IsNullOrEmpty(configured) && File.Exists(configured)) return configured;
            return MapCatalog.Installed(MapFolder) ?? (testing ? "" : TeyvatAtlas.Discover(null));
        }

        void ActivateAtlas(string path)
        {
            Data.mapPath = path;
            atlasPath = DiscoverAtlas(path);
            atlas = null;
            pending = null;
            retryAtlas = DateTime.MinValue;
            mapProblem = "";
            // Coordinates from the previous atlas cannot seed this one.
            navigator.Dispose();
            navigator = new Navigator();
            LoadAvatar();
            Save();
        }

        void ChooseAtlas(bool automatic)
        {
            if (mapTransfer != null) return;
            string path = null;
            if (!automatic)
            {
                using (var picker = new OpenFileDialog { Title = "选择提瓦特 256 全图",
                    Filter = "BetterGI 提瓦特地图|Teyvat_0_256.png|PNG 地图|*.png" })
                {
                    if (picker.ShowDialog(this) != DialogResult.OK) return;
                    path = picker.FileName;
                    using (var bitmap = new Bitmap(path))
                        TeyvatAtlas.CheckSize(bitmap.Width,bitmap.Height);
                }
            }
            if (automatic && String.IsNullOrEmpty(DiscoverAtlas(null)))
            {
                Notice("未检测到地图，可直接下载或选择本地全图");
                return;
            }
            mapMessage = "";
            ActivateAtlas(path);
            State();
        }

        void ChooseMapFolder()
        {
            if (mapTransfer != null) return;
            using (var picker = new FolderBrowserDialog {
                Description = "选择地图下载位置。锅锅会在此处建立独立的版本目录，保留旧地图。",
                SelectedPath = Directory.Exists(MapFolder) ? MapFolder : store.Root })
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                Data.mapFolder = picker.SelectedPath;
                mapMessage = "";
                Save(); State();
            }
        }

        async Task ImportAtlas()
        {
            if (mapTransfer != null) return;
            using (var picker = new OpenFileDialog {
                Title = "选择 BetterGI.Assets.Map " + MapCatalog.Version,
                Filter = "BetterGI 地图资源包|*.nupkg" })
            {
                if (picker.ShowDialog(this) == DialogResult.OK) await InstallAtlas(picker.FileName);
            }
        }

        async Task InstallAtlas(string package)
        {
            if (mapTransfer != null || closing) return;
            string folder = MapFolder;
            var transfer = mapTransfer = new CancellationTokenSource();
            mapPercent = 0;
            mapMessage = package == null ? "正在获取并校验地图" : "正在导入并校验地图";
            State();
            var progress = new Progress<int>(value => {
                if (closing || mapTransfer != transfer) return;
                mapPercent = value;
                Send(new { type="mapProgress", value });
            });
            try
            {
                string path = await Task.Run(() => MapInstaller.Install(folder, package, progress, transfer.Token));
                if (closing || transfer.IsCancellationRequested) return;
                ActivateAtlas(path);
                mapMessage = "地图已就绪，可离线定位";
            }
            catch (OperationCanceledException)
            {
                mapMessage = transfer.IsCancellationRequested ? "已取消，重试时继续校验已保存的文件" : "连接超时，请重试或导入离线包";
            }
            catch (HttpRequestException)
            {
                mapMessage = "无法连接地图源，请重试或导入离线包";
            }
            catch (Exception ex) { mapMessage = "地图未切换 · " + ex.Message; }
            finally
            {
                mapTransfer = null;
                transfer.Dispose();
                if (!closing) State();
            }
        }
    }
}
