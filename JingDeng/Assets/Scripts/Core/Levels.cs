// 层级与一趟的房间编排（契约第 3 节；设计 3、7、12.1、12.2、14、18.3）。
// 每层的固定房间顺序：
//   浅井 = 旧物屋 relic_a -> 落石廊 rock_a -> 灯芯房 wick_a（醒水）
//   暗河 = 旧物屋 relic_b -> 水屋 water_a -> 灯芯房 wick_b（醒水或落石）
//   井底 = 旧物屋 relic_bottom -> 水屋 water_a -> 灯芯房 wick_a 或 wick_b（醒水或落石）

using System;
using System.Collections.Generic;

namespace JingDeng.Core
{
    public static class Levels
    {
        private static readonly LevelDef[] AllLevels =
        {
            new LevelDef { Id = "shallow", Name = "浅井", Pool = new[] { "relic", "rock" }, Wake = new[] { "rock", "water" }, Speed = Tuning.LevelSpeed[0] },
            new LevelDef { Id = "dark", Name = "暗河", Pool = new[] { "relic", "water" }, Wake = new[] { "water", "rock" }, Speed = Tuning.LevelSpeed[1] },
            new LevelDef { Id = "bottom", Name = "井底", Pool = new[] { "relic", "water" }, Wake = new[] { "water", "rock" }, Speed = Tuning.LevelSpeed[2] }
        };

        private static readonly string[] BottomWickLayouts = { "wick_a", "wick_b" };
        private const int Golden = unchecked((int)0x9e3779b1);

        public static IReadOnlyList<LevelDef> All => AllLevels;

        /// 该层房间数（下一层要用几格油）；越界返回 0。
        public static int RoomCount(int levelIndex)
        {
            return levelIndex >= 0 && levelIndex < Tuning.LevelCount ? Tuning.RoomsPerLevel : 0;
        }

        private static int ClampLevel(int levelIndex)
        {
            if (levelIndex < 0) return 0;
            if (levelIndex > Tuning.LevelCount - 1) return Tuning.LevelCount - 1;
            return levelIndex;
        }

        private static Layout LayoutOf(string layoutId)
        {
            var layouts = Rooms.Layouts;
            for (var i = 0; i < layouts.Count; i++)
            {
                if (layouts[i].Id == layoutId) return layouts[i];
            }
            return null;
        }

        // 布局里可放旧物的格数（o + D）。
        private static int RelicSlotCount(Layout layout)
        {
            var n = 0;
            if (layout == null) return 0;
            for (var y = 0; y < layout.Tiles.Length; y++)
            {
                var row = layout.Tiles[y];
                if (row == null) continue;
                for (var x = 0; x < row.Length; x++)
                {
                    if (row[x] == 'o' || row[x] == 'D') n++;
                }
            }
            return n;
        }

        /// 固定房间顺序与布局。
        /// delivered = 该层灯芯已带回：灯芯房保留原布局，但改成普通旧物屋（type relic、wake null、wick null）。
        private static List<RoomSpec> LevelRoomSpecs(int levelIndex, Rng rng, bool delivered)
        {
            var specs = new List<RoomSpec>();
            if (levelIndex == 0)
            {
                specs.Add(new RoomSpec { LayoutId = "relic_a", Type = "relic", Wake = null });
                specs.Add(new RoomSpec { LayoutId = "rock_a", Type = "rock", Wake = null });
                specs.Add(delivered
                    ? new RoomSpec { LayoutId = "wick_a", Type = "relic", Wake = null }
                    : new RoomSpec { LayoutId = "wick_a", Type = "wick", Wake = "water" });
                return specs;
            }
            if (levelIndex == 1)
            {
                specs.Add(new RoomSpec { LayoutId = "relic_b", Type = "relic", Wake = null });
                specs.Add(new RoomSpec { LayoutId = "water_a", Type = "water", Wake = null });
                var wake = rng.Pick(AllLevels[1].Wake);
                if (wake == null) wake = "water";
                specs.Add(delivered
                    ? new RoomSpec { LayoutId = "wick_b", Type = "relic", Wake = null }
                    : new RoomSpec { LayoutId = "wick_b", Type = "wick", Wake = wake });
                return specs;
            }
            specs.Add(new RoomSpec { LayoutId = "relic_bottom", Type = "relic", Wake = null });
            specs.Add(new RoomSpec { LayoutId = "water_a", Type = "water", Wake = null });
            specs.Add(new RoomSpec
            {
                LayoutId = rng.Pick(BottomWickLayouts),
                Type = delivered ? "relic" : "wick",
                Wake = delivered ? null : rng.Pick(AllLevels[levelIndex].Wake)
            });
            return specs;
        }

        /// 把该层未入架的旧物分到各房间：
        /// 优先保证分布在不同房间（先每个房间 1 件），旧物屋最多 2 件，其余房最多 1 件。
        private static List<List<string>> AllocateRelics(Rng rng, List<string> relicIds, List<RoomSpec> specs)
        {
            var alloc = new List<List<string>>();
            for (var i = 0; i < specs.Count; i++) alloc.Add(new List<string>());
            if (relicIds.Count == 0) return alloc;

            var caps = new int[specs.Count];
            for (var i = 0; i < specs.Count; i++)
            {
                var slots = RelicSlotCount(LayoutOf(specs[i].LayoutId));
                var roomCap = specs[i].Type == "relic" ? 2 : 1; // 旧物屋最多 2 件
                caps[i] = Math.Min(roomCap, slots);
            }

            var indices = new List<int>();
            for (var i = 0; i < specs.Count; i++) indices.Add(i);
            var order = rng.Shuffle(indices);
            order.RemoveAll(i => caps[i] <= 0);

            for (var r = 0; r < relicIds.Count; r++)
            {
                var open = new List<int>();
                for (var k = 0; k < order.Count; k++)
                {
                    var i = order[k];
                    if (alloc[i].Count < caps[i]) open.Add(i);
                }
                if (open.Count == 0) break;
                var minCount = int.MaxValue;
                for (var k = 0; k < open.Count; k++)
                {
                    if (alloc[open[k]].Count < minCount) minCount = alloc[open[k]].Count;
                }
                var pool = new List<int>();
                for (var k = 0; k < open.Count; k++)
                {
                    if (alloc[open[k]].Count == minCount) pool.Add(open[k]);
                }
                var chosen = rng.Pick(pool);
                alloc[chosen].Add(relicIds[r]);
            }
            return alloc;
        }

        /// 排一层：返回已 Build 好（物品已放好）的房间实例列表。
        public static LevelPlan PlanLevel(SaveData save, Rng rng, int levelIndex, bool firstTrip)
        {
            var li = ClampLevel(levelIndex);
            var r = rng ?? new Rng(1);
            var sv = save ?? new SaveData();

            var delivered = sv.WickDelivered != null && li < sv.WickDelivered.Length && sv.WickDelivered[li];
            var specs = LevelRoomSpecs(li, r, delivered);

            // 该层本趟可出现的未入架旧物（最多 RelicsPerLevelMax 件）
            var relics = new List<string>();
            var byLevel = ItemCatalog.RelicsByLevel(li);
            for (var i = 0; i < byLevel.Count && relics.Count < Tuning.RelicsPerLevelMax; i++)
            {
                if (sv.Shelf == null || !sv.Shelf.Contains(byLevel[i])) relics.Add(byLevel[i]);
            }

            List<List<string>> allocation;
            var toolFlags = new bool?[specs.Count];
            var fixedRoom = -1;
            if (firstTrip && li == 0)
            {
                // 12.2 第一趟固定：浅井旧物屋 2 件小旧物 + 1 只油壶，落石廊与灯芯房不刷别的
                allocation = new List<List<string>>();
                for (var i = 0; i < specs.Count; i++) allocation.Add(new List<string>());
                var n = Math.Min(2, relics.Count);
                for (var i = 0; i < n; i++) allocation[0].Add(relics[i]);
                for (var i = 0; i < specs.Count; i++) toolFlags[i] = i == 0;
                fixedRoom = 0;
            }
            else
            {
                allocation = AllocateRelics(r, relics, specs);
                // 灯芯房不刷用具；已入架层按旧物屋处理，用具位照常（18.3）；其余按概率抽
                for (var i = 0; i < specs.Count; i++)
                {
                    toolFlags[i] = specs[i].Type == "wick" ? (bool?)false : null;
                }
            }

            var plan = new LevelPlan { LevelIndex = li, HasWick = false };
            for (var i = 0; i < specs.Count; i++)
            {
                var sp = specs[i];
                var room = Rooms.Build(new RoomSpec
                {
                    LayoutId = sp.LayoutId,
                    Type = sp.Type,
                    Wake = sp.Wake,
                    Index = i,
                    RelicIds = allocation[i],
                    Tool = toolFlags[i],
                    FixedSlots = i == fixedRoom
                }, new RoomContext { LevelIndex = li, Rng = r, Save = sv });
                plan.Rooms.Add(room);
                if (room.Wick != null) plan.HasWick = true;
            }
            return plan;
        }

        /// 排一整趟：一趟开始时一次排好三层。
        /// 同一种子与同一份存档两次调用结果一致。
        public static TripPlan PlanTrip(SaveData save, int seed, bool firstTrip)
        {
            var baseSeed = unchecked((uint)seed);
            var trip = new TripPlan { Seed = unchecked((int)baseSeed) };
            for (var li = 0; li < Tuning.LevelCount; li++)
            {
                // 每层用派生种子单独建随机流，层与层之间互不牵连
                var levelSeed = unchecked(baseSeed + (uint)((li + 1) * Golden));
                var levelRng = new Rng(unchecked((int)levelSeed));
                trip.Levels.Add(PlanLevel(save, levelRng, li, firstTrip));
            }
            return trip;
        }
    }
}
