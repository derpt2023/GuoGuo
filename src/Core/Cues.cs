using System;
using System.Text.RegularExpressions;

namespace GuoGuo
{
    internal sealed class Cues
    {
        static readonly Regex Fight = new Regex("清(完|掉|理|一下)?(这|那|一)?(里|边|些|波|个|群)?(小|魔)?怪|打(完|掉|一下)?(这|那|一)?(里|边|些|波|个|群)?(小|魔)?怪|击败|击杀|消灭|战斗|打[Bb][Oo][Ss][Ss]");
        static readonly Regex Loot = new Regex("开(启|一下|掉)?(这|那|一)?(里|边|个)?(宝|珍贵的宝|精致的宝|华丽的宝|普通的宝)?箱|拿(到|一下|取)?奖励|领取?(一下)?奖励|捡(起)?(掉落|奖励)|拾取奖励");
        DateTime until;
        public bool Combat { get { return DateTime.UtcNow < until; } }
        public void Reset() { until = DateTime.MinValue; }

        public bool Accept(string text, DateTime now)
        {
            text = Regex.Replace(text ?? "", @"\s", "");
            Match fight = Fight.Match(text);
            if (fight.Success) until = now.AddMinutes(3);
            if (now < until && Loot.IsMatch(text, fight.Success ? fight.Index + fight.Length : 0))
            {
                Reset();
                return true;
            }
            return false;
        }
    }
}
