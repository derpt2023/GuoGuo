using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace GuoGuo
{
    // Embedded in GuoGuo.exe. No elevation, remote download or caller-supplied
    // destination. Run only from the portable application's staging directory.
    internal static class ApplyUpdate
    {
        [STAThread]
        static int Main()
        {
            bool committed=false;
            try
            {
                var work=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
                Guid id;
                if (!work.Name.StartsWith(UpdatePackage.Prefix,StringComparison.Ordinal) ||
                    !Guid.TryParseExact(work.Name.Substring(UpdatePackage.Prefix.Length),"N",out id)) return 1;
                string root=work.Parent.FullName;
                string launcher=Path.Combine(root,UpdatePackage.Launcher);
                var line=Console.ReadLine();
                if (line==null) return 1;
                string[] fields=line.Split(' ');
                using (var parent=Process.GetProcessById(Int32.Parse(fields[0])))
                {
                    if (!String.Equals(parent.MainModule.FileName,launcher,StringComparison.OrdinalIgnoreCase)) return 1;
                    var target=new Version(fields[2]);
                    if (target<=System.Reflection.AssemblyName.GetAssemblyName(launcher).Version) return 1;
                    string package=Path.Combine(work.FullName,"release.zip");
                    if (new FileInfo(package).Length>UpdatePackage.MaxZip) return 1;
                    var files=UpdatePackage.Prepare(work.FullName,File.ReadAllBytes(package),fields[1],target);
                    Console.WriteLine("READY");
                    Console.Out.Flush();
                    if (Console.ReadLine()!="APPLY") return 1;
                    committed=true;
                    if (!parent.WaitForExit(45000)) throw new IOException("等待原程序关闭超时，原有文件已保留。");
                    UpdatePackage.Apply(root,work.FullName,files,()=>{
                        using (var app=Process.Start(new ProcessStartInfo(launcher,"--updated "+id.ToString("N")) {
                            UseShellExecute=false, WorkingDirectory=root
                        }))
                            if (app==null) throw new IOException("无法重新启动锅锅");
                    });
                }
                return 0;
            }
            catch (Exception e)
            {
                if (committed) MessageBox.Show(e.Message,"锅锅更新失败",MessageBoxButtons.OK,MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
