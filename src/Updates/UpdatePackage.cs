using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;

namespace GuoGuo
{
    // Shared by the launcher and its short-lived, non-elevated updater.
    // A package can only replace application files in this portable build.
    internal static class UpdatePackage
    {
        internal const int MaxZip = 32*1024*1024;
        internal const string Prefix = ".guoguo-update-";
        internal const string Launcher = "GuoGuo.exe";
        static readonly string[] RootFiles = {
            Launcher, "GuoGuo.Keys.exe", "Microsoft.Web.WebView2.Core.dll",
            "Microsoft.Web.WebView2.WinForms.dll", "WebView2Loader.dll",
            "LICENSE-WebView2.txt", "NOTICE-WebView2.txt", "QuickStart.txt"
        };

        internal static void Verify(byte[] zip, string expected)
        {
            if (zip == null || zip.Length == 0 || zip.Length > MaxZip)
                throw new InvalidDataException("更新包大小异常");
            using (var sha=SHA256.Create())
                if (!String.Equals(BitConverter.ToString(sha.ComputeHash(zip)).Replace("-",""), expected,
                    StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("更新包 SHA-256 校验失败");
        }

        static bool Allowed(string name)
        {
            return RootFiles.Contains(name) ||
                Regex.IsMatch(name,@"\AUI/[A-Za-z0-9_-]{1,64}\.(js|html|css|ico|svg|jpg|png|webp|woff2)\z");
        }

        static void Ordinary(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint)!=0)
                throw new IOException("不支持直接更新链接文件或目录");
        }

        internal static List<string> Prepare(string work,byte[] bytes,string digest,Version target)
        {
            Verify(bytes,digest);
            string staging=Path.Combine(work,"new");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Directory.CreateDirectory(Path.Combine(staging,"UI"));
            Ordinary(work); Ordinary(staging); Ordinary(Path.Combine(staging,"UI"));
            long total=0;
            using (var zip=new ZipArchive(new MemoryStream(bytes,false),ZipArchiveMode.Read))
            {
                if (zip.Entries.Count>150) throw new InvalidDataException("更新包文件过多");
                foreach (var entry in zip.Entries)
                {
                    string name=entry.FullName.Replace('\\','/');
                    if (name=="UI/" && entry.Length==0) continue;
                    if (!Allowed(name) || !names.Add(name) || entry.Length<1 ||
                        entry.Length>MaxZip || (total+=entry.Length)>64*1024*1024)
                        throw new InvalidDataException("更新包文件列表异常");
                    using (var output=new FileStream(Path.Combine(staging,name),FileMode.CreateNew,FileAccess.Write))
                    using (var input=entry.Open())
                    {
                        byte[] buffer=new byte[32768];
                        long left=entry.Length;
                        while (left>0)
                        {
                            int count=input.Read(buffer,0,(int)Math.Min(left,buffer.Length));
                            if (count==0) throw new InvalidDataException("更新包不完整");
                            output.Write(buffer,0,count);
                            left-=count;
                        }
                        if (input.ReadByte()!=-1) throw new InvalidDataException("解压长度异常");
                    }
                }
            }
            if (!RootFiles.All(names.Contains) || !names.Contains("UI/index.html") || !names.Contains("UI/app.js"))
                throw new InvalidDataException("更新包缺少程序文件");
            var main=AssemblyName.GetAssemblyName(Path.Combine(staging,Launcher));
            if (main.Name!="GuoGuo" || main.Version!=target ||
                main.ProcessorArchitecture!=Assembly.GetExecutingAssembly().GetName().ProcessorArchitecture)
                throw new InvalidDataException("安装包版本或架构不匹配");
            // Replace the executable last, after all its dependencies.
            return names.OrderBy(n=>n==Launcher ? 1 : 0).ToList();
        }

        static void Move(string source,string target)
        {
            for (int attempt=0;;attempt++)
            {
                try { File.Move(source,target); return; }
                catch (IOException) { if (attempt>=24) throw; }
                catch (UnauthorizedAccessException) { if (attempt>=24) throw; }
                Thread.Sleep(125); // Allow WebView2 and the key receiver to exit.
            }
        }

        internal static void Apply(string root,string work,IEnumerable<string> files,Action restart)
        {
            string backup=Path.Combine(work,"old");
            Ordinary(root); Ordinary(work); Ordinary(Path.Combine(root,"UI"));
            Directory.CreateDirectory(Path.Combine(backup,"UI"));
            Ordinary(backup); Ordinary(Path.Combine(backup,"UI"));
            var undo=new Stack<Action>();
            try
            {
                foreach (string name in files)
                {
                    if (!Allowed(name)) throw new InvalidDataException("更新文件无效");
                    string target=Path.Combine(root,name), previous=Path.Combine(backup,name);
                    string next=Path.Combine(work,"new",name);
                    Ordinary(next);
                    if (File.Exists(target))
                    {
                        Ordinary(target);
                        Move(target,previous);
                        undo.Push(()=>Move(previous,target));
                    }
                    Move(next,target);
                    undo.Push(()=>Move(target,next));
                }
                restart();
            }
            catch (Exception error)
            {
                bool recovered=true;
                while (undo.Count>0)
                {
                    try { undo.Pop()(); }
                    catch { recovered=false; }
                }
                throw new IOException(recovered ? "已回退更改。"+error.Message :
                    "未能完全还原。请保留备份目录 "+backup+"。"+error.Message,error);
            }
        }

        // Cleanup is limited to this session's known files, never recursive.
        internal static void Cleanup(string root,string id)
        {
            Guid guid;
            if (!Guid.TryParseExact(id,"N",out guid)) return;
            string work=Path.Combine(root,Prefix+guid.ToString("N"));
            if (!Directory.Exists(work)) return;
            Ordinary(work);
            foreach (string part in new[]{"new","old"})
            {
                string folder=Path.Combine(work,part);
                if (!Directory.Exists(folder)) continue;
                Ordinary(folder);
                string ui=Path.Combine(folder,"UI");
                if (Directory.Exists(ui))
                {
                    Ordinary(ui);
                    foreach (string file in Directory.GetFiles(ui))
                        if (Allowed("UI/"+Path.GetFileName(file))) File.Delete(file);
                    Directory.Delete(ui);
                }
                foreach (string name in RootFiles) File.Delete(Path.Combine(folder,name));
                Directory.Delete(folder);
            }
            File.Delete(Path.Combine(work,"release.zip"));
            File.Delete(Path.Combine(work,"Apply.exe"));
            Directory.Delete(work);
        }
    }
}
