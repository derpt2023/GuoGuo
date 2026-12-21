using System;
using System.Linq;

namespace GuoGuo
{
    internal static class CueTests
    {
        static void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("清怪暂停 · " + name);
        }

        static void Settings()
        {
            var library = Store.ParseLibrary("{\"prefs\":{\"opacity\":55}}");
            var prefs = library.prefs;
            Check(prefs.opacity == 55 && prefs.pauseDelay == 0 &&
                prefs.pauseKeywords.SequenceEqual(new[] { "暂停", "清怪", "镇守" }), "旧设置使用默认词和零延迟");
            prefs.pauseKeywords[0] = "自定义";
            Check(Preferences.DefaultPauseKeywords[0] == "暂停", "默认词相互独立");
            prefs.pauseKeywords = new[] { " 宝箱 ", "宝 箱", null, "\u200b", "WAIT", "wait", new string('长',33),
                "三", "四", "五", "六", "七", "八", "九", "十", "十一" };
            prefs.pauseDelay = 1.26;
            prefs.Validate();
            var saved = Store.ParseLibrary(Store.Json.Serialize(library)).prefs;
            Check(saved.pauseDelay == 1.3 && saved.pauseKeywords.SequenceEqual(
                new[] { "宝箱", "WAIT", "三", "四", "五", "六", "七", "八", "九", "十" }), "校验、保存并重载十个有效词");
            prefs.pauseKeywords = new string[0];
            prefs.pauseDelay = 99;
            saved = Store.ParseLibrary(Store.Json.Serialize(library)).prefs;
            Check(saved.pauseKeywords.Length == 0 && saved.pauseDelay == 60, "保留空列表与延迟上限");
            prefs.pauseKeywords = null;
            prefs.pauseDelay = -1;
            prefs.Validate();
            Check(prefs.pauseKeywords.SequenceEqual(Preferences.DefaultPauseKeywords) && prefs.pauseDelay == 0,
                "空值回退与延迟下限");
        }

        static void Keywords(DateTime now)
        {
            var cues = new Cues();
            var prefs = new Preferences { pauseKeywords = new[] { "暂停" } };
            cues.Configure(prefs);
            Check(!cues.Accept("打怪，镇守", now) && cues.Accept("停一下", now), "只保留暂停组");
            cues.Reset();
            prefs.pauseKeywords[0] = "清怪";
            cues.Configure(prefs);
            Check(!cues.Accept("停一下", now) && cues.Accept("打怪", now), "只保留清怪组");
            cues.Reset();
            prefs.pauseKeywords = new[] { "宝箱", "[A].*", "Wait", "传送到高塔" };
            cues.Configure(prefs);
            Check(!cues.Accept("暂停清怪，镇守，A", now) && cues.Accept("这里有[A].*", now),
                "删除默认词后只按字面匹配");
            cues.Reset();
            Check(!cues.Accept("不用开宝箱，传送到高塔完成", now) && cues.Accept("先 W A I T", now),
                "自定义词否定、完成、大小写和空格");
            cues.Reset();
            Check(!cues.Accept("前方传送到", now) && cues.Accept("高塔", now.AddSeconds(2)), "跨字幕自定义词");
            cues.Reset();
            prefs.pauseKeywords = new string[0];
            cues.Configure(prefs);
            Check(!cues.Accept("宝箱 暂停 清怪 镇守", now) && !cues.Due.HasValue, "空词表不触发");
            prefs.pauseKeywords = Preferences.DefaultPauseKeywords;
            cues.Configure(prefs);
            Check(cues.Accept("鎮 守宝箱", now), "恢复默认词与繁体镇守");
        }

        static void CheckCancellation(DateTime now, Action<Cues,Preferences> cancel, string name)
        {
            var cues = new Cues();
            var prefs = new Preferences { pauseDelay = 2 };
            cues.Configure(prefs);
            cues.Accept("暂停", now);
            Check(cues.Due.HasValue, "等待" + name);
            cancel(cues, prefs);
            cues.Configure(prefs);
            Check(!cues.Due.HasValue && !cues.Tick(now.AddSeconds(5)) && !cues.Combat, name + "后无旧计时");
            if (!prefs.autoPause) Check(!cues.Accept("暂停", now) && !cues.Due.HasValue, "关闭后不再计时");
        }

        static void Delay(DateTime now)
        {
            var cues = new Cues();
            var prefs = new Preferences { pauseDelay = 1.2 };
            cues.Configure(prefs);
            var due = now.AddMilliseconds(1200);
            Check(!cues.Accept("镇守", now) && !cues.Combat && cues.Due == due, "延迟期间保持播放和不透明度");
            prefs.fade = false;
            cues.Configure(prefs);
            Check(!cues.Accept("暂停", now.AddSeconds(1)) && cues.Due == due &&
                !cues.Tick(due.AddMilliseconds(-1)) && !cues.Combat, "其他设置与重复提示不重排计时");
            Check(cues.Tick(due) && cues.Combat && !cues.Due.HasValue && !cues.Tick(due), "到期无新字幕也只触发一次");
            prefs.pauseDelay = 2;
            cues.Configure(prefs);
            Check(cues.Combat, "修改规则保留已暂停状态");
            cues.Resume(due);
            Check(!cues.Accept("镇守", due.AddSeconds(1)) && !cues.Due.HasValue, "恢复后屏蔽延迟残留");

            CheckCancellation(now, (c, p) => c.CancelPending(), "取消");
            CheckCancellation(now, (c, p) => c.Reset(), "重置");
            CheckCancellation(now, (c, p) => c.Resume(now), "恢复播放");
            CheckCancellation(now, (c, p) => p.pauseKeywords = new[] { "宝箱" }, "改词");
            CheckCancellation(now, (c, p) => p.pauseDelay = 0, "改延迟");
            CheckCancellation(now, (c, p) => p.autoPause = false, "关闭");
            cues.Reset();
            cues.Accept("镇守", now);
            cues.CancelPending();
            cues.Accept("镇守", now.AddSeconds(1));
            Check(cues.Due == now.AddSeconds(3), "跳转后的同文字幕可重新计时");
        }

        public static void Run()
        {
            var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            Settings();
            Keywords(now);
            Delay(now);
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
