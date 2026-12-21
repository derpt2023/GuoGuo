using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace GuoGuo
{
    // WIC's WebP extension is optional on Windows. The packaged launcher's
    // renderer is already running. Only the single map worker waits for it.
    internal sealed class BrowserLayers
    {
        readonly SynchronizationContext ui = SynchronizationContext.Current;
        readonly Action<object> send;
        TaskCompletionSource<Dictionary<string,object>> pending;
        string request;
        int serial;
        bool timedOut;

        internal BrowserLayers(Action<object> send) { this.send = send; }

        internal LayerBitmap Read(string path)
        {
            if (timedOut || ui == null || SynchronizationContext.Current == ui) return null;
            try
            {
                var file = new FileInfo(path);
                if (file.Length < 16 || file.Length > 6 * 1024 * 1024 ||
                    (file.Attributes & FileAttributes.ReparsePoint) != 0) return null;
                byte[] bytes = File.ReadAllBytes(path);
                if (bytes.Length < 16 || BitConverter.ToUInt32(bytes,0) != 0x46464952 ||
                    BitConverter.ToUInt32(bytes,8) != 0x50424557) return null; // RIFF ... WEBP

                string id = (++serial).ToString();
                string data = Convert.ToBase64String(bytes);
                var result = new TaskCompletionSource<Dictionary<string,object>>();
                ui.Post(_ =>
                {
                    request = id;
                    pending = result;
                    try { send(new { type="decodeLayer", id, webp=data }); }
                    catch (InvalidOperationException) { result.TrySetResult(null); }
                }, null);

                if (!result.Task.Wait(4000))
                {
                    timedOut=true; // Do not stall for every remaining layer during shutdown.
                    return null;
                }
                var reply = result.Task.Result;
                if (reply == null || !reply.ContainsKey("pixels")) return null;
                int width = (int)reply["width"], height = (int)reply["height"];
                if (width <= 0 || height <= 0 || width > 6400 || height > 6400) return null;
                var pixels = Convert.FromBase64String((string)reply["pixels"]);
                if (pixels.Length != ((width+2)/4)*((height+2)/4)) return null;
                return new LayerBitmap { Width=width, Height=height, Pixels=pixels };
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (FormatException) { return null; }
        }

        // Called on the launcher's UI thread, never on the video page.
        internal void Complete(Dictionary<string,object> message)
        {
            if (pending == null || request != message["value"] as string) return;
            pending.TrySetResult(message);
            pending = null;
        }
    }
}
