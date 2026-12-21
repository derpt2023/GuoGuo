using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
using Bitmap = System.Drawing.Bitmap;
using Rectangle = System.Drawing.Rectangle;
using Size = System.Drawing.Size;

namespace GuoGuo
{
    internal static class Frames
    {
        public static Rectangle Locate(Size size, MapRegion region)
        {
            int d = Math.Max(1, Math.Min(size.Width, (int)Math.Round(region.size * size.Height / 100)));
            bool preset = region.DefaultLayout || (region.x == 10.83 && region.y == 12.59 && region.size == 16.48);
            double span = preset ? size.Height*16d/9 : size.Width;
            return new Rectangle(
                Math.Max(0, Math.Min(size.Width - d, (int)Math.Round(span * region.x / 100) - d / 2)),
                Math.Max(0, Math.Min(size.Height - d, (int)Math.Round(size.Height * region.y / 100) - d / 2)), d, d);
        }

        public static Bitmap GuideMap(Bitmap frame, MapRegion region, out MapFrame guide)
        {
            var box = Locate(frame.Size,region);
            var crop = frame.Clone(box,PixelFormat.Format32bppArgb);
            guide = MapFrame.Read(crop);
            if (guide != null && guide.Arrow >= 0)
                return GuideLocator.Center(frame, box, crop, ref guide);
            // Calibration is a hint. An edited guide can move the compass, even
            // within one episode. Do not persist the inferred box as a preference.
            if (!region.DefaultLayout)
            {
                MapFrame detected;
                var corrected = GuideLocator.Find(frame, out detected);
                if (corrected == null) return crop;
                crop.Dispose();
                guide = detected;
                return corrected;
            }
            // A guide recorded on controller has a smaller circle further right.
            var alternative = Locate(frame.Size,new MapRegion { x=10.83, y=12.59, size=16.48 });
            var pad = frame.Clone(alternative,PixelFormat.Format32bppArgb);
            var padFrame = MapFrame.Read(pad);
            if (padFrame == null || padFrame.Arrow < 0)
            {
                MapFrame detected;
                var enlarged = GuideLocator.Find(frame, out detected);
                if (enlarged != null)
                {
                    crop.Dispose();
                    pad.Dispose();
                    guide = detected;
                    return enlarged;
                }
            }
            if (padFrame!=null && (padFrame.Arrow>=0 || (padFrame.Camera>=0 && (guide==null || guide.View<0))))
            {
                crop.Dispose(); guide=padFrame;
                return GuideLocator.Center(frame, alternative, pad, ref guide);
            }
            pad.Dispose(); return crop;
        }

        public static Bitmap CopyMap(Rectangle frame, MapRegion region)
        {
            Rectangle box = Locate(frame.Size, region);
            box.Offset(frame.Location);
            Bitmap b = new Bitmap(box.Width, box.Height, PixelFormat.Format32bppRgb);
            try
            {
                using (Graphics g = Graphics.FromImage(b))
                    g.CopyFromScreen(box.Location, Point.Empty, b.Size, CopyPixelOperation.SourceCopy);
                return b;
            }
            catch { b.Dispose(); throw; }
        }
    }

    // Read only the bottom subtitle strip. WinRT is present on Windows 10/11.
    internal sealed class FrameReader
    {
        OcrEngine engine;
        bool attempted;
        public bool Available { get { return !attempted || engine != null; } }
        public string Status = "等待画面";
        public async Task<string> Read(Bitmap frame)
        {
            if (!attempted)
            {
                attempted = true;
                var lang = OcrEngine.AvailableRecognizerLanguages.FirstOrDefault(x => x.LanguageTag.StartsWith("zh"));
                if (lang != null) engine = OcrEngine.TryCreateFromLanguage(lang);
                if (engine == null) Status = "缺少 Windows 中文 OCR 包";
            }
            if (engine == null || frame == null) return "";
            int w = Math.Min(1600, Math.Max(960, frame.Width));
            int h = Math.Min(440, (int)(0.29 * frame.Height * w / frame.Width));
            byte[] bytes = new byte[w * h * 4];
            using (var strip = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(strip))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(frame, new Rectangle(0, 0, w, h),
                        new Rectangle(0, (int)(frame.Height * .71), frame.Width, (int)(frame.Height * .29)), GraphicsUnit.Pixel);
                }
                var bits = strip.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try { Marshal.Copy(bits.Scan0, bytes, 0, bytes.Length); }
                finally { strip.UnlockBits(bits); }
            }
            using (var input = new SoftwareBitmap(BitmapPixelFormat.Bgra8, w, h))
            {
                using (var writer = new DataWriter())
                {
                    writer.WriteBytes(bytes);
                    input.CopyFromBuffer(writer.DetachBuffer());
                }
                var operation = engine.RecognizeAsync(input);
                try
                {
                    while (operation.Status == AsyncStatus.Started) await Task.Delay(15).ConfigureAwait(false);
                    string text = operation.GetResults().Text.Replace(" ", "");
                    Status = "正在识别";
                    return text;
                }
                finally { operation.Close(); }
            }
        }
    }
}
