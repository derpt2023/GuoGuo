using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace GuoGuo
{
    internal sealed class Cues
    {
        const string Enemy = @"(?:小怪物?|魔怪|怪物?|魔物|敌人|敌怪|丘丘人|史莱姆|精英怪|boss)";
        const string Target = @"[掉完下这那此里边儿处附近左右前面方周围的所有一二两三四五几只个波群些堆0-9]{0,12}";
        const string Verb = @"(?:清理|清除|清|打|击杀|击败|打败|消灭|解决|处理|干掉|杀)";
        const string Negation = @"(?:不用|无需|不必|不需要|不要|不想|不再|不急|不建议|没必要|(?<![特分区类识])别|跳过|省去|取消|解除|结束|退出|脱离|已经|完成)";
        const string PausePrompt = @"暂[停仃亭]|停(?:一下|一停|下视频|下播放)|(?<![a-z])pause(?![a-z])";
        const string CombatPrompt = Verb + Target + Enemy + "|" +
            Enemy + @"(?:都|给|全部|直接|先){0,3}(?:清理|清掉|清光|清一下|清一清|清干净|击杀|击败|消灭|解决|处理|打掉|打死|干掉)|" +
            @"(?:准备|进入|开始)战斗|战斗开始|^(?:战斗|击杀|击败|消灭)[！!。]*$";
        // Restrict negation to the local clause, e.g. “不用清怪，下一处暂停”.
        static readonly Regex Negative = new Regex(@"(?:不|未|没|非|免|已)$|" + Negation + @"[^，,。.!！?？；;但]{0,8}$");
        static readonly Regex Finished = new Regex(@"^(?:已经|已)?(?:完成|完毕|结束|成功|好了|过了|取消|解除)");
        static readonly Regex Whitespace = new Regex(@"[\s\p{Cf}]+");
        static readonly Regex Fragment = new Regex(@"(?:暂|停|不|别|无需|不用|不要|不需要|" +
            Verb + Target + "|" + Enemy + ")$");

        // A pause stays latched until the player resumes. Brief repeated OCR
        // readings after resume must not pause the same scene all over again.
        public bool Combat { get; private set; }
        public DateTime? Due { get; private set; }
        string[] keywords = Preferences.DefaultPauseKeywords;
        double delay;
        Regex prompt;
        DateTime? lastPrompt;
        DateTime previousAt;
        string tail = "";

        public Cues() { prompt = BuildPrompt(keywords); }

        static Regex BuildPrompt(string[] words)
        {
            if (words.Length == 0) return null;
            // Only the two built-in keywords enable their respective variants.
            var patterns = words.OrderByDescending(word => word.Length).Select(word =>
                word == "暂停" ? PausePrompt : word == "清怪" ? CombatPrompt : Regex.Escape(word));
            return new Regex(String.Join("|", patterns), RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        }

        public void Configure(Preferences prefs)
        {
            var next = prefs.autoPause ? prefs.pauseKeywords.Select(Normalize).ToArray() : new string[0];
            if (!keywords.SequenceEqual(next, StringComparer.OrdinalIgnoreCase))
            {
                keywords = next;
                prompt = BuildPrompt(keywords);
            }
            else if (delay == prefs.pauseDelay) return;
            delay = prefs.pauseDelay;
            CancelPending();
            lastPrompt = null;
        }

        public void CancelPending()
        {
            Due = null;
            tail = "";
        }

        public void Reset()
        {
            CancelPending();
            Combat = false;
            lastPrompt = null;
        }

        public void Resume(DateTime now)
        {
            if (!Combat && !Due.HasValue) return;
            CancelPending();
            Combat = false;
            lastPrompt = now;
        }

        public bool Tick(DateTime now)
        {
            if (!Due.HasValue || now < Due.Value) return false;
            Due = null;
            Combat = true;
            return true;
        }

        internal static string Normalize(string text)
        {
            return Whitespace.Replace(text, "").Replace('暫','暂').Replace('這','这')
                .Replace('個','个').Replace('隻','只').Replace('敵','敌').Replace('鬥','斗')
                .Replace('戰','战').Replace('擊','击').Replace('殺','杀').Replace('敗','败')
                .Replace('滅','灭').Replace('無','无').Replace('別','别').Replace('恠','怪')
                .Replace('裡','里').Replace('裏','里').Replace('鎮','镇');
        }

        bool IsFragment(string text)
        {
            if (Fragment.IsMatch(text)) return true;
            foreach (string word in keywords)
                for (int n = 1; n < word.Length && n <= text.Length; n++)
                    if (String.Compare(text, text.Length - n, word, 0, n, StringComparison.OrdinalIgnoreCase) == 0)
                        return true;
            return false;
        }

        public bool Accept(string text, DateTime now)
        {
            if (Combat || Due.HasValue || prompt == null || String.IsNullOrWhiteSpace(text)) return false;
            text = Normalize(text);
            // Keep enough of the previous caption for a split keyword and its negation.
            const int context = 14;
            double gap = (now - previousAt).TotalSeconds;
            string prefix = gap >= 0 && gap <= 2 ? tail : "";
            string line = prefix + text;
            previousAt = now;
            tail = IsFragment(text) ? text.Substring(Math.Max(0, text.Length - Preferences.MaxKeywordLength - context)) : "";
            foreach (Match match in prompt.Matches(line))
            {
                int end = match.Index + match.Length;
                if (end <= prefix.Length) continue;
                int start = Math.Max(0, match.Index - context);
                if (Negative.IsMatch(line.Substring(start, match.Index - start)) ||
                    Finished.IsMatch(line.Substring(end, Math.Min(8, line.Length - end)))) continue;
                bool repeated = lastPrompt.HasValue && now >= lastPrompt.Value &&
                    (now - lastPrompt.Value).TotalSeconds < 3;
                tail = "";
                // Only a resumed pause needs debounce. A cancelled countdown
                // must not suppress the next cue after a seek.
                if (repeated) { lastPrompt = now; return false; }
                Due = now.AddSeconds(delay);
                return Tick(now);
            }
            return false;
        }
    }
}
