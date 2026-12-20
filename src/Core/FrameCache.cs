using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace GuoGuo
{
    // One capture consists of both minimaps. Keep and evict them together.
    internal sealed class FrameCache
    {
        internal const int MaxPairs = 120;
        internal const long MaxBytes = 32L * 1024 * 1024;
        static readonly object Gate = new object();
        static readonly Regex Name = new Regex(@"\Agg-radar-[0-9]{21}-[a-f0-9]{32}-(game|guide)\.jpg\z");
        readonly DirectoryInfo folder;

        public FrameCache(string dataRoot)
        {
            if (String.IsNullOrWhiteSpace(dataRoot)) throw new ArgumentException("请指定数据目录");
            folder = new DirectoryInfo(Path.Combine(Path.GetFullPath(dataRoot), "RadarFrames"));
        }

        bool Available(bool create)
        {
            folder.Refresh();
            if (!folder.Exists)
            {
                if (!create) return false;
                folder.Create();
                folder.Refresh();
            }
            if ((folder.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("雷达截图目录不能是链接");
            return true;
        }

        public void Save(Bitmap game, Bitmap guide, int seconds)
        {
            lock (Gate)
            {
                bool save = seconds > 0 && game != null && guide != null;
                if (!Available(save)) return;
                if (save)
                {
                    string id = "gg-radar-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfffffff",
                        CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N");
                    var first = Write(game, id + "-game.jpg");
                    try { Write(guide, id + "-guide.jpg"); }
                    catch { DeleteOwned(first); throw; }
                }
                Prune(seconds);
            }
        }

        public void Clean(int seconds)
        {
            lock (Gate)
            {
                if (Available(false)) Prune(seconds);
            }
        }

        void Prune(int seconds)
        {
            var cutoff = DateTime.UtcNow.AddSeconds(-Math.Max(0, seconds));
            var pairs = folder.EnumerateFiles("gg-radar-*.jpg", SearchOption.TopDirectoryOnly)
                .Where(f => Name.IsMatch(f.Name) && (f.Attributes & FileAttributes.ReparsePoint) == 0)
                .GroupBy(f => f.Name.Substring(0, f.Name.LastIndexOf('-')))
                .OrderByDescending(group => group.Max(f => f.LastWriteTimeUtc));
            int count = 0;
            long used = 0;
            foreach (var pair in pairs)
            {
                if (seconds > 0 && pair.Count() == 2 && pair.All(f => f.LastWriteTimeUtc > cutoff))
                {
                    count++;
                    used += pair.Sum(f => f.Length);
                    if (count <= MaxPairs && used <= MaxBytes) continue;
                }
                foreach (var file in pair) DeleteOwned(file);
            }
        }

        // A JPEG comment also identifies each file. A user replacing an old
        // screenshot with another image of the very same name keeps their file.
        static byte[] Comment(string name)
        {
            string text = "GuoGuo/RadarFrames/" + name;
            var bytes = new byte[text.Length + 4];
            bytes[0] = 0xff;
            bytes[1] = 0xfe;
            bytes[3] = (byte)(text.Length + 2);
            Encoding.ASCII.GetBytes(text, 0, text.Length, bytes, 4);
            return bytes;
        }

        static int CommentOffset(byte[] jpeg)
        {
            if (jpeg[0] != 0xff || jpeg[1] != 0xd8) return -1;
            // Preserve the leading JFIF APP0 segment, if present.
            return jpeg[2] == 0xff && jpeg[3] == 0xe0 ? 4 + (jpeg[4] << 8) + jpeg[5] : 2;
        }

        FileInfo Write(Bitmap image, string name)
        {
            var file = new FileInfo(Path.Combine(folder.FullName, name));
            using (var output = new MemoryStream())
            {
                image.Save(output, ImageFormat.Jpeg);
                byte[] data = output.GetBuffer(), comment = Comment(name);
                int offset = CommentOffset(data);
                // Open before the try so a filename collision can never roll back another file.
                var stream = new FileStream(file.FullName, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                try
                {
                    using (stream)
                    {
                        stream.Write(data, 0, offset);
                        stream.Write(comment, 0, comment.Length);
                        stream.Write(data, offset, (int)output.Length - offset);
                    }
                }
                catch { file.Delete(); throw; }
            }
            return file;
        }

        static void DeleteOwned(FileInfo file)
        {
            try
            {
                using (var stream = File.OpenRead(file.FullName))
                using (var reader = new BinaryReader(stream))
                {
                    if (stream.Length < 6) return;
                    int offset = CommentOffset(reader.ReadBytes(6));
                    if (offset < 2) return;
                    stream.Position = offset;
                    byte[] marker = Comment(file.Name);
                    if (!reader.ReadBytes(marker.Length).SequenceEqual(marker)) return;
                }
                file.Delete();
            }
            catch (IOException) { } // A viewer may still hold it. Retry on the next pass.
            catch (UnauthorizedAccessException) { }
        }
    }
}
