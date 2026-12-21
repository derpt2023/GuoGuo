using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GuoGuo
{
    internal static class MapInstaller
    {
        public static async Task<string> Install(string parent, string package, IProgress<int> progress, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            string folder = MapCatalog.Folder(parent);
            Directory.CreateDirectory(folder);
            if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("请选择普通地图目录");
            string owner = Path.Combine(folder, ".guoguo-map");
            if (!File.Exists(owner))
            {
                if (Directory.EnumerateFileSystemEntries(folder).Any())
                    throw new IOException("此目录已有其他地图，请更改下载位置");
                Mark(owner);
            }

            // Commit one verified file at a time. A cancelled transfer resumes by
            // checking the files on disk, never by trusting a saved byte counter.
            long completed = 0;
            int percent = -1;
            Action<MapAsset> advance = item => {
                completed += item.Size;
                int value = (int)(completed * 100 / MapCatalog.Total);
                if (value != percent && progress != null) progress.Report(value);
                percent = value;
            };
            var missing = new List<MapAsset>();
            foreach (var item in MapCatalog.Files)
            {
                token.ThrowIfCancellationRequested();
                if (item.ValidFile(folder)) advance(item);
                else missing.Add(item);
            }

            if (missing.Count > 0)
            {
                using (var source = new MapSource(package,token))
                    await source.Fetch(missing,(item,bytes) => {
                        token.ThrowIfCancellationRequested();
                        WriteVerified(Path.Combine(folder,item.Name),bytes);
                        advance(item);
                    }).ConfigureAwait(false);
            }
            token.ThrowIfCancellationRequested();
            string path = Path.Combine(folder,TeyvatAtlas.FileName);
            using (var image = new Bitmap(path)) TeyvatAtlas.CheckSize(image.Width,image.Height);
            Mark(Path.Combine(folder, ".guoguo-complete"));
            return path;
        }

        static void Mark(string path)
        {
            if (File.Exists(path)) return;
            using (File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)) { }
        }

        static void WriteVerified(string path, byte[] data)
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".part";
            try
            {
                using (var file = File.Open(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    file.Write(data,0,data.Length);
                if (File.Exists(path))
                {
                    if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("无法修复链接文件");
                    File.Replace(temporary,path,null);
                }
                else File.Move(temporary,path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
