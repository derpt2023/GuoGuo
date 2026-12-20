using System;

namespace GuoGuo
{
    internal static class CueTests
    {
        static void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("清怪暂停 · " + name);
        }

        public static void Run()
        {
            var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var cues = new Cues();
            foreach (string caption in new[] {
                "暂停", "特别提醒，大家先 暂 停 一下", "暫停視頻", "这里暂仃", "暂亭",
                "停一下", "停一停", "清怪", "清 恠", "先清\n一下这里的小怪", "先清掉这一波怪物",
                "先打怪", "打一下这个 Boss", "击杀这几个敌人", "擊敗這裡的魔物",
                "把这群小怪都清掉", "把丘丘人打死", "现在进入战斗", "战斗开始！",
                "不用打怪，下一站暂停", "暂停清怪，之后开宝箱" })
            {
                cues.Reset();
                Check(cues.Accept(caption, now) && cues.Combat, caption);
            }
            foreach (string caption in new[] {
                null, "", "    ", "向北走", "拿奖励", "开宝箱", "请勿离开", "别暂停", "不需要清怪",
                "不用暂停清怪", "没必要把怪清掉", "不用去打这里的怪", "无需击败敌人",
                "跳过战斗", "脱离战斗", "结束战斗", "清怪完成", "怪物已经清理完毕", "已击败敌人",
                "打圣遗物副本", "取消暂停", "解除暂停", "暂停结束", "清空背包", "战斗力提升" })
            {
                cues.Reset();
                Check(!cues.Accept(caption, now) && !cues.Combat, "忽略 " + caption);
            }

            cues.Reset();
            Check(!cues.Accept("在这里先暂", now) &&
                cues.Accept("停一下视频", now.AddSeconds(.5)), "相邻片段");
            cues.Reset();
            Check(!cues.Accept("先清", now) && cues.Accept("怪", now.AddSeconds(1)), "清怪分两帧");
            cues.Reset();
            Check(!cues.Accept("先清", now) && !cues.Accept("怪", now.AddSeconds(4)), "过时片段");
            cues.Reset();
            Check(!cues.Accept("这里不用", now) && !cues.Accept("暂停", now.AddSeconds(1)), "跨行否定");
            cues.Reset();
            Check(cues.Accept("清怪", now), "立即触发");
            Check(!cues.Accept("暂停", now.AddSeconds(1)), "暂停期间不重复触发");
            Check(!cues.Accept("开宝箱", now.AddMinutes(4)) && cues.Combat, "等待手动恢复");
            now = now.AddMinutes(5);
            cues.Resume(now);
            Check(!cues.Combat, "解除半透明状态");
            for (int i = 1; i < 20; i++)
                Check(!cues.Accept(i % 2 == 0 ? "清 怪" : "暂停清怪！", now.AddSeconds(i*.5)) &&
                    !cues.Combat, "恢复后屏蔽残留提示 " + i);
            Check(!cues.Accept("领取奖励", now.AddSeconds(10)), "奖励不触发");
            Check(cues.Accept("下一处打怪", now.AddSeconds(13)), "新一轮战斗");
            cues.Reset();
            Check(cues.Accept("暂停", now.AddSeconds(13.5)), "重置后重新检测");
        }
    }
}
