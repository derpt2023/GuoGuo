using System;
using System.Text.RegularExpressions;

namespace GuoGuo
{
    internal sealed class Cues
    {
        const string Enemy = @"(?:小怪物?|魔怪|怪物?|魔物|敌人|敌怪|丘丘人|史莱姆|精英怪|boss)";
        const string Target = @"[掉完下这那此里边儿处附近左右前面方周围的所有一二两三四五几只个波群些堆0-9]{0,12}";
        const string Verb = @"(?:清理|清除|清|打|击杀|击败|打败|消灭|解决|处理|干掉|杀)";
        const string Negation = @"(?:不用|无需|不必|不需要|不要|不想|不再|不急|不建议|没必要|(?<![特分区类识])别|跳过|省去|取消|解除|结束|退出|脱离|已经|完成)";
        static readonly Regex Prompt = new Regex(
            @"暂[停仃亭]|停(?:一下|一停|下视频|下播放)|(?<![a-z])pause(?![a-z])|" +
            Verb + Target + Enemy + "|" +
            Enemy + @"(?:都|给|全部|直接|先){0,3}(?:清理|清掉|清光|清一下|清一清|清干净|击杀|击败|消灭|解决|处理|打掉|打死|干掉)|" +
            @"(?:准备|进入|开始)战斗|战斗开始|^(?:战斗|击杀|击败|消灭)[！!。]*$",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        // Restrict negation to the local clause, e.g. “不用清怪，下一处暂停”.
        static readonly Regex Negative = new Regex(@"(?:不|未|没|非|免|已)$|" + Negation + @"[^，,。.!！?？；;但]{0,8}$");
        static readonly Regex Finished = new Regex(@"^(?:已经|已)?(?:完成|完毕|结束|成功|好了|过了|取消|解除)");
        static readonly Regex Whitespace = new Regex(@"[\s\p{Cf}]+");
        static readonly Regex Fragment = new Regex(@"(?:暂|停|不|别|无需|不用|不要|不需要|" +
            Verb + Target + "|" + Enemy + ")$");

        // A pause stays latched until the player resumes. Brief repeated OCR
        // readings after resume must not pause the same scene all over again.
        public bool Combat { get; private set; }
        DateTime? lastPrompt;
        DateTime previousAt;
        string tail = "";

        public void Reset()
        {
            Combat = false;
            tail = "";
            lastPrompt = null;
        }

        public void Resume(DateTime now)
        {
            if (!Combat) return;
            Combat = false;
            tail = "";
            lastPrompt = now;
        }

        public bool Accept(string text, DateTime now)
        {
            if (Combat || String.IsNullOrWhiteSpace(text)) return false;
            text = Whitespace.Replace(text, "").Replace('暫','暂').Replace('這','这')
                .Replace('個','个').Replace('隻','只').Replace('敵','敌').Replace('鬥','斗')
                .Replace('戰','战').Replace('擊','击').Replace('殺','杀').Replace('敗','败')
                .Replace('滅','灭').Replace('無','无').Replace('別','别').Replace('恠','怪')
                .Replace('裡','里').Replace('裏','里');

            // Complete a cue split between adjacent caption fragments. A
            // delimiter prevents joining unrelated instructions across clauses.
            double gap = (now - previousAt).TotalSeconds;
            string prefix = gap >= 0 && gap <= 2 ? tail : "";
            string line = prefix + text;
            previousAt = now;
            tail = Fragment.IsMatch(text) ? text.Substring(Math.Max(0, text.Length - 18)) : "";
            foreach (Match match in Prompt.Matches(line))
            {
                int end = match.Index + match.Length;
                if (end <= prefix.Length) continue;
                int start = Math.Max(0, match.Index - 14);
                if (Negative.IsMatch(line.Substring(start, match.Index - start)) ||
                    Finished.IsMatch(line.Substring(end, Math.Min(8, line.Length - end)))) continue;
                bool repeated = lastPrompt.HasValue && now >= lastPrompt.Value &&
                    (now - lastPrompt.Value).TotalSeconds < 3;
                lastPrompt = now;
                tail = "";
                if (repeated) return false;
                Combat = true;
                return true;
            }
            return false;
        }
    }
}
