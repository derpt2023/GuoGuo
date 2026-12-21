using System;
using System.IO;

namespace GuoGuo
{
    // Local opt-in field check. No keystroke contents, account information,
    // screenshots, URLs or subtitle text. A marker expires after 20 minutes.
    internal sealed partial class Launcher
    {
        StreamWriter diagnostics;
        DateTime traceUntil;
        string previousState;

        void StartTrace()
        {
            if (testing) return;
            try
            {
                var marker = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "diagnostics.enabled");
                traceUntil = File.GetLastWriteTimeUtc(marker).AddMinutes(20);
                if (!File.Exists(marker) || DateTime.UtcNow >= traceUntil) return;
                diagnostics = new StreamWriter(Path.Combine(store.Root, "playback-test.log"), false) { AutoFlush = true };
                GameMediaKeys.Trace = WriteTrace;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        void TraceStatus(string vision)
        {
            if (diagnostics == null) return;
            string update = (game.IsEmpty ? "background" : "foreground") + " " +
                (player == null ? "no player" : player.Seconds.ToString("F1") + "s " + vision);
            if (update == previousState) return;
            previousState = update;
            WriteTrace(update);
        }

        void WriteTrace(string value)
        {
            if (diagnostics == null) return;
            if (DateTime.UtcNow >= traceUntil) { StopTrace(); return; }
            try { diagnostics.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff") + " " + value); }
            catch (IOException) { StopTrace(); }
        }

        void StopTrace()
        {
            GameMediaKeys.Trace = null;
            if (diagnostics != null)
            {
                try { diagnostics.Dispose(); }
                catch (IOException) { }
                diagnostics = null;
            }
        }
    }
}
