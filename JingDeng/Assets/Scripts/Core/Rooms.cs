// 房间布局与三套房间系统（设计 7、7.1、14、18.3；契约第 1、3 节）。
// 只依赖 Tuning / Items / Rng，不读时钟、不引用 Unity。

using System;
using System.Collections.Generic;

namespace JingDeng.Core
{
    // RoomInstance 的运行期内部状态（不进契约的公开字段）。
    public sealed partial class RoomInstance
    {
        internal List<int> HitRockIds = new List<int>(); // 已被命中过的落石 id（同一块石头只砸一次）
        internal float? WaterStart;                      // 醒水那一刻的 elapsed（醒之前干等不计时）
        internal float? RockStart;
    }

    public static class Rooms
    {
        // —— 切片布局（7 个）——
        // 图例：# 岩壁  . 空  = 单向平台  H 梯子  P 出生点  E 出口门
        //       o 物品位  D 暗处物品位  T 用具位  W 灯芯  R 落石落点
        // 说明：P / E / o / D / T / W / R 都是可通行标记格，碰撞层按空气处理。
        // 灯芯房的 W 放在上下两层之间唯一的 1 格宽梯井口（必经处），拿取可选；
        // W 正上方一格（row10）留空，门洞 2 格高——角色碰撞盒高 22px（> 1 格 16px），1 格高门洞真实角色过不去。
        private static readonly string[] RelicA =
        {
            "################################",
            "#..............................#",
            "#..............................#",
            "#..............................#",
            "#................H..o..........#",
            "#...............=H===========..#",
            "#................H.............#",
            "#................H.............#",
            "#.........o.....DH.............#",
            "#.......======H==H=............#",
            "#.............H................#",
            "#.............H................#",
            "#.......o.....H................#",
            "#.==H=========H==..............#",
            "#...H..........................#",
            "#...H..........................#",
            "#.P.H....................T...E.#",
            "################################"
        };

        private static readonly string[] RelicB =
        {
            "####################################",
            "#..................................#",
            "#..................................#",
            "#..................................#",
            "#.......o.........H................#",
            "#...==============H==..............#",
            "#.................H................#",
            "#.................H................#",
            "#.................H.D......H.......#",
            "#...............==H========H===....#",
            "#..........................H.......#",
            "#..........................H.......#",
            "#..........................Ho......#",
            "#.........................=H====H==#",
            "#...............................H..#",
            "#...............................H..#",
            "#.E.......T.....o...............HP.#",
            "####################################"
        };

        private static readonly string[] RelicBottom =
        {
            "##############################",
            "#............................#",
            "#............................#",
            "#............................#",
            "#............................#",
            "#............................#",
            "#............H..D.....o......#",
            "#...........=H===========....#",
            "#............H...............#",
            "#............H...............#",
            "#.....H...o..H...............#",
            "#...==H========..............#",
            "#.....H......................#",
            "#.....H......................#",
            "#.P...H...........o......T.E.#",
            "##############################"
        };

        private static readonly string[] RockA =
        {
            "################################",
            "#..............................#",
            "#..............................#",
            "#..............................#",
            "#..............................#",
            "#..............................#",
            "#..............................#",
            "#..............................#",
            "#..............................#",
            "#..............................#",
            "#..............................#",
            "#.TH.o....................D.H.o#",
            "#.=H===...................==H==#",
            "#..H........................H..#",
            "#..H........................H..#",
            "#..H........................H..#",
            "#.PH....R....R....R....R..o.HE.#",
            "################################"
        };

        private static readonly string[] WaterA =
        {
            "##############################",
            "#............................#",
            "#............................#",
            "#............................#",
            "#..................H....o.E..#",
            "#.................=H=========#",
            "#..................H.........#",
            "#.............H.D..Ho........#",
            "#...........==H====H=........#",
            "#.............H..............#",
            "#......H....o.H..............#",
            "#.....=H======H..............#",
            "#......H.....................#",
            "#.HP.T.H.....................#",
            "#=H====H=....................#",
            "#.H..........................#",
            "#.H..........................#",
            "##############################"
        };

        // 灯芯房 A：下层出发，唯一的 1 格宽梯井在左侧；W 在井口（下层必经门道，row10 col3 留空 → 门洞 2 格高），
        // 爬梯穿过上层地板到达上层，出口 E 在上层右侧。W 仍在梯井口的必经处（拿取可选）。
        private static readonly string[] WickA =
        {
            "############################",
            "#..........................#",
            "#............D.............#",
            "#.........=======..........#",
            "#..........................#",
            "#.H...R...R......R....oR.E.#",
            "##H#########################",
            "##H#.......................#",
            "##H#.....o.................#",
            "##H#...=====...............#",
            "##H........................#",
            "##HW.P......T.......o......#",
            "############################",
            "############################"
        };

        // 灯芯房 B：与 A 相反，梯井在右侧，出口 E 在上层左侧；W 仍在梯井口的必经处（row10 col25 留空 → 门洞 2 格高）。
        private static readonly string[] WickB =
        {
            "##############################",
            "#............................#",
            "#..........D.................#",
            "#.......=======..............#",
            "#............................#",
            "#.E...R...o....R....R...R.H..#",
            "##########################H###",
            "#........................#H###",
            "#......o.................#H###",
            "#....======..............#H###",
            "#.........................H###",
            "#..P....T.......o........WH###",
            "##############################",
            "##############################"
        };

        private static readonly Layout[] AllLayouts =
        {
            new Layout { Id = "relic_a", Kind = "relic", Name = "浅井旧物屋", W = 32, H = 18, Tiles = RelicA },
            new Layout { Id = "relic_b", Kind = "relic", Name = "暗河旧物屋", W = 36, H = 18, Tiles = RelicB },
            new Layout { Id = "relic_bottom", Kind = "relic", Name = "井底旧物屋", W = 30, H = 16, Tiles = RelicBottom },
            new Layout { Id = "rock_a", Kind = "rock", Name = "落石廊", W = 32, H = 18, Tiles = RockA },
            new Layout { Id = "water_a", Kind = "water", Name = "水屋", W = 30, H = 18, Tiles = WaterA },
            new Layout { Id = "wick_a", Kind = "wick", Name = "灯芯房甲", W = 28, H = 14, Tiles = WickA },
            new Layout { Id = "wick_b", Kind = "wick", Name = "灯芯房乙", W = 30, H = 14, Tiles = WickB }
        };

        public static IReadOnlyList<Layout> Layouts => AllLayouts;

        // —— 内部工具 ——

        private struct Slot
        {
            public int Tx, Ty;
            public bool Hidden;
        }

        private static Layout FindLayout(string id)
        {
            if (id == null) return null;
            for (var i = 0; i < AllLayouts.Length; i++)
            {
                if (AllLayouts[i].Id == id) return AllLayouts[i];
            }
            return null;
        }

        private static int ClampLevel(int levelIndex)
        {
            if (levelIndex < 0) return 0;
            if (levelIndex > Tuning.LevelCount - 1) return Tuning.LevelCount - 1;
            return levelIndex;
        }

        private static bool IsRoomType(string type)
        {
            return type == "relic" || type == "rock" || type == "water" || type == "wick";
        }

        // 找出布局里全部某字符的格子（按行优先顺序）。
        private static List<GridPos> FindAll(string[] tiles, char ch)
        {
            var outList = new List<GridPos>();
            for (var ty = 0; ty < tiles.Length; ty++)
            {
                var row = tiles[ty];
                if (row == null) continue;
                for (var tx = 0; tx < row.Length; tx++)
                {
                    if (row[tx] == ch) outList.Add(new GridPos(tx, ty));
                }
            }
            return outList;
        }

        // 把一个布局里 R 标记所在的列去重后返回（按列号升序）。
        private static List<int> RockColumns(string[] tiles)
        {
            var set = new List<int>();
            foreach (var p in FindAll(tiles, 'R'))
            {
                if (!set.Contains(p.Tx)) set.Add(p.Tx);
            }
            set.Sort();
            return set;
        }

        // 该房间允许放几件旧物：旧物屋（含按旧物屋处理的灯芯房）最多 2 件，其余房最多 1 件。
        private static int RelicCapacity(string type)
        {
            return type == "relic" ? 2 : 1;
        }

        private static bool IsOnShelf(SaveData save, string id)
        {
            return save != null && save.Shelf != null && save.Shelf.Contains(id);
        }

        /// 构建一间房（契约第 1 节的 RoomInstance）。
        /// 未知布局 id 抛出 ArgumentException。
        public static RoomInstance Build(RoomSpec spec, RoomContext ctx)
        {
            if (spec == null) throw new ArgumentException("未知布局 id: ");
            var layout = FindLayout(spec.LayoutId);
            if (layout == null) throw new ArgumentException("未知布局 id: " + spec.LayoutId);

            var levelIndex = ClampLevel(ctx != null ? ctx.LevelIndex : 0);
            var rng = ctx != null && ctx.Rng != null ? ctx.Rng : new Rng(1);
            var save = ctx != null && ctx.Save != null ? ctx.Save : new SaveData();
            var tiles = new string[layout.Tiles.Length];
            Array.Copy(layout.Tiles, tiles, layout.Tiles.Length);

            var type = IsRoomType(spec.Type) ? spec.Type : layout.Kind;
            var wake = type == "wick" && (spec.Wake == "rock" || spec.Wake == "water") ? spec.Wake : null;

            // 出生点 / 出口 / 灯芯位
            var pPos = FindAll(tiles, 'P');
            var ePos = FindAll(tiles, 'E');
            var wPos = FindAll(tiles, 'W');
            var oSlots = FindAll(tiles, 'o');
            var dSlots = FindAll(tiles, 'D');
            var tSlots = FindAll(tiles, 'T');

            var spawnPos = pPos.Count > 0 ? pPos[0] : new GridPos(1, 1);
            var exitPos = ePos.Count > 0 ? ePos[0] : new GridPos(layout.W - 2, 1);
            var hasWPos = wPos.Count > 0;
            var wickPos = hasWPos ? wPos[0] : new GridPos(0, 0);

            var room = new RoomInstance
            {
                Type = type,
                Wake = wake,
                LevelIndex = levelIndex,
                Index = spec.Index,
                LayoutId = layout.Id,
                W = layout.W,
                H = layout.H,
                Tiles = tiles,
                Spawn = spawnPos,
                Exit = exitPos,
                Awake = type != "wick",
                Elapsed = 0f
            };

            // —— 旧物 ——
            List<string> relicIds;
            if (spec.RelicIds != null)
            {
                relicIds = new List<string>(spec.RelicIds);
            }
            else
            {
                // 直接调用 Build 时自行推算：未入架候选，受每层上限与本房容量限制
                relicIds = new List<string>();
                var byLevel = ItemCatalog.RelicsByLevel(levelIndex);
                var cap = Math.Min(Tuning.RelicsPerLevelMax, RelicCapacity(type));
                for (var i = 0; i < byLevel.Count && relicIds.Count < cap; i++)
                {
                    if (!IsOnShelf(save, byLevel[i])) relicIds.Add(byLevel[i]);
                }
            }

            var normalSlots = new List<Slot>();
            for (var i = 0; i < oSlots.Count; i++) normalSlots.Add(new Slot { Tx = oSlots[i].Tx, Ty = oSlots[i].Ty, Hidden = false });
            var darkSlots = new List<Slot>();
            for (var i = 0; i < dSlots.Count; i++) darkSlots.Add(new Slot { Tx = dSlots[i].Tx, Ty = dSlots[i].Ty, Hidden = true });
            var allSlots = new List<Slot>(normalSlots);
            allSlots.AddRange(darkSlots);

            var maxRelics = Math.Min(relicIds.Count, allSlots.Count);
            List<Slot> chosenSlots;
            if (spec.FixedSlots)
            {
                // 固定物品位：第一件放第一个普通位，第二件放暗处位，其余顺延普通位
                var order = new List<Slot>();
                if (normalSlots.Count > 0) order.Add(normalSlots[0]);
                if (darkSlots.Count > 0) order.Add(darkSlots[0]);
                for (var k = 1; k < normalSlots.Count; k++) order.Add(normalSlots[k]);
                for (var k = 1; k < darkSlots.Count; k++) order.Add(darkSlots[k]);
                chosenSlots = order.GetRange(0, maxRelics);
            }
            else
            {
                var shuffled = rng.Shuffle(allSlots);
                chosenSlots = shuffled.GetRange(0, maxRelics);
            }
            for (var k = 0; k < maxRelics; k++)
            {
                var slot = chosenSlots[k];
                room.Pickups.Add(new Pickup
                {
                    Item = ItemCatalog.Make(relicIds[k]),
                    Tx = slot.Tx,
                    Ty = slot.Ty,
                    Hidden = slot.Hidden,
                    Taken = false
                });
            }

            // —— 用具（油壶）：灯芯房不刷；已带回灯芯的层灯芯房按旧物屋处理，用具位照常（18.3）——
            bool wantTool;
            if (type == "wick")
            {
                wantTool = false;
            }
            else if (spec.Tool.HasValue)
            {
                wantTool = spec.Tool.Value;
            }
            else
            {
                wantTool = rng.Next() < Tuning.ToolSpawnChance;
            }
            if (wantTool && tSlots.Count > 0)
            {
                room.Pickups.Add(new Pickup
                {
                    Item = ItemCatalog.Make("oil_pot"),
                    Tx = tSlots[0].Tx,
                    Ty = tSlots[0].Ty,
                    Hidden = false,
                    Taken = false
                });
            }

            // —— 灯芯：仅 type == "wick" 时放；已入架的层由调用方把 type 改成 relic ——
            if (type == "wick")
            {
                var wickId = ItemCatalog.WickByLevel(levelIndex);
                if (wickId != null && hasWPos)
                {
                    room.Wick = new WickSlot
                    {
                        Item = ItemCatalog.Make(wickId),
                        Tx = wickPos.Tx,
                        Ty = wickPos.Ty,
                        Taken = false
                    };
                }
            }

            // —— 落石廊 / 灯芯房醒成落石：从 R 标记列抽 3-4 条错开相位的落石道 ——
            var isRock = type == "rock" || (type == "wick" && wake == "rock");
            if (isRock)
            {
                var cols = RockColumns(tiles);
                var maxN = Math.Min(cols.Count, Tuning.RockLanesMax);
                var minN = Math.Min(Tuning.RockLanesMin, maxN);
                var n = maxN > 0 ? rng.NextInt(minN, maxN) : 0;
                var picked = rng.Shuffle(cols);
                if (picked.Count > n) picked.RemoveRange(n, picked.Count - n);
                picked.Sort();
                var period = Tuning.RockPeriod[levelIndex];
                for (var i = 0; i < picked.Count; i++)
                {
                    room.RockLanes.Add(new RockLane
                    {
                        Tx = picked[i],
                        Period = period,
                        Phase = period * i / picked.Count
                    });
                }
            }

            // —— 水屋 / 灯芯房醒成水：水位从 StartRow 匀速升到 EndRow ——
            var isWater = type == "water" || (type == "wick" && wake == "water");
            if (isWater)
            {
                var startRow = layout.H - 1;
                var endRow = 1;
                var baseDur = Tuning.WaterClose[levelIndex];
                var duration = type == "wick" ? baseDur * Tuning.WickWakeCloseRatio : baseDur;
                room.Water = new WaterState
                {
                    StartRow = startRow,
                    EndRow = endRow,
                    Duration = duration,
                    Level = startRow
                };
            }

            return room;
        }

        /// 推进房间状态（只推进 Elapsed 与水位，不碰玩家）。
        /// 水位规则：Awake == false 时不涨；Awake 后从该时刻起匀速上升，Duration 秒到 EndRow。
        public static void Update(RoomInstance room, float dt)
        {
            if (room == null) return;
            var step = !float.IsNaN(dt) && !float.IsInfinity(dt) && dt > 0f ? dt : 0f;
            if (room.Type == "wick" && room.Awake && room.RockLanes?.Count > 0 && !room.RockStart.HasValue)
                room.RockStart = room.Elapsed;
            room.Elapsed += step;

            var w = room.Water;
            if (w == null) return;
            if (!room.Awake)
            {
                w.Level = w.StartRow;
                return;
            }
            if (!room.WaterStart.HasValue)
            {
                // 第一次在 Awake 状态下推进：水从这一帧之前开始涨
                room.WaterStart = room.Elapsed - step;
            }
            var dur = w.Duration > 0f ? w.Duration : 1f;
            var p = (room.Elapsed - room.WaterStart.Value) / dur;
            if (p < 0f) p = 0f;
            if (p > 1f) p = 1f;
            w.Level = w.StartRow + (w.EndRow - w.StartRow) * p;
        }

        /// 当前时刻各落石道上的石头（渲染提示与危险判定共用）。
        /// 每块石头：周期内前 RockTelegraph 秒为前兆（Falling = false，位于顶行 Ty = 1），
        /// 之后匀速从顶行落到倒数第二行（Ty 可为小数），到周期末落地消失、下一块进入前兆。
        public static IReadOnlyList<FallingRock> RocksAt(RoomInstance room, float t)
        {
            var result = new List<FallingRock>();
            if (room == null || room.RockLanes == null || room.RockLanes.Count == 0) return result;
            var wakeRock = room.Type == "wick";
            if (wakeRock && !room.Awake) return result;

            var time = float.IsNaN(t) || float.IsInfinity(t) ? room.Elapsed : t;
            if (wakeRock) time -= room.RockStart ?? room.Elapsed;
            const int top = 1;
            var bottom = room.H - 2;
            for (var i = 0; i < room.RockLanes.Count; i++)
            {
                var lane = room.RockLanes[i];
                if (lane == null || !(lane.Period > 0f)) continue;
                var period = (double)lane.Period;
                var phase = (double)lane.Phase;
                var rel = time - phase;
                if (wakeRock && rel < 0.0) continue;
                var cycle = (int)Math.Floor(rel / period);
                var u = rel - cycle * period; // 周期内相位 [0, period)
                var id = unchecked(i * 100000 + cycle);

                if (u < Tuning.RockTelegraph)
                {
                    result.Add(new FallingRock
                    {
                        Tx = lane.Tx,
                        Ty = top,
                        LaneIndex = i,
                        Id = id,
                        Falling = false
                    });
                }
                else
                {
                    var fallTime = period - Tuning.RockTelegraph;
                    if (fallTime <= 0.0) continue;
                    var p = (u - Tuning.RockTelegraph) / fallTime;
                    if (p >= 1.0) continue; // 落地消失
                    result.Add(new FallingRock
                    {
                        Tx = lane.Tx,
                        Ty = (float)(top + (bottom - top) * p),
                        LaneIndex = i,
                        Id = id,
                        Falling = true
                    });
                }
            }
            return result;
        }

        /// 玩家与房间危险相交判定：返回 "rock" | "water" | null。
        /// 落石：只有 Falling 且与玩家 AABB 相交才命中，同一块石头只命中一次。
        /// 水：房间已醒且玩家中心所在行低于水位线（行号更大 = 更靠下）即被淹。
        public static string HazardAt(RoomInstance room, PlayerBody player)
        {
            if (room == null || player == null) return null;

            var rocks = RocksAt(room, room.Elapsed);
            for (var i = 0; i < rocks.Count; i++)
            {
                var r = rocks[i];
                if (!r.Falling) continue;
                var rx = r.Tx * Tuning.Tile;
                var ry = r.Ty * Tuning.Tile;
                if (player.X < rx + Tuning.Tile && player.X + player.W > rx &&
                    player.Y < ry + Tuning.Tile && player.Y + player.H > ry)
                {
                    if (!room.HitRockIds.Contains(r.Id))
                    {
                        room.HitRockIds.Add(r.Id);
                        return "rock";
                    }
                }
            }

            var w = room.Water;
            if (w != null && room.Awake)
            {
                var centerRow = (player.Y + player.H / 2f) / Tuning.Tile;
                if (centerRow > w.Level) return "water";
            }
            return null;
        }

        /// 暗处物品（Hidden）只有大光圈（灯油 >= OilMax - 1）可见；已拿走的不可见。
        public static bool IsPickupVisible(Pickup pickup, int oil)
        {
            if (pickup == null) return false;
            if (pickup.Taken) return false;
            if (!pickup.Hidden) return true;
            return oil >= Tuning.OilMax - 1;
        }
    }
}
