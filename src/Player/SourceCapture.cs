using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace GuoGuo
{
    internal sealed partial class PlayerForm
    {
        // Request a frame directly from the video, independent of the floating
        // window's DPI, size, captions and comment layer. Some media origins
        // disallow canvas export, in which case use WebView2's visible preview.
        public async Task<Bitmap> CaptureSourceAsync(bool cornerOnly = false)
        {
            if (!ready || ClosedOrClosing || view.CoreWebView2 == null) return null;
            try
            {
                string script = cornerOnly ? "window.__guoguoVideoFrame?.(true)" : "window.__guoguoVideoFrame?.()";
                string frame = await view.CoreWebView2.ExecuteScriptAsync(script);
                if (ClosedOrClosing) return null;
                if (frame != null && frame.Length > 8 && frame.Length <= 4194306 &&
                    frame[0] == '"' && frame[frame.Length-1] == '"')
                {
                    Bitmap result = await Task.Run(() => DecodeFrame(frame));
                    if (ClosedOrClosing) { if (result != null) result.Dispose(); return null; }
                    if (result != null) return result;
                }
            }
            catch (InvalidOperationException) { }
            catch (COMException) { }
            if (ClosedOrClosing) return null;
            return await CaptureAsync();
        }

        static Bitmap DecodeFrame(string frame)
        {
            try
            {
                byte[] data = Convert.FromBase64String(frame.Substring(1, frame.Length - 2));
                if (!ValidSourceJpeg(data)) return null;
                using (var stream = new MemoryStream(data, false))
                using (var original = new Bitmap(stream))
                {
                    if (original.Width > 1920 || original.Height > 1080) return null;
                    return original.Clone(new Rectangle(Point.Empty, original.Size), PixelFormat.Format32bppArgb);
                }
            }
            catch (FormatException) { return null; }
            catch (ArgumentException) { return null; }
            catch (ExternalException) { return null; }
            catch (OutOfMemoryException) { return null; } // GDI+ invalid image
        }

        // Only accept the small baseline JPEG shape emitted by Chromium's
        // canvas. Inspect dimensions before attempting any image allocation.
        internal static bool ValidSourceJpeg(byte[] data)
        {
            if (data.Length < 12 || data[0] != 255 || data[1] != 216) return false;
            for (int p = 2; p + 10 < data.Length; )
            {
                if (data[p] != 255) return false;
                byte marker = data[p + 1];
                int count = data[p+2] * 256 + data[p+3];
                if (count < 2 || p + 2 + count > data.Length) return false;
                if (marker == 192)
                {
                    int h = data[p+5] * 256 + data[p+6];
                    int w = data[p+7] * 256 + data[p+8];
                    return count >= 11 && data[p+4] == 8 && w >= 32 && h >= 32 && w <= 1920 && h <= 1080;
                }
                if (marker < 224 && marker != 219 && marker != 196) return false;
                p += count + 2;
            }
            return false;
        }
    }
}
