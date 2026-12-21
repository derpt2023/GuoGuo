using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GuoGuo
{
    internal static class MapInstallerTests
    {
        static void Check(bool ok, string name)
        {
            if (!ok) throw new Exception("Map library: " + name);
        }

        sealed class CancelAfterFirst : IProgress<int>
        {
            public readonly CancellationTokenSource Stop = new CancellationTokenSource();
            public void Report(int value) { Stop.Cancel(); }
        }

        public static void Offline(string work)
        {
            var files = MapCatalog.Files;
            Check(files.Length == 322 && files.Select(f => f.Name).Distinct().Count() == files.Length, "catalog");
            Check(files.Count(f => f.Name.StartsWith("LayeredMap_")) == 274, "underground layers");
            Check(files.Count(f => f.Name.StartsWith("City_")) == 38, "cities");
            var sample = files.First(f => f.Name.EndsWith(".json"));
            try { sample.Validate(new byte[sample.Size]); throw new Exception("invalid digest accepted"); }
            catch (InvalidDataException) { }
            string root = Path.Combine(work,"map-test");
            string dir = MapCatalog.Folder(root);
            Directory.CreateDirectory(dir);
            var userFile = Path.Combine(dir,"user.txt");
            File.WriteAllText(userFile,"keep");
            try
            {
                MapInstaller.Install(root,null,null,CancellationToken.None).GetAwaiter().GetResult();
                throw new Exception("unmanaged directory accepted");
            }
            catch (IOException) { Check(File.ReadAllText(userFile)=="keep","user content"); }

            string package = Path.GetFullPath(".cache/bettergi.assets.map." + MapCatalog.Version + ".nupkg");
            if (!File.Exists(package)) return;
            string parent = Path.Combine(work,"离线图层");
            var cancel = new CancelAfterFirst();
            try
            {
                MapInstaller.Install(parent,package,cancel,cancel.Stop.Token).GetAwaiter().GetResult();
                throw new Exception("did not cancel");
            }
            catch (OperationCanceledException) { Check(MapCatalog.Installed(parent)==null,"partial pack not active"); }
            finally { cancel.Stop.Dispose(); }
            string path = MapInstaller.Install(parent,package,null,CancellationToken.None).GetAwaiter().GetResult();
            string folder = MapCatalog.Folder(parent);
            Check(MapCatalog.Installed(parent)==path && files.All(f=>f.ValidFile(folder)), "resume");
            DateTime old = File.GetLastWriteTimeUtc(path);
            File.WriteAllBytes(Path.Combine(folder,sample.Name),new byte[sample.Size]);
            MapInstaller.Install(parent,package,null,CancellationToken.None).GetAwaiter().GetResult();
            Check(sample.ValidFile(folder) && File.GetLastWriteTimeUtc(path)==old, "repair only corrupt file");
            Console.WriteLine("PASS offline map import, cancellation, resume and repair");
        }

        // Exercise the actual WebView2 button on a fresh profile. The test
        // launcher never discovers maps from the developer's computer.
        public static async Task Online(Launcher app,string work)
        {
            for (int i=0; i<150 && !app.Ready; i++) await Task.Delay(100);
            Check(app.Ready, "launcher startup");
            var ui = app.View.CoreWebView2;
            for (int i=0; i<40 && await ui.ExecuteScriptAsync("!!data")!="true"; i++) await Task.Delay(100);
            Check(await ui.ExecuteScriptAsync("!data.mapPath")=="true", "empty setup");
            await ui.ExecuteScriptAsync("go('tools');document.querySelector('[data-act=downloadMap]').click()");
            for (int i=0; i<1200; i++)
            {
                await Task.Delay(200);
                if (await ui.ExecuteScriptAsync("!data.maps.busy && !!data.maps.message")=="true") break;
            }
            string parent = Path.Combine(new Store(work).Root,"Maps");
            string result = MapCatalog.Installed(parent);
            Check(result!=null && new Store(work).Data.mapPath==result,
                "link " + await ui.ExecuteScriptAsync("data.maps.message"));
            Check(MapCatalog.Files.All(f=>f.ValidFile(MapCatalog.Folder(parent))), "downloaded file integrity");
            await Task.Run(() =>
            {
                var folder = MapCatalog.Folder(parent);
                var city = app.browserLayers.Read(Path.Combine(folder,"City_7101_gray.webp"));
                var cave = app.browserLayers.Read(Path.Combine(folder,"LayeredMap_3700601_gray.webp"));
                Check(city != null && city.Width == 1530 && city.Height == 1710 &&
                      city.Pixels.Length == 383*428 && city.Pixels.Max() > city.Pixels.Min(), "WebView2 city");
                Check(cave != null && cave.Width == 878 && cave.Height == 806 &&
                      cave.Pixels.Length == 220*202 && cave.Pixels.Max() > cave.Pixels.Min(), "WebView2 cave");
                Check(app.browserLayers.Read(result)==null, "reject non-WebP input");
            });
            Console.WriteLine("PASS WebView2 layer fallback for city and underground");
            await Task.Run(()=>AtlasTests.TestPair(result,new Point(4414,2618),new Point(1765,2288)));
            Console.WriteLine("PASS fresh launcher download and offline localization");
        }
    }
}
