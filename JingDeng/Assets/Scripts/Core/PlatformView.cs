// 井台逻辑（契约第 4 节；设计文档 4.2、18.4 的逻辑部分，不含绘制）。
// 余量、记忆与选项说明；能否看前路与 Trip 共用同一规则。

using System;
using System.Collections.Generic;

namespace JingDeng.Core
{
    public static class PlatformView
    {
        // 层名局部表（按 trip.LevelIndex 取）。
        private static readonly string[] LevelNames = { "浅井", "暗河", "井底" };

        // 选项标题与副标题按契约 18.4 写死。
        private const string ReturnSub = "带走全部，本趟结束";
        private const string DescendSubDefault = "不另扣油；进下一层第 1 间 −1";
        private const string DescendSubTight = "进第三间就灯灭";
        private const string DescendSubTightOne = "进那一间就灯灭";
        private const string DescendSubTightOilPot = "先用油壶补油";
        private const string DescendSubTightFireflies = "途中追萤补 1 油";
        private const string ScoutSubOk = "−1 油，看完就下，回不了头";

        /// 井台界面数据（18.4 的逻辑部分）。nextPlan 为 null 表示井底井台。
        public static PlatformData Build(TripState trip, SaveData save, LevelPlan nextPlan)
        {
            var levelIndex = trip != null ? trip.LevelIndex : 0;
            var oil = trip != null ? trip.Oil : 0;

            var data = new PlatformData
            {
                LevelName = LevelNameOf(levelIndex),
                Oil = oil,
                MemoryIcons = new List<MemoryIcon>
                {
                    new MemoryIcon { Id = "m1", Recalled = save != null && save.M1 },
                    new MemoryIcon { Id = "m2", Recalled = save != null && save.M2 },
                    new MemoryIcon { Id = "m3", Recalled = save != null && save.M3 }
                },
                Lines = new List<LineEntry>(),
                Options = new List<PlatformOption>()
            };

            var rooms = nextPlan != null ? nextPlan.Rooms : null;

            // —— 井底井台：没有下一层（nextPlan == null）——
            if (rooms == null)
            {
                data.Need = 0;
                data.Have = oil;
                data.Margin = oil;
                data.Lines.Add(new LineEntry
                {
                    Key = "margin",
                    Text = Spirit.PickLine("platform_margin", new LineContext { Bottom = true }, null)
                });
                data.Lines.Add(new LineEntry { Key = "premonition", Text = "" });
                data.Lines.Add(new LineEntry { Key = "memory", Text = "" });
                data.Options.Add(new PlatformOption { Id = "return", Label = "回井", Sub = ReturnSub, Enabled = true });
                data.ScoutFacts = null;
                return data;
            }

            // —— 有下一层 ——
            var need = rooms.Count;
            var have = oil;
            var margin = have - need;
            data.Need = need;
            data.Have = have;
            data.Margin = margin;

            // ① 余量句
            var hasOilPot = Trip.HasOilPot(trip);
            var tight = margin == 0 && need == 3;
            var canChaseFireflies = tight && !hasOilPot &&
                (Fireflies.Route(rooms[0]).Count > 0 || Fireflies.Route(rooms[1]).Count > 0);
            var marginText = Spirit.PickLine("platform_margin", new LineContext { Margin = margin }, null);
            if (tight && hasOilPot) marginText = "进第三间就会灯灭，手里的油壶能补油。";
            else if (canChaseFireflies) marginText = "不补油，进第三间就灯灭。途中可追萤或找油壶。";

            // ② 预感句：下一层灯芯房会醒成什么；灯芯已拿走时换专用句
            string premonitionText;
            if (!nextPlan.HasWick)
            {
                premonitionText = Spirit.PickLine("platform_premonition", new LineContext { HasWick = false }, null);
            }
            else
            {
                var wake = WakeOf(rooms);
                premonitionText = Spirit.PickLine("platform_premonition", new LineContext { Wake = wake }, null);
            }

            // ③ 记忆提示句：按 m1 → m2 → m3 取一条。需要新捡一枚灯芯时，说明这个条件。
            var nextLevel = levelIndex + 1;
            var alreadyEligibleForM3 = Trip.CanRecallThirdMemory(trip, save, nextLevel);
            var canGetM3 = alreadyEligibleForM3 || (nextPlan.HasWick && Trip.CanRecallThirdMemory(trip, save, nextLevel, nextLevel));
            var nextMem = NextMemory(nextLevel, save, canGetM3);
            var memoryText = "";
            if (nextMem == "m3" && !alreadyEligibleForM3)
                memoryText = "带着两枚灯芯到井台，我也许能想起一件事。";
            else if (nextMem != null)
                memoryText = Spirit.PickLine("platform_memory", new LineContext { Memory = nextMem }, null);
            // 图标逐枚按各自实际可达条件判定（与 Trip.ReachPlatform 一致），不依赖单一 nextMem；
            // 例如 m1 未想起时下潜到暗河井台会同时记 m1 与补得的 m3。
            for (var i = 0; i < data.MemoryIcons.Count; i++)
            {
                var icon = data.MemoryIcons[i];
                if (icon.Recalled) { icon.AvailableNext = false; continue; }
                if (icon.Id == "m1") icon.AvailableNext = nextLevel == 1;
                else if (icon.Id == "m2") icon.AvailableNext = nextLevel == 2;
                else if (icon.Id == "m3") icon.AvailableNext = canGetM3;
            }

            data.Lines.Add(new LineEntry { Key = "margin", Text = marginText });
            data.Lines.Add(new LineEntry { Key = "premonition", Text = premonitionText });
            data.Lines.Add(new LineEntry { Key = "memory", Text = memoryText });

            // 选项：余量为 0 时继续下潜的副标题换掉；看前路不可用时置灰并换副标题。
            var scoutOk = CanScout(trip, nextPlan);
            var descendSub = DescendSubDefault;
            if (margin == 0)
            {
                if (hasOilPot) descendSub = DescendSubTightOilPot;
                else if (canChaseFireflies) descendSub = DescendSubTightFireflies;
                else if (need == 1) descendSub = DescendSubTightOne;
                else descendSub = DescendSubTight;
            }
            var scoutSub = scoutOk ? ScoutSubOk : Spirit.PickLine("scout_rejected", null, null);

            data.Options.Add(new PlatformOption { Id = "return", Label = "回井", Sub = ReturnSub, Enabled = true });
            data.Options.Add(new PlatformOption { Id = "descend", Label = "继续下潜（摸黑）", Sub = descendSub, Enabled = true });
            data.Options.Add(new PlatformOption { Id = "scout", Label = "看前路再下潜", Sub = scoutSub, Enabled = scoutOk });

            data.ScoutFacts = trip != null && trip.Scouted ? Facts(nextPlan) : null;
            return data;
        }

        /// 看前路的事实（纯数据，游戏生成）。用具和旧物都在 Pickups 里：HasTool 数用具，RelicCount 数旧物。
        public static ScoutFacts Facts(LevelPlan nextPlan)
        {
            if (nextPlan == null || nextPlan.Rooms == null) return null;
            var facts = new ScoutFacts();
            for (var i = 0; i < nextPlan.Rooms.Count; i++)
            {
                var room = nextPlan.Rooms[i];
                var fact = new ScoutRoomFact
                {
                    Type = room != null ? room.Type : null,
                    Wake = room != null ? room.Wake : null,
                    HasTool = false,
                    RelicCount = 0
                };
                if (room != null && room.Pickups != null)
                {
                    for (var j = 0; j < room.Pickups.Count; j++)
                    {
                        var pickup = room.Pickups[j];
                        var item = pickup != null ? pickup.Item : null;
                        if (item == null) continue;
                        if (item.Kind == ItemKind.Tool) fact.HasTool = true;
                        else if (item.Kind == ItemKind.Relic) fact.RelicCount++;
                    }
                }
                facts.Rooms.Add(fact);
            }
            return facts;
        }

        /// 下一层能达成的记忆 id，或 null。
        /// 没有具体房间计划时，根据下一层灯芯是否已经入架预测可达的记忆。
        public static string NextMemory(TripState trip, SaveData save)
        {
            if (trip == null) return null;
            var nextLevel = trip.LevelIndex + 1;
            if (nextLevel < 1 || nextLevel >= Tuning.LevelCount) return null;
            var wicks = save?.WickDelivered;
            var delivered = wicks != null && nextLevel < wicks.Length && wicks[nextLevel];
            var canGetM3 = Trip.CanRecallThirdMemory(trip, save, nextLevel, delivered ? (int?)null : nextLevel);
            return NextMemory(nextLevel, save, canGetM3);
        }

        private static string NextMemory(int nextLevel, SaveData save, bool canGetM3)
        {
            var m1 = save != null && save.M1;
            var m2 = save != null && save.M2;
            var m3 = save != null && save.M3;
            if (nextLevel == 1 && !m1) return "m1";
            if (nextLevel == 2 && !m2) return "m2";
            if (canGetM3 && !m3) return "m3";
            return null;
        }

        /// 看前路前后的油量与余量预览（两段式确认用）。
        public static ScoutPreview Preview(TripState trip, LevelPlan nextPlan)
        {
            var need = nextPlan != null && nextPlan.Rooms != null ? nextPlan.Rooms.Count : 0;
            var oil = trip != null ? trip.Oil : 0;
            var oilAfter = Math.Max(0, oil + Tuning.OilScout);
            return new ScoutPreview { OilAfter = oilAfter, Need = need, MarginAfter = oilAfter - need };
        }

        // 已看过或没有下一层时不可看，油量与油壶走同一套规则。
        private static bool CanScout(TripState trip, LevelPlan nextPlan)
        {
            if (nextPlan == null || nextPlan.Rooms == null) return false;
            if (trip == null || trip.Scouted) return false;
            return Trip.CanScout(trip, nextPlan.Rooms.Count);
        }

        // 下一层灯芯房的醒法；没有可醒的灯芯房时返回 null。
        private static string WakeOf(IReadOnlyList<RoomInstance> rooms)
        {
            if (rooms == null) return null;
            for (var i = 0; i < rooms.Count; i++)
            {
                var room = rooms[i];
                if (room != null && room.Type == "wick" && !string.IsNullOrEmpty(room.Wake)) return room.Wake;
            }
            return null;
        }

        private static string LevelNameOf(int levelIndex)
        {
            if (levelIndex < 0 || levelIndex >= LevelNames.Length) return LevelNames[0];
            return LevelNames[levelIndex];
        }
    }
}
