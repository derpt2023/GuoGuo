using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;

namespace GuoGuo
{
    internal static class UpdateSession
    {
        // This process stays open until the helper has validated and staged
        // every file. Closing the input pipe without APPLY aborts the update.
        internal static async Task Begin(byte[] zip,string hash,Version target)
        {
            string root=AppDomain.CurrentDomain.BaseDirectory;
            string id=Guid.NewGuid().ToString("N");
            string work=Path.Combine(root,UpdatePackage.Prefix+id);
            if (Directory.Exists(work)) throw new IOException("更新目录已存在");
            Directory.CreateDirectory(work);
            try
            {
                string tool=Path.Combine(work,"Apply.exe");
                using (var file=File.Open(tool,FileMode.CreateNew,FileAccess.Write))
                using (var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("GuoGuo.Update.exe"))
                    source.CopyTo(file);
                using (var output=File.Open(Path.Combine(work,"release.zip"),FileMode.CreateNew,FileAccess.Write))
                    output.Write(zip,0,zip.Length);
                var info=new ProcessStartInfo(tool) {
                    UseShellExecute=false, WorkingDirectory=work, RedirectStandardInput=true,
                    RedirectStandardOutput=true, CreateNoWindow=true
                };
                using (var process=Process.Start(info))
                using (var parent=Process.GetCurrentProcess())
                {
                    process.StandardInput.WriteLine(parent.Id+" "+hash+" "+target);
                    var ready=process.StandardOutput.ReadLineAsync();
                    if (await Task.WhenAny(ready,Task.Delay(30000))!=ready || await ready!="READY")
                    {
                        process.StandardInput.Close();
                        throw new InvalidDataException("无法准备更新，请检查版本、安装目录和写入权限");
                    }
                    process.StandardInput.WriteLine("APPLY");
                    process.StandardInput.Close();
                }
            }
            catch
            {
                CleanPrevious(new[]{"--updated",id});
                throw;
            }
        }

        internal static void CleanPrevious(string[] args)
        {
            if (args.Length!=2 || args[0]!="--updated") return;
            string root=AppDomain.CurrentDomain.BaseDirectory;
            Task.Run(async () => {
                for (int i=0;i<12;i++)
                {
                    try { UpdatePackage.Cleanup(root,args[1]); return; }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    await Task.Delay(350);
                }
            });
        }
    }
}
