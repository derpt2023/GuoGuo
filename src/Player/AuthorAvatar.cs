using System;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace GuoGuo
{
    internal sealed partial class PlayerForm
    {
        // Keep the CDN request outside the authenticated browser. The page
        // can supply a face key only, never a request host, headers or URL.
        static readonly HttpClient faces = new HttpClient(new HttpClientHandler {
            UseCookies = false, AllowAutoRedirect = false
        }) { Timeout = TimeSpan.FromSeconds(4), MaxResponseContentBufferSize = 65536 };

        internal static bool IsMediaPage(string address)
        {
            Uri uri;
            if (!Uri.TryCreate(address, UriKind.Absolute, out uri) || uri.Scheme != Uri.UriSchemeHttps ||
                !uri.IsDefaultPort || uri.UserInfo.Length != 0) return false;
            if (uri.Host == "live.bilibili.com") return Regex.IsMatch(uri.AbsolutePath, @"^/[0-9]+/?$");
            return (uri.Host == "www.bilibili.com" || uri.Host == "bilibili.com") &&
                Regex.IsMatch(uri.AbsolutePath, @"^/video/(?:BV[A-Za-z0-9]{10}|av[0-9]+)/?$");
        }

        internal static string FaceUrl(string key)
        {
            if (key == null || key.Length > 45 || !Regex.IsMatch(key, @"\A[a-f0-9]{40}\.(?:jpg|jpeg|png|webp|gif)\z"))
                return null;
            return "https://i0.hdslb.com/bfs/face/" + key + "@128w_128h_1c.jpg";
        }

        string authorPage, wantedFace, deliveredFace;
        bool loadingFace;
        DateTime nextFaceRequest;

        static string AuthorPage(string address)
        {
            return IsMediaPage(address) ? new Uri(address).AbsolutePath.TrimEnd('/') : null;
        }

        void ChangeAuthorPage(string address)
        {
            string page = AuthorPage(address);
            if (page == authorPage || ClosedOrClosing) return;
            authorPage = page;
            wantedFace = null;
            ClearAuthor();
        }

        void ClearAuthor()
        {
            if (deliveredFace == null) return;
            deliveredFace = null;
            if (AuthorAvatar != null) AuthorAvatar(null);
        }

        async void LoadAuthor(string key)
        {
            string url = FaceUrl(key);
            if (url == null || wantedFace == url) return;
            wantedFace = url;
            ClearAuthor();
            if (loadingFace) return;
            loadingFace = true;
            try
            {
                // Only the latest author is relevant after consecutive page changes.
                string retry = null;
                while (!ClosedOrClosing && wantedFace != null)
                {
                    var wait = nextFaceRequest - DateTime.UtcNow;
                    if (wait > TimeSpan.Zero) await Task.Delay((int)Math.Min(2000, wait.TotalMilliseconds));
                    if (ClosedOrClosing || wantedFace == null) break;
                    url = wantedFace;
                    nextFaceRequest = DateTime.UtcNow.AddSeconds(2);
                    using (var avatar = await FetchFace(url))
                    {
                        if (ClosedOrClosing || wantedFace != url) continue;
                        if (avatar == null && retry != url) { retry = url; continue; }
                        if (avatar != null && AuthorAvatar != null)
                        {
                            deliveredFace = url;
                            AuthorAvatar(avatar); // Subscribers retaining the image must clone it.
                        }
                        break;
                    }
                }
            }
            finally { loadingFace = false; }
        }

        static async Task<Bitmap> FetchFace(string url)
        {
            try
            {
                byte[] bytes = await faces.GetByteArrayAsync(url).ConfigureAwait(false);
                if (!ValidSourceJpeg(bytes)) return null;
                using (var stream = new MemoryStream(bytes, false))
                using (var image = new Bitmap(stream))
                    return image.Width <= 128 && image.Height <= 128 ? new Bitmap(image) : null;
            }
            catch (HttpRequestException) { return null; }
            catch (OperationCanceledException) { return null; }
            catch (IOException) { return null; }
            catch (ArgumentException) { return null; }
            catch (ExternalException) { return null; }
            catch (OutOfMemoryException) { return null; } // GDI+ reports an invalid image.
        }
    }
}
