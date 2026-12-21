using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace GuoGuo
{
    // GitHub provides the base map. Group the hundreds of small layers into a
    // few bounded reads from the same release on NuGet. Hosts are interchangeable
    // because the embedded catalog verifies the decompressed bytes of each file.
    internal sealed class MapSource : IDisposable
    {
        const int MaxBlock = 6 * 1024 * 1024;
        readonly HttpClient http;
        readonly FileStream local;
        readonly CancellationToken token;
        bool skipRanges;

        public MapSource(string package, CancellationToken cancellation)
        {
            token = cancellation;
            if (package != null)
            {
                var file = new FileInfo(package);
                if (file.Length != MapCatalog.PackageSize)
                    throw new InvalidDataException("请选择 BetterGI.Assets.Map " + MapCatalog.Version + " 的原始 .nupkg 文件");
                local = file.OpenRead();
                return;
            }
            http = new HttpClient(new HttpClientHandler { UseCookies=false, MaxAutomaticRedirections=4 }) {
                MaxResponseContentBufferSize=MaxBlock, Timeout=TimeSpan.FromSeconds(40)
            };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("GuoGuo/0.2");
        }

        public void Dispose()
        {
            if (http != null) http.Dispose();
            if (local != null) local.Dispose();
        }

        async Task<byte[]> Get(string url, int offset, int size)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, url))
            {
                if (offset >= 0) request.Headers.Range = new RangeHeaderValue(offset, offset + size - 1);
                using (var response = await http.SendAsync(request, token).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    var range = response.Content.Headers.ContentRange;
                    if (offset >= 0 && (response.StatusCode != HttpStatusCode.PartialContent ||
                        range == null || range.From != offset || range.To != offset + size - 1 ||
                        range.Length != MapCatalog.PackageSize))
                        throw new InvalidDataException("服务器不支持按范围读取地图包");
                    var bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    if (bytes.Length != size) throw new InvalidDataException("地图数据长度不符");
                    return bytes;
                }
            }
        }

        async Task<byte[]> Raw(MapAsset item)
        {
            return item.Validate(await Get(MapCatalog.GitHub + item.Name, -1, item.Size).ConfigureAwait(false));
        }

        static byte[] ReadExactly(Stream source, int count)
        {
            var result = new byte[count];
            int offset = 0, n;
            while (offset < count && (n = source.Read(result, offset, count - offset)) > 0) offset += n;
            if (offset != count) throw new InvalidDataException("地图包数据不完整");
            return result;
        }

        internal static byte[] Expand(byte[] block, int start, MapAsset item)
        {
            using (var slice = new MemoryStream(block, item.Offset - start, item.Compressed, false))
            using (var source = new DeflateStream(slice, CompressionMode.Decompress))
            {
                byte[] bytes = ReadExactly(source, item.Expanded);
                if (source.ReadByte() != -1) throw new InvalidDataException("图层长度超出索引");
                return item.Validate(bytes);
            }
        }

        static bool SourceFailure(Exception error)
        {
            return error is HttpRequestException || error is IOException ||
                error is InvalidDataException || error is OperationCanceledException;
        }

        async Task<byte[]> Block(int start, int length)
        {
            if (local != null)
            {
                local.Position = start;
                return ReadExactly(local, length);
            }
            if (skipRanges) return null;
            try { return await Get(MapCatalog.NuGet, start, length).ConfigureAwait(false); }
            catch (Exception error)
            {
                if (!SourceFailure(error)) throw;
                token.ThrowIfCancellationRequested();
                skipRanges = true;
                return null;
            }
        }

        internal async Task Fetch(IEnumerable<MapAsset> missing, Action<MapAsset,byte[]> save)
        {
            var todo = missing.OrderBy(item => item.Offset).ToList();
            var main = todo.Find(item => item.Name == TeyvatAtlas.FileName);
            if (main != null && local == null)
            {
                byte[] png = null;
                try { png = await Raw(main).ConfigureAwait(false); }
                catch (Exception error) { if (!SourceFailure(error)) throw; token.ThrowIfCancellationRequested(); }
                if (png != null) { save(main,png); todo.Remove(main); }
            }
            for (int first = 0; first < todo.Count;)
            {
                token.ThrowIfCancellationRequested();
                int start = todo[first].Offset, end = start, after = first;
                while (after < todo.Count)
                {
                    var entry = todo[after];
                    if (entry.Offset - end > 128 * 1024 || entry.Offset + entry.Compressed - start > MaxBlock) break;
                    end = entry.Offset + entry.Compressed;
                    after++;
                }
                if (after == first) throw new InvalidDataException("地图文件超出单次读取限制");
                byte[] block = await Block(start, end - start).ConfigureAwait(false);
                for (; first < after; first++)
                {
                    token.ThrowIfCancellationRequested();
                    var entry = todo[first];
                    byte[] bytes = null;
                    if (block != null)
                    {
                        try { bytes = Expand(block, start, entry); }
                        catch (InvalidDataException) { if (local != null) throw; }
                    }
                    if (bytes == null) bytes = await Raw(entry).ConfigureAwait(false);
                    save(entry,bytes);
                }
            }
        }
    }
}
