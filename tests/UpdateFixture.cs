#if UPGRADE_SOURCE || UPGRADE_TARGET
using System;
using System.IO;
using System.Threading;
#if UPGRADE_SOURCE
[assembly: System.Reflection.AssemblyVersion("0.0.1.0")]
#else
[assembly: System.Reflection.AssemblyVersion("0.0.2.0")]
#endif
namespace GuoGuo
{
    // Two disposable launchers exercise the real subprocess hand-off without
    // ever touching the installed program or a player's settings.
    internal static class UpdateFixture
    {
        static int Main(string[] args)
        {
            try
            {
#if UPGRADE_SOURCE
                var bytes=File.ReadAllBytes("fixture.zip");
                UpdateSession.Begin(bytes,args[0],new Version(0,0,2,0)).GetAwaiter().GetResult();
#else
                if (args.Length!=2 || args[0]!="--updated") return 2;
                UpdateSession.CleanPrevious(args);
                for (int i=0;i<50 && Directory.Exists(UpdatePackage.Prefix+args[1]);i++) Thread.Sleep(150);
                if (Directory.Exists(UpdatePackage.Prefix+args[1])) return 3;
                File.WriteAllText("restarted","ok");
#endif
                return 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }
    }
}
#endif
