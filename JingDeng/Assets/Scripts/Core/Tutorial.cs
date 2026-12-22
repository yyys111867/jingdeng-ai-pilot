// 第一趟引导（契约第 4 节；设计文档 12.2 的 12 条提示点）。
// 每个点是「一个触发 + 一句灯灵的话 + 一处 HUD 高亮」，本地固定、只触发一次，可在设置里关掉。
// 触发名统一用契约第 8 节的事件 key（见 Spirit.EventKeys）。

using System;
using System.Collections.Generic;

namespace JingDeng.Core
{
    public sealed partial class TripState
    {
        // 本趟已经说过的引导步骤 id（运行时字段，不存档）。
        public List<string> TutorialShown = new List<string>();
    }

    public static class Tutorial
    {
        private static readonly TutorialStep[] StepList = BuildSteps();

        /// 12 条首趟引导。Line 照设计文档 12.2 表（占位，定稿归入第 15 节）。
        public static IReadOnlyList<TutorialStep> Steps => StepList;

        /// 返回匹配该触发的引导步骤（可能为空列表）。
        public static IReadOnlyList<TutorialStep> For(string trigger)
        {
            var result = new List<TutorialStep>();
            if (string.IsNullOrEmpty(trigger)) return result;
            for (var i = 0; i < StepList.Length; i++)
            {
                if (StepList[i].Trigger == trigger) result.Add(StepList[i]);
            }
            return result;
        }

        /// 按存档设置与「只说一次」返回该说的步骤，或 null。
        /// 规则：引导关掉（TutorialOn == false）、不是第一趟（Trips > 0）、
        /// 该步骤本趟已经说过（记在 trip.TutorialShown）时返回 null；返回的同时记为已说。
        public static TutorialStep Next(TripState trip, SaveData save, string trigger)
        {
            if (save == null || !save.TutorialOn) return null;
            if (save.Trips > 0) return null;
            if (trip == null) return null;
            var steps = For(trigger);
            if (steps.Count == 0) return null;
            if (trip.TutorialShown == null) trip.TutorialShown = new List<string>();
            for (var i = 0; i < steps.Count; i++)
            {
                var step = steps[i];
                if (step.Once && trip.TutorialShown.Contains(step.Id)) continue;
                if (step.Once) trip.TutorialShown.Add(step.Id);
                return step;
            }
            return null;
        }

        private static TutorialStep[] BuildSteps()
        {
            return new[]
            {
                Make("t01", "depart", "灯油五格。每进一间房，耗一格。", "oil"),
                Make("t02", "pick_up", "背篓四格。放进去就占一格。", "pack"),
                Make("t03", "tool_found", "油壶用了就没了。放在灯匣里，下一趟还在。", "box"),
                Make("t04", "box_open", "灯匣只装得下小件，跨趟不丢。灯芯太大，我记不住。", "box"),
                Make("t05", "room_exit", "过了这扇门就回不去了。没拿的东西不会跟来。", "room_exit"),
                Make("t06", "rock_seen", "被砸到，灯油少一格，背篓最上面那件会掉。灯匣里的碰不到。", "pack_top"),
                Make("t07", "dark_hint", "这屋暗处好像还有东西。灯再亮点就看得见。", "light"),
                Make("t08", "wick_taken", "拿到灯芯，这间房就醒了。", "exit_door"),
                Make("t09", "platform", "井台补两格。下一层三间房，要三格。", "oil_margin"),
                Make("t10", "choose", "回井，带走全部。继续，带着现在的背篓再下一层。", "options"),
                Make("t11", "descend", "看前路花一格油。看完就下，回不了头。", "scout"),
                Make("t12", "fail", "井忘了这一趟。灯匣里的东西，我带回来了。", "box")
            };
        }

        private static TutorialStep Make(string id, string trigger, string line, string hudHighlight)
        {
            return new TutorialStep { Id = id, Trigger = trigger, Line = line, HudHighlight = hudHighlight, Once = true };
        }
    }
}
