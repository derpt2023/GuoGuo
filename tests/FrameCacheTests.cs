using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace GuoGuo
{
    internal static class FrameCacheTests
    {
        static void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FrameCache: " + name);
        }

        public static void Run()
        {
            string root = Path.Combine(Path.GetTempPath(), "GuoGuo-frames-" + Guid.NewGuid().ToString("N"));
            string folder = Path.Combine(root, "RadarFrames");
            var cache = new FrameCache(root);
            try
            {
                using (var game = new Bitmap(55, 55))
                using (var guide = new Bitmap(92, 92))
                {
                    cache.Clean(0);
                    cache.Save(game, guide, 0);
                    cache.Save(game, null, 10);
                    Check(!Directory.Exists(folder), "disabled or incomplete capture");

                    cache.Save(game, guide, 30);
                    var files = Directory.GetFiles(folder);
                    Check(files.Length == 2, "pair");
                    foreach (string path in files)
                    {
                        using (var jpeg = Image.FromFile(path))
                        {
                            Check(jpeg.RawFormat.Guid == ImageFormat.Jpeg.Guid, "JPEG");
                            Check(jpeg.Size == (path.EndsWith("-game.jpg") ? game.Size : guide.Size), "map size");
                        }
                        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-2));
                    }
                    cache.Save(game, guide, 30);
                    Check(!files.Any(File.Exists) && Directory.GetFiles(folder).Length == 2, "UTC expiration");

                    cache.Clean(0);
                    var invalid = new Bitmap(2, 2);
                    invalid.Dispose();
                    bool failed = false;
                    try { cache.Save(game, invalid, 60); }
                    catch (ArgumentException) { failed = true; }
                    catch (System.Runtime.InteropServices.ExternalException) { failed = true; }
                    Check(failed && Directory.GetFiles(folder).Length == 0, "failed second write rolls back first");

                    var other = new FrameCache(root);
                    Parallel.For(0, 12, i => {
                        var writer = i % 2 == 0 ? cache : other;
                        writer.Save(game, guide, 600);
                        writer.Clean(600);
                    });
                    Check(Directory.GetFiles(folder).Length == 24, "concurrent writers");
                    for (int i = 0; i < FrameCache.MaxPairs; i++) cache.Save(game, guide, 600);
                    files = Directory.GetFiles(folder);
                    Check(files.Length == FrameCache.MaxPairs * 2, "count limit");
                    foreach (var path in files.Where(x => x.EndsWith("-game.jpg")))
                        Check(File.Exists(path.Replace("-game.jpg", "-guide.jpg")), "no orphan");
                    cache.Clean(0);
                    cache.Save(game, guide, 600);
                    using (var file = File.OpenWrite(Directory.GetFiles(folder)[0]))
                        file.SetLength(FrameCache.MaxBytes + 1);
                    cache.Clean(600);
                    Check(Directory.GetFiles(folder).Length == 0, "size limit");

                    cache.Save(game, guide, 60);
                    string replacement = Directory.GetFiles(folder)[0];
                    game.Save(replacement, ImageFormat.Jpeg);
                    string personal = Path.Combine(folder, "gg-radar-test-game.jpg");
                    string nested = Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "照片")).FullName,
                        Path.GetFileName(Directory.GetFiles(folder).Single(f => f != replacement)));
                    File.Copy(Directory.GetFiles(folder).Single(f => f != replacement), nested);
                    File.WriteAllText(personal, "keep");
                    cache.Save(game, guide, 0);
                    cache.Clean(0);
                    Check(Directory.GetFiles(folder).Length == 2 && File.Exists(replacement) &&
                        File.ReadAllText(personal) == "keep" && File.Exists(nested), "leave unrelated files alone");
                }
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
    }
}
