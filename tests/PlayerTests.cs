using System;
using System.IO;
using System.Reflection;

namespace GuoGuo
{
    internal static class PlayerTests
    {
        public static void Run()
        {
            using (Stream bridge = Assembly.GetExecutingAssembly().GetManifestResourceStream("GuoGuo.Player.bridge.js"))
                Expect(bridge != null && bridge.Length > 0, "missing embedded script");
            var srt = SubtitleTrack.Parse("\uFEFF1\r\n00:00:05,200 --> 00:00:06,500\r\n开宝箱\r\n\r\n" +
                "2\r\n00:00:01,000 --> 00:00:03,000\r\n<i>请</i>\r\n清怪\r\n");
            Expect(srt.At(0) == "" && srt.At(1) == "请 清怪", "SRT boundary");
            Expect(srt.At(3) == "" && srt.At(5.199) == "" && srt.At(5.2) == "开宝箱", "SRT precision");
            Expect(srt.At(99) == "" && srt.At(1.5) == "请 清怪", "seek backwards");
            var vtt = SubtitleTrack.Parse("WEBVTT\n\n00:01.000 --> 00:04.001 align:center\n<b>左转</b> &amp; 往前\n" +
                "\n01:01:01.5 --> 01:01:05.0\n右转");
            Expect(vtt.At(1) == "左转 & 往前" && vtt.At(3661.5) == "右转", "VTT styling");
            var bili = SubtitleTrack.Parse("{\"body\":[{\"from\":1.5,\"to\":23.2,\"content\":\"向北\"}]}");
            Expect(bili.At(1.499) == "" && bili.At(23) == "向北" && bili.At(23.2) == "", "Bilibili JSON");
            foreach (var invalid in new[] { "", "plain text", "00:02 --> 00:01\nbad", "00:01 --> 00:10\n\n", "{}" })
            {
                try { SubtitleTrack.Parse(invalid); }
                catch (InvalidDataException) { continue; }
                throw new Exception("Accepted invalid subtitle " + invalid);
            }
        }

        static void Expect(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException("PlayerTests: " + name);
        }
    }
}
