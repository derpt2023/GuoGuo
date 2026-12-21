using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Threading;
using System.Reflection;

namespace GuoGuo
{
    internal static class UpdateTests
    {
        static void Check(bool ok,string name)
        {
            if (!ok) throw new Exception("Update: "+name);
        }

        static void Reject(Action attempt)
        {
            try { attempt(); throw new Exception("Invalid update accepted"); }
            catch (InvalidDataException) { }
        }

        static string Digest(byte[] bytes)
        {
            using (var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
        }

        static byte[] Archive(string extra=null,string launcher=null)
        {
            var source=AppDomain.CurrentDomain.BaseDirectory;
            using (var output=new MemoryStream())
            {
                using (var zip=new ZipArchive(output,ZipArchiveMode.Create,true))
                {
                    foreach (string file in new[] { "GuoGuo.exe", "GuoGuo.Keys.exe", "Microsoft.Web.WebView2.Core.dll",
                        "Microsoft.Web.WebView2.WinForms.dll", "WebView2Loader.dll", "LICENSE-WebView2.txt",
                        "NOTICE-WebView2.txt", "QuickStart.txt", "UI/index.html", "UI/app.js" })
                    using (var input=File.OpenRead(file=="GuoGuo.exe" && launcher!=null ? launcher : Path.Combine(source,file)))
                    using (var stream=zip.CreateEntry(file).Open()) input.CopyTo(stream);
                    if (extra!=null)
                        using (var stream=zip.CreateEntry(extra).Open()) stream.WriteByte(1);
                }
                return output.ToArray();
            }
        }

        static void TestHandoff(string work)
        {
            string fixtures=Path.GetFullPath(".cache/upgrade-"+ReleaseInfo.Architecture);
            string folder=Path.Combine(work,"升级 模拟");
            Directory.CreateDirectory(Path.Combine(folder,"UI"));
            string old=Path.Combine(folder,"GuoGuo.exe");
            File.Copy(Path.Combine(fixtures,"SOURCE","GuoGuo.exe"),old);
            var bytes=Archive(null,Path.Combine(fixtures,"TARGET","GuoGuo.exe"));
            File.WriteAllBytes(Path.Combine(folder,"fixture.zip"),bytes);
            using (var process=Process.Start(new ProcessStartInfo(old,Digest(bytes)) {
                UseShellExecute=false, WorkingDirectory=folder, CreateNoWindow=true, RedirectStandardError=true
            }))
            {
                Check(process.WaitForExit(35000),"helper timeout");
                if (process.ExitCode!=0) throw new Exception("Update source: "+process.StandardError.ReadToEnd());
            }
            string marker=Path.Combine(folder,"restarted");
            for (int i=0;i<130 && !File.Exists(marker);i++) Thread.Sleep(100);
            Check(File.Exists(marker) && AssemblyName.GetAssemblyName(old).Version==new Version(0,0,2,0),"restart and cleanup");
            Console.WriteLine("PASS update helper: stage, wait for exit, replace, restart and clean up");
        }

        internal static void Run(string work)
        {
            string name="GuoGuo_0.2.10_windows-x64.zip";
            string digest=new string('a',64);
            string json=Store.Json.Serialize(new {tag_name="v0.2.10",draft=false,prerelease=false,assets=new[]{
                new {name,size=90,digest="sha256:"+digest,browser_download_url=ReleaseInfo.Page+"/download/v0.2.10/"+name}
            }});
            var installed=new Version(0,2,9,0);
            var found=ReleaseInfo.Parse(json,installed,"x64");
            Check(found.Hash==digest && found.Version==new Version(0,2,10,0),"numeric comparison");
            Check(ReleaseInfo.Parse(json,found.Version,"x64")==null,"same version");
            Check(ReleaseInfo.Parse(json,new Version(1,0,0,0),"x64")==null,"downgrade");
            Reject(()=>ReleaseInfo.Parse(json,installed,"arm64"));
            Reject(()=>ReleaseInfo.Parse(json.Replace("github.com","example.com"),installed,"x64"));
            Reject(()=>ReleaseInfo.Parse(json.Replace("false","true"),installed,"x64"));
            Reject(()=>ReleaseInfo.Parse(json.Replace(digest,"missing"),installed,"x64"));
            Check(new Preferences().autoUpdate,"enabled by default");
            var prefs=new Preferences {autoUpdate=false};
            Check(!Store.Json.Deserialize<Preferences>(Store.Json.Serialize(prefs)).autoUpdate,"opt-out");

            var bytes=Archive();
            string root=Path.Combine(work,"更新 测试");
            var guid=Guid.NewGuid().ToString("N");
            var stage=Path.Combine(root,UpdatePackage.Prefix+guid);
            Directory.CreateDirectory(Path.Combine(root,"UI"));
            string exe=Path.Combine(root,"GuoGuo.exe"), data=Path.Combine(root,"library.json");
            File.WriteAllText(exe,"old");
            File.WriteAllText(data,"user");
            var version=Assembly.GetExecutingAssembly().GetName().Version;
            Reject(()=>UpdatePackage.Prepare(stage,bytes,digest,version));
            foreach (string extra in new[]{"../outside.exe","UI/../library.json","UI\\App.js","x.config","UI/abc.js:extra"})
            {
                byte[] invalid=Archive(extra);
                Reject(()=>UpdatePackage.Prepare(Path.Combine(root,Guid.NewGuid().ToString("N")),invalid,Digest(invalid),version));
            }
            var files=UpdatePackage.Prepare(stage,bytes,Digest(bytes),version);
            bool reached=false;
            try
            {
                UpdatePackage.Apply(root,stage,files,()=>{ reached=true; throw new IOException("simulated restart failure"); });
                throw new Exception("Restart failure ignored");
            }
            catch (IOException)
            {
                Check(reached && File.ReadAllText(exe)=="old" && !File.Exists(Path.Combine(root,"UI","app.js")),"rollback");
            }
            UpdatePackage.Apply(root,stage,files,()=>Check(AssemblyName.GetAssemblyName(exe).Version==version,"version"));
            UpdatePackage.Cleanup(root,guid);
            Check(File.ReadAllText(data)=="user" && !Directory.Exists(stage),"preserve data, clean files");
            Console.WriteLine("PASS release metadata, corrupt package, traversal, rollback, install and preferences");
            TestHandoff(work);
        }
    }
}
