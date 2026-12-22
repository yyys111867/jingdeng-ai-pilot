// B 组世界层测试：布局可达性、灯芯必经、房间构建、层级编排、三套房间系统、物理。

using System;
using System.Collections.Generic;
using System.Text;
using JingDeng.Core;
using NUnit.Framework;

namespace JingDeng.Core.Tests
{
    [TestFixture]
    public class WorldTests
    {
        // —— 可达性搜索（2 格高身体模型，与真实物理的 12×22 碰撞盒一致）——
        // 玩家身体占 (x,y) 与 (x,y-1) 两格：y 是脚所在格，y-1 是头所在格；两格都必须是空气
        // （非 # 非 =；H 是空气可占；blockW 时 W 视作 #）。= 是可站立 / 可从下方穿过的单向平台；H 是可攀爬梯子。
        // 站立支撑：下方是 # / = / H。可从支撑格（或梯子上）向上跳最多 3 格，逐格检查 ty 与 ty-1：
        // = 仍可自下穿过（不可停留），# 挡住；左右走 / 下落 / 爬梯 / 跳跃都要满足新位置的 2 格净空。
        private static HashSet<int> Reachable(Layout layout, bool blockW)
        {
            var w = layout.W;
            var h = layout.H;
            var rows = layout.Tiles;

            char Tile(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return '#';
                var ch = rows[y][x];
                if (blockW && ch == 'W') return '#';
                return ch;
            }
            bool IsAir(int x, int y)
            {
                var c = Tile(x, y);
                return c != '#' && c != '=';
            }
            bool IsSupport(int x, int y)
            {
                var c = Tile(x, y);
                return c == '#' || c == '=' || c == 'H';
            }
            // 2 格高身体在 (x,y) 的净空：脚格 (x,y) 与头格 (x,y-1) 都是空气。
            bool Clear(int x, int y)
            {
                return IsAir(x, y) && IsAir(x, y - 1);
            }

            var start = FindChar(layout, 'P')[0];
            var seen = new HashSet<int> { start.Ty * w + start.Tx };
            var queue = new Queue<GridPos>();
            queue.Enqueue(start);

            void Push(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return;
                if (!Clear(x, y)) return;
                var k = y * w + x;
                if (seen.Add(k)) queue.Enqueue(new GridPos(x, y));
            }

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                int x = cur.Tx, y = cur.Ty;
                // 左右走：新列的脚格与头格都要有净空
                Push(x - 1, y);
                Push(x + 1, y);
                // 下落 / 沿梯下：新位置的脚格与头格（原脚格）都要有净空
                Push(x, y + 1);
                // 爬梯向上
                if (Tile(x, y) == 'H')
                {
                    Push(x, y - 1);
                }
                else if (Tile(x, y - 1) == 'H')
                {
                    Push(x, y - 1);
                }
                // 跳跃（站立或梯子上，最多上升 3 格）：逐格检查 ty 与 ty-1
                if (IsSupport(x, y + 1) || Tile(x, y) == 'H')
                {
                    for (var k = 1; k <= 3; k++)
                    {
                        var ty = y - k;
                        if (ty - 1 < 0) break; // 头格必须在房内
                        var c = Tile(x, ty);
                        var above = Tile(x, ty - 1);
                        if (c == '#' || above == '#') break;    // 实心挡住（脚或头撞墙）
                        if (c == '=' || above == '=') continue; // 单向平台：从下方穿过，不可停留
                        Push(x, ty);
                    }
                }
            }
            return seen;
        }

        private static List<GridPos> FindChar(Layout layout, char ch)
        {
            var list = new List<GridPos>();
            for (var y = 0; y < layout.H; y++)
            {
                for (var x = 0; x < layout.W; x++)
                {
                    if (layout.Tiles[y][x] == ch) list.Add(new GridPos(x, y));
                }
            }
            return list;
        }

        private static Layout LayoutById(string id)
        {
            foreach (var l in Rooms.Layouts)
            {
                if (l.Id == id) return l;
            }
            return null;
        }

        private static string ProjectRoom(RoomInstance r)
        {
            var sb = new StringBuilder();
            sb.Append(r.LayoutId).Append('|').Append(r.Type).Append('|').Append(r.Wake ?? "-").Append('|')
                .Append(r.Index).Append('|').Append(r.LevelIndex).Append('|')
                .Append(r.W).Append('x').Append(r.H).Append('|')
                .Append(r.Spawn.Tx).Append(',').Append(r.Spawn.Ty).Append('|')
                .Append(r.Exit.Tx).Append(',').Append(r.Exit.Ty).Append('|')
                .Append(r.Awake).Append('|');
            foreach (var p in r.Pickups)
            {
                sb.Append(p.Item.Id).Append('@').Append(p.Tx).Append(',').Append(p.Ty)
                    .Append(p.Hidden ? "H" : "N").Append(p.Taken ? "T" : "F").Append(';');
            }
            sb.Append('|');
            if (r.Wick != null)
            {
                sb.Append(r.Wick.Item.Id).Append('@').Append(r.Wick.Tx).Append(',').Append(r.Wick.Ty).Append(r.Wick.Taken);
            }
            sb.Append('|');
            foreach (var l in r.RockLanes)
            {
                sb.Append(l.Tx).Append(':').Append(l.Period.ToString("R")).Append(':').Append(l.Phase.ToString("R")).Append(';');
            }
            sb.Append('|');
            if (r.Water != null)
            {
                sb.Append(r.Water.StartRow).Append(',').Append(r.Water.EndRow).Append(',')
                    .Append(r.Water.Duration.ToString("R")).Append(',').Append(r.Water.Level.ToString("R"));
            }
            return sb.ToString();
        }

        private static string ProjectPlan(LevelPlan plan)
        {
            var sb = new StringBuilder();
            sb.Append(plan.LevelIndex).Append('|').Append(plan.HasWick).Append('|');
            foreach (var r in plan.Rooms) sb.Append(ProjectRoom(r)).Append("\n");
            return sb.ToString();
        }

        // ———————————————————————————————————————————————
        // 1. 布局结构
        // ———————————————————————————————————————————————

        [Test]
        public void 布局清单_旧物屋三张_落石廊_水屋_灯芯房两张()
        {
            Assert.AreEqual(7, Rooms.Layouts.Count);
            int relic = 0, rock = 0, water = 0, wick = 0;
            foreach (var l in Rooms.Layouts)
            {
                if (l.Kind == "relic") relic++;
                else if (l.Kind == "rock") rock++;
                else if (l.Kind == "water") water++;
                else if (l.Kind == "wick") wick++;
            }
            Assert.AreEqual(3, relic);
            Assert.AreEqual(1, rock);
            Assert.AreEqual(1, water);
            Assert.AreEqual(2, wick);
            foreach (var id in new[] { "relic_a", "relic_b", "relic_bottom", "rock_a", "water_a", "wick_a", "wick_b" })
            {
                Assert.IsNotNull(LayoutById(id), "缺少布局 " + id);
            }
        }

        [Test]
        public void 布局尺寸与封闭边界()
        {
            foreach (var l in Rooms.Layouts)
            {
                Assert.AreEqual(l.H, l.Tiles.Length, l.Id + " 行数与 h 不一致");
                for (var y = 0; y < l.H; y++)
                {
                    Assert.AreEqual(l.W, l.Tiles[y].Length, l.Id + " 第 " + y + " 行宽度与 w 不一致");
                }
                for (var x = 0; x < l.W; x++)
                {
                    Assert.AreEqual('#', l.Tiles[0][x], l.Id + " 顶边未封闭 x=" + x);
                    Assert.AreEqual('#', l.Tiles[l.H - 1][x], l.Id + " 底边未封闭 x=" + x);
                }
                for (var y = 0; y < l.H; y++)
                {
                    Assert.AreEqual('#', l.Tiles[y][0], l.Id + " 左边未封闭 y=" + y);
                    Assert.AreEqual('#', l.Tiles[y][l.W - 1], l.Id + " 右边未封闭 y=" + y);
                }
                if (l.Kind == "wick")
                {
                    Assert.IsTrue(l.W >= 24 && l.W <= 30, l.Id + " 宽度");
                    Assert.IsTrue(l.H >= 12 && l.H <= 14, l.Id + " 高度");
                }
                else
                {
                    Assert.IsTrue(l.W >= 28 && l.W <= 40, l.Id + " 宽度");
                    Assert.IsTrue(l.H >= 16 && l.H <= 22, l.Id + " 高度");
                }
                Assert.AreEqual(1, FindChar(l, 'P').Count, l.Id + " 应恰有一个 P");
                Assert.AreEqual(1, FindChar(l, 'E').Count, l.Id + " 应恰有一个 E");
                Assert.IsTrue(FindChar(l, 'o').Count >= 1, l.Id + " 至少一个物品位");
                Assert.AreEqual(1, FindChar(l, 'D').Count, l.Id + " 恰有一个暗处物品位");
                if (l.Kind == "wick")
                {
                    Assert.AreEqual(1, FindChar(l, 'W').Count, l.Id + " 恰有一个 W");
                    Assert.AreEqual(1, FindChar(l, 'T').Count, l.Id + " 恰有一个用具位");
                    Assert.IsTrue(FindChar(l, 'R').Count >= Tuning.RockLanesMin, l.Id + " 应有足够落石落点");
                }
                else
                {
                    Assert.AreEqual(0, FindChar(l, 'W').Count, l.Id + " 不应有 W");
                    Assert.AreEqual(1, FindChar(l, 'T').Count, l.Id + " 恰有一个用具位");
                }
                if (l.Kind == "rock")
                {
                    Assert.IsTrue(FindChar(l, 'R').Count >= Tuning.RockLanesMin, l.Id + " 应有足够落石落点");
                }
            }
        }

        [Test]
        public void 每个布局_P可达E且所有物品位都在可达处()
        {
            foreach (var l in Rooms.Layouts)
            {
                var seen = Reachable(l, false);
                var exit = FindChar(l, 'E')[0];
                Assert.IsTrue(seen.Contains(exit.Ty * l.W + exit.Tx), l.Id + " 的 E 从 P 不可达");
                foreach (var ch in new[] { 'o', 'D', 'T', 'W' })
                {
                    foreach (var p in FindChar(l, ch))
                    {
                        Assert.IsTrue(seen.Contains(p.Ty * l.W + p.Tx),
                            l.Id + " 的 " + ch + "(" + p.Tx + "," + p.Ty + ") 不可达");
                    }
                }
            }
        }

        [Test]
        public void 灯芯必经_灯芯房把W当墙后P不可达E()
        {
            var wickCount = 0;
            foreach (var l in Rooms.Layouts)
            {
                if (l.Kind != "wick") continue;
                wickCount++;
                var exit = FindChar(l, 'E')[0];
                var open = Reachable(l, false);
                Assert.IsTrue(open.Contains(exit.Ty * l.W + exit.Tx), l.Id + " 不挡 W 时 E 应可达");
                var blocked = Reachable(l, true);
                Assert.IsFalse(blocked.Contains(exit.Ty * l.W + exit.Tx), l.Id + " 把 W 当墙后 E 仍可达，不是必经");
            }
            Assert.AreEqual(2, wickCount, "应有两张灯芯房布局");
        }

        // ———————————————————————————————————————————————
        // 2. Rooms.Build 与房间系统
        // ———————————————————————————————————————————————

        [Test]
        public void Build_返回契约字段与默认状态()
        {
            var room = Rooms.Build(
                new RoomSpec { LayoutId = "relic_a", Type = "relic", Wake = null, Index = 0 },
                new RoomContext { LevelIndex = 0, Rng = new Rng(3), Save = new SaveData() });
            Assert.AreEqual("relic", room.Type);
            Assert.IsNull(room.Wake);
            Assert.AreEqual(0, room.LevelIndex);
            Assert.AreEqual(0, room.Index);
            Assert.AreEqual("relic_a", room.LayoutId);
            Assert.AreEqual(32, room.W);
            Assert.AreEqual(18, room.H);
            Assert.AreEqual(18, room.Tiles.Length);
            Assert.AreEqual(2, room.Spawn.Tx);
            Assert.AreEqual(16, room.Spawn.Ty);
            Assert.AreEqual(29, room.Exit.Tx);
            Assert.AreEqual(16, room.Exit.Ty);
            Assert.IsNotNull(room.Pickups);
            Assert.IsNull(room.Wick);
            Assert.AreEqual(0, room.Drops.Count);
            Assert.AreEqual(0, room.RockLanes.Count);
            Assert.IsNull(room.Water);
            Assert.IsTrue(room.Awake);
            Assert.AreEqual(0f, room.Elapsed);
            foreach (var p in room.Pickups)
            {
                Assert.IsNotNull(p.Item.Id);
                Assert.IsFalse(p.Taken);
            }
        }

        [Test]
        public void Build_未知布局抛异常()
        {
            var ex = Assert.Throws<ArgumentException>(() =>
                Rooms.Build(new RoomSpec { LayoutId = "nope" }, new RoomContext { Rng = new Rng(1), Save = new SaveData() }));
            StringAssert.Contains("未知布局", ex.Message);
        }

        [Test]
        public void 旧物屋_无危险无灯芯()
        {
            var room = Rooms.Build(
                new RoomSpec { LayoutId = "relic_b", Type = "relic", Wake = null, Index = 0 },
                new RoomContext { LevelIndex = 1, Rng = new Rng(5), Save = new SaveData() });
            Assert.IsNull(room.Wake);
            Assert.IsNull(room.Wick);
            Assert.AreEqual(0, room.RockLanes.Count);
            Assert.IsNull(room.Water);
            var relics = new List<string>();
            foreach (var p in room.Pickups)
            {
                if (p.Item.Kind == ItemKind.Relic) relics.Add(p.Item.Id);
                Assert.IsTrue(p.Item.Kind == ItemKind.Relic || p.Item.Kind == ItemKind.Tool);
                if (p.Item.Kind == ItemKind.Tool) Assert.AreEqual("oil_pot", p.Item.Id);
            }
            CollectionAssert.AreEquivalent(new[] { "tea_tin", "scissors" }, relics);
        }

        [Test]
        public void 灯芯房_醒水与醒落石()
        {
            var waterRoom = Rooms.Build(
                new RoomSpec { LayoutId = "wick_a", Type = "wick", Wake = "water", Index = 2 },
                new RoomContext { LevelIndex = 0, Rng = new Rng(7), Save = new SaveData() });
            var layoutA = LayoutById("wick_a");
            var wPos = FindChar(layoutA, 'W')[0];
            Assert.AreEqual("wick", waterRoom.Type);
            Assert.AreEqual("water", waterRoom.Wake);
            Assert.IsFalse(waterRoom.Awake);
            Assert.IsNotNull(waterRoom.Wick);
            Assert.AreEqual(ItemCatalog.WickByLevel(0), waterRoom.Wick.Item.Id);
            Assert.AreEqual(ItemKind.Wick, waterRoom.Wick.Item.Kind);
            Assert.AreEqual(2, waterRoom.Wick.Item.Size);
            Assert.AreEqual(wPos.Tx, waterRoom.Wick.Tx);
            Assert.AreEqual(wPos.Ty, waterRoom.Wick.Ty);
            Assert.IsFalse(waterRoom.Wick.Taken);
            Assert.AreEqual(0, waterRoom.RockLanes.Count);
            Assert.IsNotNull(waterRoom.Water);
            Assert.AreEqual(Tuning.WaterClose[0] * Tuning.WickWakeCloseRatio, waterRoom.Water.Duration, 1e-5f);
            Assert.AreEqual(waterRoom.H - 1, waterRoom.Water.StartRow);
            Assert.AreEqual(1, waterRoom.Water.EndRow);
            Assert.AreEqual(waterRoom.Water.StartRow, waterRoom.Water.Level);
            foreach (var p in waterRoom.Pickups)
            {
                Assert.AreNotEqual(ItemKind.Tool, p.Item.Kind, "灯芯房不刷用具");
                Assert.AreNotEqual(ItemKind.Wick, p.Item.Kind, "灯芯不放 pickups");
            }

            var rockRoom = Rooms.Build(
                new RoomSpec { LayoutId = "wick_b", Type = "wick", Wake = "rock", Index = 2 },
                new RoomContext { LevelIndex = 1, Rng = new Rng(8), Save = new SaveData() });
            Assert.IsNull(rockRoom.Water);
            Assert.IsTrue(rockRoom.RockLanes.Count >= Tuning.RockLanesMin && rockRoom.RockLanes.Count <= Tuning.RockLanesMax);
            Assert.AreEqual(ItemCatalog.WickByLevel(1), rockRoom.Wick.Item.Id);
            foreach (var p in rockRoom.Pickups)
            {
                Assert.AreNotEqual(ItemKind.Tool, p.Item.Kind, "灯芯房不刷用具");
            }
        }

        // ———————————————————————————————————————————————
        // 3. Levels 编排
        // ———————————————————————————————————————————————

        [Test]
        public void Levels_三层与RoomCount()
        {
            Assert.AreEqual(Tuning.LevelCount, Levels.All.Count);
            Assert.AreEqual("shallow", Levels.All[0].Id);
            Assert.AreEqual("暗河", Levels.All[1].Name);
            Assert.AreEqual("bottom", Levels.All[2].Id);
            CollectionAssert.AreEqual(new[] { "relic", "rock" }, Levels.All[0].Pool);
            CollectionAssert.AreEqual(new[] { "rock", "water" }, Levels.All[0].Wake);
            CollectionAssert.AreEqual(new[] { "relic", "water" }, Levels.All[1].Pool);
            CollectionAssert.AreEqual(new[] { "water", "rock" }, Levels.All[1].Wake);
            CollectionAssert.AreEqual(new[] { "relic", "water" }, Levels.All[2].Pool);
            CollectionAssert.AreEqual(new[] { "water", "rock" }, Levels.All[2].Wake);
            Assert.AreEqual(1.0f, Levels.All[0].Speed);
            Assert.AreEqual(1.25f, Levels.All[1].Speed);
            Assert.AreEqual(1.5f, Levels.All[2].Speed);
            Assert.AreEqual(3, Levels.RoomCount(0));
            Assert.AreEqual(3, Levels.RoomCount(1));
            Assert.AreEqual(3, Levels.RoomCount(2));
            Assert.AreEqual(0, Levels.RoomCount(-1));
            Assert.AreEqual(0, Levels.RoomCount(9));
        }

        [Test]
        public void PlanTrip_三层固定顺序与布局()
        {
            var save = new SaveData();
            foreach (var seed in new[] { 1, 42, 20261216 })
            {
                var plan = Levels.PlanTrip(save, seed, false);
                Assert.AreEqual(seed, plan.Seed);
                Assert.AreEqual(3, plan.Levels.Count);
                var shallow = plan.Levels[0];
                var dark = plan.Levels[1];
                var bottom = plan.Levels[2];

                Assert.AreEqual(0, shallow.LevelIndex);
                Assert.AreEqual(3, shallow.Rooms.Count);
                Assert.AreEqual("relic", shallow.Rooms[0].Type);
                Assert.AreEqual("rock", shallow.Rooms[1].Type);
                Assert.AreEqual("wick", shallow.Rooms[2].Type);
                Assert.AreEqual("relic_a", shallow.Rooms[0].LayoutId);
                Assert.AreEqual("rock_a", shallow.Rooms[1].LayoutId);
                Assert.AreEqual("wick_a", shallow.Rooms[2].LayoutId);
                Assert.AreEqual("water", shallow.Rooms[2].Wake);
                Assert.AreEqual("wick_0", shallow.Rooms[2].Wick.Item.Id);
                Assert.IsTrue(shallow.HasWick);
                Assert.IsTrue(shallow.Rooms[1].RockLanes.Count >= Tuning.RockLanesMin &&
                              shallow.Rooms[1].RockLanes.Count <= Tuning.RockLanesMax);
                Assert.IsNull(shallow.Rooms[1].Water);

                Assert.AreEqual(1, dark.LevelIndex);
                Assert.AreEqual(3, dark.Rooms.Count);
                Assert.AreEqual("relic", dark.Rooms[0].Type);
                Assert.AreEqual("water", dark.Rooms[1].Type);
                Assert.AreEqual("wick", dark.Rooms[2].Type);
                Assert.AreEqual("relic_b", dark.Rooms[0].LayoutId);
                Assert.AreEqual("water_a", dark.Rooms[1].LayoutId);
                Assert.AreEqual("wick_b", dark.Rooms[2].LayoutId);
                Assert.IsTrue(dark.Rooms[2].Wake == "water" || dark.Rooms[2].Wake == "rock");
                Assert.AreEqual("wick_1", dark.Rooms[2].Wick.Item.Id);
                Assert.IsTrue(dark.HasWick);
                Assert.IsNotNull(dark.Rooms[1].Water);
                Assert.AreEqual(Tuning.WaterClose[1], dark.Rooms[1].Water.Duration, 1e-5f);
                Assert.IsTrue(dark.Rooms[1].Awake);

                Assert.AreEqual(2, bottom.LevelIndex);
                Assert.AreEqual(3, bottom.Rooms.Count);
                Assert.AreEqual("relic", bottom.Rooms[0].Type);
                Assert.AreEqual("relic_bottom", bottom.Rooms[0].LayoutId);
                Assert.IsNull(bottom.Rooms[0].Wick);
                Assert.AreEqual("water", bottom.Rooms[1].Type);
                Assert.AreEqual("water_a", bottom.Rooms[1].LayoutId);
                Assert.AreEqual(Tuning.WaterClose[2], bottom.Rooms[1].Water.Duration, 1e-5f);
                Assert.AreEqual("wick", bottom.Rooms[2].Type);
                CollectionAssert.Contains(new[] { "wick_a", "wick_b" }, bottom.Rooms[2].LayoutId);
                CollectionAssert.Contains(new[] { "water", "rock" }, bottom.Rooms[2].Wake);
                Assert.AreEqual("wick_2", bottom.Rooms[2].Wick.Item.Id);
                Assert.IsTrue(bottom.HasWick);
            }
        }

        [Test]
        public void 暗河灯芯房醒法随种子在water与rock之间变化()
        {
            var save = new SaveData();
            var seen = new HashSet<string>();
            for (var seed = 1; seed <= 60; seed++)
            {
                var plan = Levels.PlanTrip(save, seed, false);
                var room = plan.Levels[1].Rooms[2];
                var wake = room.Wake;
                seen.Add(wake);
                if (wake == "water")
                {
                    Assert.IsNotNull(room.Water);
                    Assert.AreEqual(0, room.RockLanes.Count);
                    Assert.AreEqual(Tuning.WaterClose[1] * Tuning.WickWakeCloseRatio, room.Water.Duration, 1e-5f);
                }
                else
                {
                    Assert.IsTrue(room.RockLanes.Count >= Tuning.RockLanesMin);
                    Assert.IsNull(room.Water);
                }
            }
            CollectionAssert.AreEquivalent(new[] { "water", "rock" }, seen);
        }

        [Test]
        public void 井底灯芯房两种布局和醒法都能生成()
        {
            var save = new SaveData();
            var layouts = new HashSet<string>();
            var wakes = new HashSet<string>();
            for (var seed = 1; seed <= 60; seed++)
            {
                var room = Levels.PlanTrip(save, seed, false).Levels[2].Rooms[2];
                layouts.Add(room.LayoutId);
                wakes.Add(room.Wake);
                if (room.Wake == "water")
                {
                    Assert.AreEqual(Tuning.WaterClose[2] * Tuning.WickWakeCloseRatio, room.Water.Duration, 1e-5f);
                    Assert.IsEmpty(room.RockLanes);
                }
                else
                {
                    Assert.IsNull(room.Water);
                    Assert.That(room.RockLanes.Count, Is.InRange(Tuning.RockLanesMin, Tuning.RockLanesMax));
                    foreach (var lane in room.RockLanes) Assert.AreEqual(Tuning.RockPeriod[2], lane.Period);
                }
            }
            CollectionAssert.AreEquivalent(new[] { "wick_a", "wick_b" }, layouts);
            CollectionAssert.AreEquivalent(new[] { "water", "rock" }, wakes);
        }

        [Test]
        public void 同一种子两次PlanTrip结果一致()
        {
            foreach (var seed in new[] { 1, 777, 20261216 })
            {
                var save = new SaveData();
                var a = Levels.PlanTrip(save, seed, false);
                var b = Levels.PlanTrip(save, seed, false);
                for (var li = 0; li < Tuning.LevelCount; li++)
                {
                    Assert.AreEqual(ProjectPlan(a.Levels[li]), ProjectPlan(b.Levels[li]), "seed=" + seed + " level=" + li);
                }
            }
            var s2 = new SaveData();
            var p1 = Levels.PlanLevel(s2, new Rng(99), 1, false);
            var p2 = Levels.PlanLevel(s2, new Rng(99), 1, false);
            Assert.AreEqual(ProjectPlan(p1), ProjectPlan(p2));
        }

        [Test]
        public void 已入架旧物不再刷()
        {
            var save = new SaveData();
            save.Shelf.Add("cup_half");
            for (var seed = 1; seed <= 20; seed++)
            {
                var plan = Levels.PlanTrip(save, seed, false);
                var ids = new List<string>();
                foreach (var r in plan.Levels[0].Rooms)
                {
                    foreach (var p in r.Pickups) ids.Add(p.Item.Id);
                }
                Assert.IsFalse(ids.Contains("cup_half"), "已入架的 cup_half 不应再出现");
                var saucerCount = 0;
                foreach (var id in ids) if (id == "saucer") saucerCount++;
                Assert.AreEqual(1, saucerCount, "未入架的 saucer 仍应出现 1 件");
            }

            var full = new SaveData();
            for (var li = 0; li < Tuning.LevelCount; li++) full.Shelf.AddRange(ItemCatalog.RelicsByLevel(li));
            var fullPlan = Levels.PlanTrip(full, 7, false);
            foreach (var level in fullPlan.Levels)
            {
                foreach (var room in level.Rooms)
                {
                    foreach (var p in room.Pickups)
                    {
                        Assert.AreNotEqual(ItemKind.Relic, p.Item.Kind, "全部入架后不应刷旧物");
                    }
                }
            }
        }

        [Test]
        public void 已带回灯芯的层_不刷灯芯_灯芯房按普通旧物屋处理()
        {
            var save = new SaveData();
            save.WickDelivered[0] = true;
            save.WickDelivered[1] = true;
            save.WickDelivered[2] = true;
            for (var seed = 1; seed <= 25; seed++)
            {
                var plan = Levels.PlanTrip(save, seed, false);
                var shallow = plan.Levels[0];
                var dark = plan.Levels[1];
                var bottom = plan.Levels[2];
                foreach (var level in plan.Levels)
                {
                    Assert.IsFalse(level.HasWick);
                    var last = level.Rooms[2];
                    Assert.AreEqual("relic", last.Type);
                    Assert.IsNull(last.Wake);
                    Assert.IsNull(last.Wick);
                    Assert.AreEqual(0, last.RockLanes.Count);
                    Assert.IsNull(last.Water);
                    Assert.IsTrue(last.Awake);
                    var toolCount = 0;
                    foreach (var p in last.Pickups)
                    {
                        Assert.AreNotEqual(ItemKind.Wick, p.Item.Kind);
                        if (p.Item.Kind == ItemKind.Tool) toolCount++;
                    }
                    Assert.IsTrue(toolCount <= 1, "按旧物屋处理时用具最多一件");
                }
                // 灯芯房保留原布局
                Assert.AreEqual("wick_a", shallow.Rooms[2].LayoutId);
                Assert.AreEqual("wick_b", dark.Rooms[2].LayoutId);
                // 已入架层里灯芯房照旧物屋规则刷未入架旧物
                var shallowRelics = new List<string>();
                foreach (var r in shallow.Rooms)
                    foreach (var p in r.Pickups)
                        if (p.Item.Kind == ItemKind.Relic) shallowRelics.Add(p.Item.Id);
                CollectionAssert.AreEquivalent(new[] { "cup_half", "saucer", "spool" }, shallowRelics);
                var active = Levels.PlanTrip(new SaveData(), seed, false);
                Assert.AreEqual(active.Levels[2].Rooms[2].LayoutId, bottom.Rooms[2].LayoutId);
            }

            // 只带回浅井灯芯：浅井灯芯房按旧物屋处理，暗河仍刷灯芯
            var half = new SaveData();
            half.WickDelivered[0] = true;
            var halfPlan = Levels.PlanTrip(half, 3, false);
            Assert.IsFalse(halfPlan.Levels[0].HasWick);
            Assert.AreEqual("relic", halfPlan.Levels[0].Rooms[2].Type);
            Assert.IsNull(halfPlan.Levels[0].Rooms[2].Wick);
            Assert.IsTrue(halfPlan.Levels[1].HasWick);
            Assert.AreEqual("wick", halfPlan.Levels[1].Rooms[2].Type);
            Assert.AreEqual("wick_1", halfPlan.Levels[1].Rooms[2].Wick.Item.Id);
            Assert.IsTrue(halfPlan.Levels[2].HasWick);
            Assert.AreEqual("wick_2", halfPlan.Levels[2].Rooms[2].Wick.Item.Id);
        }

        [Test]
        public void FirstTrip_浅井旧物屋固定两件小旧物加一只油壶()
        {
            var save = new SaveData();
            foreach (var seed in new[] { 1, 2, 12345, 987654 })
            {
                var plan = Levels.PlanTrip(save, seed, true);
                var shallow = plan.Levels[0];
                var relicRoom = shallow.Rooms[0];
                Assert.AreEqual("relic_a", relicRoom.LayoutId);
                var ids = new List<string>();
                foreach (var p in relicRoom.Pickups)
                {
                    ids.Add(p.Item.Id);
                    if (p.Item.Kind == ItemKind.Relic) Assert.AreEqual(1, p.Item.Size, "两件都是小旧物");
                }
                ids.Sort();
                CollectionAssert.AreEqual(new[] { "cup_half", "oil_pot", "saucer" }, ids);

                Pickup saucer = null, cup = null, pot = null;
                foreach (var p in relicRoom.Pickups)
                {
                    if (p.Item.Id == "saucer") saucer = p;
                    else if (p.Item.Id == "cup_half") cup = p;
                    else if (p.Item.Id == "oil_pot") pot = p;
                }
                var layout = LayoutById("relic_a");
                Assert.IsTrue(saucer.Hidden, "saucer 在暗处位");
                Assert.IsFalse(cup.Hidden);
                Assert.IsFalse(pot.Hidden);
                Assert.IsNotNull(pot);
                Assert.AreEqual(ItemKind.Tool, pot.Item.Kind);
                Assert.AreEqual('T', layout.Tiles[pot.Ty][pot.Tx]);
                Assert.AreEqual('D', layout.Tiles[saucer.Ty][saucer.Tx]);
                Assert.AreEqual('o', layout.Tiles[cup.Ty][cup.Tx]);
                // 落石廊与灯芯房不刷别的
                Assert.AreEqual(0, shallow.Rooms[1].Pickups.Count);
                Assert.AreEqual(0, shallow.Rooms[2].Pickups.Count);
                Assert.IsNotNull(shallow.Rooms[2].Wick, "灯芯房仍有灯芯");
                // 首趟浅井引导不改变井底的普通生成。
                Pickup bottomBig = null;
                foreach (var room in plan.Levels[2].Rooms)
                    foreach (var p in room.Pickups)
                        if (p.Item.Id == "tray_wood") bottomBig = p;
                Assert.IsNotNull(bottomBig);
                Assert.AreEqual(2, bottomBig.Item.Size);
            }
            // 不同种子下浅井旧物屋的物品位完全一致
            var pa = Levels.PlanTrip(save, 1, true).Levels[0].Rooms[0];
            var pb = Levels.PlanTrip(save, 999, true).Levels[0].Rooms[0];
            Assert.AreEqual(ProjectRoom(pa), ProjectRoom(pb));
        }

        [Test]
        public void 旧物上限与分布_每层最多三件_不重复_分布在不同房间_旧物屋最多两件()
        {
            var save = new SaveData();
            for (var seed = 1; seed <= 80; seed++)
            {
                var plan = Levels.PlanTrip(save, seed, false);
                for (var li = 0; li < Tuning.LevelCount; li++)
                {
                    var rooms = plan.Levels[li].Rooms;
                    var allRelics = new List<string>();
                    var roomsWithRelics = 0;
                    foreach (var room in rooms)
                    {
                        var relicCount = 0;
                        foreach (var p in room.Pickups)
                        {
                            if (p.Item.Kind != ItemKind.Relic) continue;
                            relicCount++;
                            allRelics.Add(p.Item.Id);
                        }
                        var isOldRoom = room.Type == "relic";
                        Assert.IsTrue(relicCount <= (isOldRoom ? 2 : 1),
                            "单房旧物超限：" + room.LayoutId + " " + relicCount);
                        if (relicCount > 0) roomsWithRelics++;
                    }
                    Assert.IsTrue(allRelics.Count <= Tuning.RelicsPerLevelMax);
                    Assert.AreEqual(allRelics.Count, new HashSet<string>(allRelics).Count, "同层旧物不应重复");
                    Assert.AreEqual(allRelics.Count, roomsWithRelics, "旧物应分布在不同的房间");
                    Assert.AreEqual(3, allRelics.Count);
                    foreach (var id in allRelics) Assert.AreEqual(li, ItemCatalog.All[id].Level, id);
                }
            }
        }

        [Test]
        public void 十二件旧物都能在所属层生成()
        {
            for (var li = 0; li < Tuning.LevelCount; li++)
            {
                var ids = ItemCatalog.RelicsByLevel(li);
                foreach (var missing in ids)
                {
                    var save = new SaveData();
                    foreach (var id in ids)
                        if (id != missing) save.Shelf.Add(id);
                    var plan = Levels.PlanTrip(save, 7, false).Levels[li];
                    var relics = new List<string>();
                    foreach (var room in plan.Rooms)
                        foreach (var pickup in room.Pickups)
                            if (pickup.Item.Kind == ItemKind.Relic) relics.Add(pickup.Item.Id);
                    CollectionAssert.AreEqual(new[] { missing }, relics);
                }
            }
        }

        [Test]
        public void 用具规则_普通房按概率刷_灯芯房不刷_已入架层灯芯房用具位照常()
        {
            var save = new SaveData();
            var withTool = 0;
            var withoutTool = 0;
            for (var seed = 1; seed <= 120; seed++)
            {
                var plan = Levels.PlanTrip(save, seed, false);
                foreach (var level in plan.Levels)
                {
                    foreach (var room in level.Rooms)
                    {
                        var tools = 0;
                        foreach (var p in room.Pickups)
                        {
                            if (p.Item.Kind == ItemKind.Tool)
                            {
                                tools++;
                                Assert.AreEqual("oil_pot", p.Item.Id);
                                var layout = LayoutById(room.LayoutId);
                                Assert.AreEqual('T', layout.Tiles[p.Ty][p.Tx]);
                            }
                        }
                        Assert.IsTrue(tools <= 1, "每间普通房最多一只油壶");
                        if (room.Type == "wick") Assert.AreEqual(0, tools, "灯芯房不刷用具");
                        if (room.Type == "relic")
                        {
                            if (tools > 0) withTool++; else withoutTool++;
                        }
                    }
                }
            }
            Assert.IsTrue(withTool > 0, "应出现刷出油壶的普通房");
            Assert.IsTrue(withoutTool > 0, "应出现不刷油壶的普通房");
            var ratio = (double)withTool / (withTool + withoutTool);
            Assert.AreEqual(Tuning.ToolSpawnChance, ratio, 0.15, "刷新率应接近 ToolSpawnChance");

            // 已带回灯芯的层：灯芯房按普通旧物屋处理，用具位照常（设计 18.3）
            var delivered = new SaveData();
            delivered.WickDelivered[0] = true;
            delivered.WickDelivered[1] = true;
            var seenToolInWickLayout = false;
            for (var seed = 1; seed <= 60; seed++)
            {
                var plan = Levels.PlanTrip(delivered, seed, false);
                foreach (var level in plan.Levels)
                {
                    foreach (var room in level.Rooms)
                    {
                        var tools = 0;
                        foreach (var p in room.Pickups) if (p.Item.Kind == ItemKind.Tool) tools++;
                        if (room.Type == "wick") Assert.AreEqual(0, tools, "灯芯房不刷用具");
                        if (room.LayoutId.StartsWith("wick") && tools == 1) seenToolInWickLayout = true;
                    }
                }
            }
            Assert.IsTrue(seenToolInWickLayout, "已入架层的灯芯房按旧物屋处理，应能刷出油壶");
        }

        // ———————————————————————————————————————————————
        // 4. 落石系统
        // ———————————————————————————————————————————————

        [Test]
        public void 落石道_三到四条_周期按层_相位错开_tx来自R列()
        {
            foreach (var li in new[] { 0, 1 })
            {
                for (var seed = 1; seed <= 12; seed++)
                {
                    var room = Rooms.Build(
                        new RoomSpec { LayoutId = "rock_a", Type = "rock", Wake = null, Index = 0 },
                        new RoomContext { LevelIndex = li, Rng = new Rng(seed), Save = new SaveData() });
                    var layout = LayoutById("rock_a");
                    var rCols = new List<int>();
                    foreach (var p in FindChar(layout, 'R')) if (!rCols.Contains(p.Tx)) rCols.Add(p.Tx);
                    rCols.Sort();
                    Assert.IsTrue(room.RockLanes.Count >= Tuning.RockLanesMin && room.RockLanes.Count <= Tuning.RockLanesMax);
                    var seenTx = new HashSet<int>();
                    foreach (var lane in room.RockLanes)
                    {
                        Assert.AreEqual(Tuning.RockPeriod[li], lane.Period, 1e-5f);
                        Assert.IsTrue(rCols.Contains(lane.Tx), "落石道应落在 R 标记列");
                        Assert.IsTrue(seenTx.Add(lane.Tx), "落石道不应重复");
                        Assert.IsTrue(lane.Phase >= 0f && lane.Phase < Tuning.RockPeriod[li]);
                    }
                    for (var i = 1; i < room.RockLanes.Count; i++)
                    {
                        var diff = room.RockLanes[i].Phase - room.RockLanes[i - 1].Phase;
                        Assert.AreEqual(Tuning.RockPeriod[li] / room.RockLanes.Count, diff, 1e-4f, "相邻相位差应均匀");
                    }
                }
            }
        }

        [Test]
        public void RocksAt_前兆不落_之后匀速下落_周期末消失进入下一块()
        {
            var room = Rooms.Build(
                new RoomSpec { LayoutId = "rock_a", Type = "rock", Wake = null, Index = 0 },
                new RoomContext { LevelIndex = 0, Rng = new Rng(4), Save = new SaveData() });
            var period = Tuning.RockPeriod[0];
            var lane = room.RockLanes[0];
            var top = 1;
            var bottom = room.H - 2;
            var phase = lane.Phase;

            FallingRock Lane0(IReadOnlyList<FallingRock> rocks)
            {
                for (var i = 0; i < rocks.Count; i++) if (rocks[i].LaneIndex == 0) return rocks[i];
                return null;
            }

            // 前兆期：只出现前兆，不落
            foreach (var dt in new[] { 0f, Tuning.RockTelegraph * 0.5f, Tuning.RockTelegraph - 1e-3f })
            {
                var r = Lane0(Rooms.RocksAt(room, phase + dt));
                Assert.IsNotNull(r, "前兆期应出现");
                Assert.IsFalse(r.Falling);
                Assert.AreEqual(lane.Tx, r.Tx);
                Assert.AreEqual(top, r.Ty);
            }
            // 前兆结束瞬间开始下落
            var start = Lane0(Rooms.RocksAt(room, phase + Tuning.RockTelegraph + 1e-4f));
            Assert.IsTrue(start.Falling);
            Assert.IsTrue(start.Ty >= top && start.Ty < top + 0.01f);

            var fallTime = period - Tuning.RockTelegraph;
            var mid = Lane0(Rooms.RocksAt(room, phase + Tuning.RockTelegraph + fallTime / 2f));
            Assert.AreEqual((top + bottom) / 2f, mid.Ty, 1e-3f, "中点应在半高");
            var q1 = Lane0(Rooms.RocksAt(room, phase + Tuning.RockTelegraph + fallTime * 0.25f));
            var q3 = Lane0(Rooms.RocksAt(room, phase + Tuning.RockTelegraph + fallTime * 0.75f));
            Assert.AreEqual(mid.Ty - q1.Ty, q3.Ty - mid.Ty, 1e-3f, "应匀速下落");

            var nearEnd = Lane0(Rooms.RocksAt(room, phase + period - 1e-3f));
            Assert.IsTrue(nearEnd.Falling && nearEnd.Ty > bottom - 1e-2f && nearEnd.Ty <= bottom);

            var next = Lane0(Rooms.RocksAt(room, phase + period));
            Assert.IsFalse(next.Falling);
            Assert.AreEqual(top, next.Ty);
            Assert.AreNotEqual(start.Id, next.Id, "不同周期的石头 id 应不同");

            Assert.AreEqual(room.RockLanes.Count, Rooms.RocksAt(room, phase + 1.2f).Count);

            var relicRoom = Rooms.Build(
                new RoomSpec { LayoutId = "relic_a", Type = "relic", Wake = null, Index = 0 },
                new RoomContext { LevelIndex = 0, Rng = new Rng(4), Save = new SaveData() });
            Assert.AreEqual(0, Rooms.RocksAt(relicRoom, 3.3f).Count);
        }

        [Test]
        public void 灯芯房落石_睡着不落石_醒后从前兆开始()
        {
            var room = Rooms.Build(
                new RoomSpec { LayoutId = "wick_b", Type = "wick", Wake = "rock", Index = 2 },
                new RoomContext { LevelIndex = 2, Rng = new Rng(4), Save = new SaveData() });
            var lane = room.RockLanes[0];
            var player = Physics.CreatePlayer(new GridPos(lane.Tx, room.H - 2));
            Rooms.Update(room, 17.5f);
            Assert.IsEmpty(Rooms.RocksAt(room, room.Elapsed));
            Assert.IsNull(Rooms.HazardAt(room, player));

            var trip = Trip.Start(new SaveData(), 4);
            Trip.EnterRoom(trip, room);
            Assert.IsTrue(Trip.TakeWick(trip).Ok);
            var rocks = Rooms.RocksAt(room, room.Elapsed);
            Assert.AreEqual(1, rocks.Count, "其他落石道等各自的前兆起点");
            Assert.AreEqual(lane.Tx, rocks[0].Tx);
            Assert.IsFalse(rocks[0].Falling);

            Rooms.Update(room, Tuning.RockTelegraph - 0.05f);
            foreach (var rock in Rooms.RocksAt(room, room.Elapsed)) Assert.IsFalse(rock.Falling);
            Rooms.Update(room, 0.1f);
            Assert.IsTrue(Rooms.RocksAt(room, room.Elapsed)[0].Falling);
        }

        [Test]
        public void HazardAt_落石_前兆不命中_下落命中_同一块只砸一次()
        {
            var room = Rooms.Build(
                new RoomSpec { LayoutId = "rock_a", Type = "rock", Wake = null, Index = 0 },
                new RoomContext { LevelIndex = 0, Rng = new Rng(4), Save = new SaveData() });
            var period = Tuning.RockPeriod[0];
            var lane = room.RockLanes[0];
            var tx = lane.Tx;
            var phase = lane.Phase;

            // 前兆期：即便玩家站在顶行也不命中
            room.Elapsed = phase + 0.1f;
            var topPlayer = new PlayerBody { X = tx * Tuning.Tile, Y = Tuning.Tile, W = Tuning.PlayerW, H = Tuning.PlayerH };
            Assert.IsNull(Rooms.HazardAt(room, topPlayer));

            // 下落中：把玩家放在石头当前所在格
            room.Elapsed = phase + Tuning.RockTelegraph + 0.5f;
            FallingRock rock = null;
            foreach (var r in Rooms.RocksAt(room, room.Elapsed))
            {
                if (r.LaneIndex == 0 && r.Falling) rock = r;
            }
            Assert.IsNotNull(rock);
            var player = new PlayerBody
            {
                X = rock.Tx * Tuning.Tile + 2f,
                Y = rock.Ty * Tuning.Tile - 4f,
                W = Tuning.PlayerW,
                H = Tuning.PlayerH
            };
            Assert.AreEqual("rock", Rooms.HazardAt(room, player), "下落中的石头与玩家相交应命中");
            Assert.IsNull(Rooms.HazardAt(room, player), "同一块石头只砸一次");

            // 不在石头所在列的玩家不命中
            room.Elapsed = phase + Tuning.RockTelegraph + 0.5f;
            var farPlayer = new PlayerBody
            {
                X = (tx + 3) * Tuning.Tile,
                Y = rock.Ty * Tuning.Tile,
                W = Tuning.PlayerW,
                H = Tuning.PlayerH
            };
            Assert.IsNull(Rooms.HazardAt(room, farPlayer));

            // 下一周期同一道的新石头可以再次命中
            room.Elapsed = phase + period + Tuning.RockTelegraph + 0.5f;
            FallingRock nextRock = null;
            foreach (var r in Rooms.RocksAt(room, room.Elapsed))
            {
                if (r.LaneIndex == 0 && r.Falling) nextRock = r;
            }
            Assert.IsNotNull(nextRock);
            var player2 = new PlayerBody
            {
                X = nextRock.Tx * Tuning.Tile + 2f,
                Y = nextRock.Ty * Tuning.Tile - 4f,
                W = Tuning.PlayerW,
                H = Tuning.PlayerH
            };
            Assert.AreEqual("rock", Rooms.HazardAt(room, player2));
            Assert.IsNull(Rooms.HazardAt(room, player2));
        }

        // ———————————————————————————————————————————————
        // 5. 水位系统
        // ———————————————————————————————————————————————

        private static float BottomPlayerCenterRow(RoomInstance room)
        {
            return (room.H - 1) - (Tuning.PlayerH / 2f) / Tuning.Tile;
        }

        [Test]
        public void Update_推进elapsed_负零dt不倒退()
        {
            var room = Rooms.Build(
                new RoomSpec { LayoutId = "relic_a", Type = "relic", Wake = null, Index = 0 },
                new RoomContext { LevelIndex = 0, Rng = new Rng(1), Save = new SaveData() });
            Rooms.Update(room, 0.5f);
            Rooms.Update(room, 0.25f);
            Assert.AreEqual(0.75f, room.Elapsed, 1e-5f);
            Rooms.Update(room, 0f);
            Rooms.Update(room, -3f);
            Assert.AreEqual(0.75f, room.Elapsed, 1e-5f);
        }

        [Test]
        public void 水屋_进入即涨_按WaterClose秒匀速升到EndRow()
        {
            var room = Rooms.Build(
                new RoomSpec { LayoutId = "water_a", Type = "water", Wake = null, Index = 1 },
                new RoomContext { LevelIndex = 1, Rng = new Rng(2), Save = new SaveData() });
            Assert.AreEqual("water", room.Type);
            Assert.IsTrue(room.Awake);
            var w = room.Water;
            Assert.IsNotNull(w);
            Assert.AreEqual(w.StartRow, w.Level);
            Assert.AreEqual(Tuning.WaterClose[1], w.Duration, 1e-5f);
            Rooms.Update(room, w.Duration / 2f);
            var mid = (w.StartRow + w.EndRow) / 2f;
            Assert.AreEqual(mid, w.Level, 1e-3f, "半程应在中点");
            Rooms.Update(room, w.Duration / 4f);
            var threeQuarter = w.StartRow + (w.EndRow - w.StartRow) * 0.75f;
            Assert.AreEqual(threeQuarter, w.Level, 1e-3f);
            Rooms.Update(room, w.Duration);
            Assert.AreEqual(w.EndRow, w.Level, "到上限后停在终点");
            Rooms.Update(room, 100f);
            Assert.AreEqual(w.EndRow, w.Level);
        }

        [Test]
        public void 灯芯房醒水_awake之前水位不涨_醒后按WickWakeCloseRatio计时()
        {
            var room = Rooms.Build(
                new RoomSpec { LayoutId = "wick_b", Type = "wick", Wake = "water", Index = 2 },
                new RoomContext { LevelIndex = 1, Rng = new Rng(6), Save = new SaveData() });
            var w = room.Water;
            Assert.IsNotNull(w);
            Assert.IsFalse(room.Awake);
            Assert.AreEqual(Tuning.WaterClose[1] * Tuning.WickWakeCloseRatio, w.Duration, 1e-5f);

            // awake 之前：经过任意时间水位都不涨
            Rooms.Update(room, 5f);
            Rooms.Update(room, 30f);
            Assert.AreEqual(w.StartRow, w.Level, "awake 之前不涨");
            Assert.AreEqual(35f, room.Elapsed, 1e-4f);

            // 醒后从醒的那一刻起计时，之前等待的 35 秒不算
            room.Awake = true;
            Rooms.Update(room, w.Duration / 2f);
            var mid = (w.StartRow + w.EndRow) / 2f;
            Assert.AreEqual(mid, w.Level, 1e-3f, "醒后半个合拢时间应到中位");
            Rooms.Update(room, w.Duration / 2f);
            Assert.AreEqual(w.EndRow, w.Level, 1e-2f, "醒后一个合拢时间到终点");

            // 逐帧推进（1/60 秒）结果一致
            var room2 = Rooms.Build(
                new RoomSpec { LayoutId = "wick_a", Type = "wick", Wake = "water", Index = 2 },
                new RoomContext { LevelIndex = 0, Rng = new Rng(6), Save = new SaveData() });
            room2.Awake = true;
            var frames = (int)Math.Round((room2.Water.Duration / 2f) * 60f);
            for (var i = 0; i < frames; i++) Rooms.Update(room2, 1f / 60f);
            var expect2 = room2.Water.StartRow + (room2.Water.EndRow - room2.Water.StartRow) * ((frames / 60f) / room2.Water.Duration);
            Assert.AreEqual(expect2, room2.Water.Level, 0.05f);
        }

        [Test]
        public void HazardAt_水_未醒不淹_越过玩家中心行才淹_高处不淹()
        {
            var room = Rooms.Build(
                new RoomSpec { LayoutId = "wick_b", Type = "wick", Wake = "water", Index = 2 },
                new RoomContext { LevelIndex = 1, Rng = new Rng(6), Save = new SaveData() });
            var w = room.Water;
            var bottomRow = BottomPlayerCenterRow(room);
            var bottomY = (room.H - 1) * Tuning.Tile - Tuning.PlayerH;
            var groundPlayer = new PlayerBody { X = 4 * Tuning.Tile, Y = bottomY, W = Tuning.PlayerW, H = Tuning.PlayerH };
            var highPlayer = new PlayerBody { X = 4 * Tuning.Tile, Y = 5 * Tuning.Tile, W = Tuning.PlayerW, H = Tuning.PlayerH };

            // 未醒：不淹
            Rooms.Update(room, 20f);
            Assert.IsNull(Rooms.HazardAt(room, groundPlayer), "未醒时不应被淹");

            // 醒后水位还低于中心行：不淹
            room.Awake = true;
            var drownFrac = (w.StartRow - bottomRow) / (w.StartRow - w.EndRow);
            Rooms.Update(room, w.Duration * drownFrac * 0.5f);
            Assert.Greater(w.Level, bottomRow, "此时水位线应仍低于玩家中心行");
            Assert.IsNull(Rooms.HazardAt(room, groundPlayer));
            Assert.IsNull(Rooms.HazardAt(room, highPlayer));

            // 醒后半个合拢时间：水位升到中点，底层玩家被淹，高层玩家尚未没顶
            Rooms.Update(room, w.Duration * (0.5f - drownFrac * 0.5f));
            Assert.AreEqual((w.StartRow + w.EndRow) / 2f, w.Level, 1e-2f, "半程水位应到中位");
            Assert.AreEqual("water", Rooms.HazardAt(room, groundPlayer));
            Assert.IsNull(Rooms.HazardAt(room, highPlayer), "站得更高时水位尚未没顶");

            // 完全合拢：整间房被淹
            Rooms.Update(room, w.Duration);
            Assert.Less(w.Level, bottomRow);
            Assert.AreEqual("water", Rooms.HazardAt(room, groundPlayer));
            Assert.AreEqual("water", Rooms.HazardAt(room, highPlayer));

            // 普通水屋同样生效
            var wRoom = Rooms.Build(
                new RoomSpec { LayoutId = "water_a", Type = "water", Wake = null, Index = 1 },
                new RoomContext { LevelIndex = 1, Rng = new Rng(2), Save = new SaveData() });
            var wp = new PlayerBody
            {
                X = 2 * Tuning.Tile,
                Y = (wRoom.H - 1) * Tuning.Tile - Tuning.PlayerH,
                W = Tuning.PlayerW,
                H = Tuning.PlayerH
            };
            Assert.IsNull(Rooms.HazardAt(wRoom, wp), "水刚起时站在底层未淹没");
            Rooms.Update(wRoom, wRoom.Water.Duration);
            Assert.AreEqual("water", Rooms.HazardAt(wRoom, wp));
        }

        // ———————————————————————————————————————————————
        // 6. 暗处物品可见性
        // ———————————————————————————————————————————————

        [Test]
        public void IsPickupVisible_暗处物品只有大光圈可见()
        {
            var hidden = new Pickup { Item = ItemCatalog.Make("saucer"), Tx = 1, Ty = 1, Hidden = true, Taken = false };
            var normal = new Pickup { Item = ItemCatalog.Make("cup_half"), Tx = 1, Ty = 1, Hidden = false, Taken = false };

            Assert.IsTrue(Rooms.IsPickupVisible(hidden, 5));
            Assert.IsTrue(Rooms.IsPickupVisible(hidden, 4));
            Assert.IsFalse(Rooms.IsPickupVisible(hidden, 3));
            Assert.IsFalse(Rooms.IsPickupVisible(hidden, 2));
            Assert.IsFalse(Rooms.IsPickupVisible(hidden, 1));
            Assert.IsFalse(Rooms.IsPickupVisible(hidden, 0));
            for (var oil = 0; oil <= Tuning.OilMax; oil++)
            {
                Assert.IsTrue(Rooms.IsPickupVisible(normal, oil));
            }
            Assert.IsFalse(Rooms.IsPickupVisible(null, 5));
            hidden.Taken = true;
            normal.Taken = true;
            Assert.IsFalse(Rooms.IsPickupVisible(hidden, 5));
            Assert.IsFalse(Rooms.IsPickupVisible(normal, 5));
        }

        // ———————————————————————————————————————————————
        // 7. Physics
        // ———————————————————————————————————————————————

        private const float Dt = 1f / 60f;

        private static RoomInstance TestRoom(params string[] rows)
        {
            return new RoomInstance { W = rows[0].Length, H = rows.Length, Tiles = rows };
        }

        private static PlayerInput In(bool left = false, bool right = false, bool up = false, bool down = false, bool jump = false)
        {
            return new PlayerInput { Left = left, Right = right, Up = up, Down = down, Jump = jump };
        }

        private static void StepN(PlayerBody p, RoomInstance room, PlayerInput input, int frames, int heavy = 0)
        {
            for (var i = 0; i < frames; i++) Physics.Step(p, room, input, Dt, heavy);
        }

        private static RoomInstance FlatRoom()
        {
            return TestRoom(
                "##########",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "##########");
        }

        [Test]
        public void Physics_创建玩家_脚底中心对齐spawn格底边中点()
        {
            var spawn = new GridPos(2, 16);
            var p = Physics.CreatePlayer(spawn);
            Assert.AreEqual(Tuning.PlayerW, p.W);
            Assert.AreEqual(Tuning.PlayerH, p.H);
            Assert.AreEqual(spawn.Tx * Tuning.Tile + (Tuning.Tile - Tuning.PlayerW) / 2f, p.X, 1e-4f);
            Assert.AreEqual((spawn.Ty + 1) * Tuning.Tile - Tuning.PlayerH, p.Y, 1e-4f);
            Assert.AreEqual(1, p.Facing);
            var g = Physics.PlayerGrid(p);
            Assert.AreEqual(spawn.Tx, g.Tx);
            Assert.AreEqual(spawn.Ty, g.Ty);
        }

        [Test]
        public void Physics_落地_静止站在地板上_高处落下停在地板()
        {
            var room = FlatRoom();
            // spawn 在底行上一格，脚底正好贴地板
            var p = Physics.CreatePlayer(new GridPos(2, 7));
            Physics.Step(p, room, In(), Dt, 0);
            Assert.IsTrue(p.OnGround, "静止一帧后应在地面上");
            Assert.AreEqual(8 * Tuning.Tile - Tuning.PlayerH, p.Y, 1e-4f);
            Assert.AreEqual(0f, p.Vy, 1e-4f);

            // 从高处落下
            var p2 = Physics.CreatePlayer(new GridPos(4, 3));
            StepN(p2, room, In(), 120);
            Assert.IsTrue(p2.OnGround, "从高处落下后应落地");
            Assert.AreEqual(8 * Tuning.Tile, p2.Y + p2.H, 1e-3f);
            Assert.AreEqual(0f, p2.Vy, 1e-4f);

            // 大 dt 也不穿地
            var p3 = Physics.CreatePlayer(new GridPos(4, 1));
            Physics.Step(p3, room, In(), 1f, 0);
            Assert.IsTrue(p3.OnGround, "大 dt 也应落地");
            Assert.AreEqual(8 * Tuning.Tile, p3.Y + p3.H, 1e-3f);
        }

        [Test]
        public void Physics_撞墙_不能穿墙_不能离开房间边界_大dt切子步()
        {
            var room = TestRoom(
                "##########",
                "#....#...#",
                "#....#...#",
                "#....#...#",
                "#....#...#",
                "#....#...#",
                "#....#...#",
                "#....#...#",
                "##########");
            var p = Physics.CreatePlayer(new GridPos(2, 7));
            StepN(p, room, In(right: true), 120);
            Assert.AreEqual(5 * Tuning.Tile - Tuning.PlayerW, p.X, 1e-3f, "应贴住右侧墙");
            Assert.AreEqual(0f, p.Vx, 1e-4f);
            Assert.IsTrue(p.OnGround);

            StepN(p, room, In(left: true), 240);
            Assert.AreEqual(Tuning.Tile, p.X, 1e-3f, "应贴住左侧墙");
            Assert.AreEqual(0f, p.Vx, 1e-4f);

            // 大 dt：不切子步会跳过 1 格厚的墙
            var p2 = Physics.CreatePlayer(new GridPos(2, 7));
            Physics.Step(p2, room, In(right: true), 1f, 0);
            Assert.AreEqual(5 * Tuning.Tile - Tuning.PlayerW, p2.X, 1e-3f, "大 dt 也不能穿墙");

            // 房间边界兜底：无内墙时也不能走出房间
            var open = TestRoom(
                "##########",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "##########");
            var p3 = Physics.CreatePlayer(new GridPos(4, 4));
            StepN(p3, open, In(left: true), 180);
            Assert.AreEqual(Tuning.Tile, p3.X, 1e-3f);
            StepN(p3, open, In(right: true), 180);
            Assert.AreEqual((open.W - 1) * Tuning.Tile - Tuning.PlayerW, p3.X, 1e-3f);
            Assert.IsTrue(p3.X >= 0f && p3.X + p3.W <= open.W * Tuning.Tile + 1e-3f, "不能离开房间边界");
        }

        [Test]
        public void Physics_按住跳键保持满跳_松开后跳得更低()
        {
            var room = TestRoom(
                "##########",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "##########");
            float Height(int holdFrames)
            {
                var p = Physics.CreatePlayer(new GridPos(4, 10));
                StepN(p, room, In(), 2);
                Assert.IsTrue(p.OnGround);
                var startY = p.Y;
                var minY = p.Y;
                var leftGround = false;
                for (var i = 0; i < 120; i++)
                {
                    Physics.Step(p, room, In(jump: i < holdFrames), Dt, 0);
                    minY = Math.Min(minY, p.Y);
                    if (!p.OnGround) leftGround = true;
                }
                Assert.IsTrue(leftGround, "应起跳离地");
                Assert.IsTrue(p.OnGround, "最终应落回地面");
                Assert.AreEqual(startY, p.Y, 1e-3f);
                return (startY - minY) / Tuning.Tile;
            }
            var full = Height(30);
            var shortHop = Height(3);
            Assert.AreEqual(Tuning.JumpHeight, full, 0.02f);
            Assert.Greater(shortHop, 1f);
            Assert.Less(shortHop, full - 0.5f);
        }

        [Test]
        public void Physics_地面加速和松手减速逐帧趋近目标()
        {
            var room = TestRoom(
                "################", "#..............#", "#..............#", "################");
            var p = Physics.CreatePlayer(new GridPos(5, 2));
            StepN(p, room, In(), 2);
            var max = Tuning.WalkSpeed * Tuning.Tile;
            Physics.Step(p, room, In(right: true), Dt, 0);
            Assert.That(p.Vx, Is.InRange(1f, max - 1f));
            for (var i = 0; i < 10; i++)
            {
                var previous = p.Vx;
                Physics.Step(p, room, In(right: true), Dt, 0);
                Assert.That(p.Vx, Is.InRange(previous, max));
            }
            Assert.AreEqual(max, p.Vx, 1e-4f);

            Physics.Step(p, room, In(), Dt, 0);
            Assert.That(p.Vx, Is.InRange(1f, max - 1f));
            for (var i = 0; i < 10; i++)
            {
                var previous = p.Vx;
                Physics.Step(p, room, In(), Dt, 0);
                Assert.That(p.Vx, Is.InRange(0f, previous));
            }
            Assert.AreEqual(0f, p.Vx, 1e-4f);
        }

        [Test]
        public void Physics_土狼时间_离地后短时间内仍可跳_超时不可跳()
        {
            var room = TestRoom(
                "############",
                "#..........#",
                "#..........#",
                "#..........#",
                "#..........#",
                "#==........#",
                "#..........#",
                "#..........#",
                "#..........#",
                "#..........#",
                "#..........#",
                "#..........#",
                "#..........#",
                "#..........#",
                "#..........#",
                "############");

            // 从平台走出边缘后，过 waitFrames 帧再按跳，返回按跳后一帧的 Vy
            float JumpAfterLeaving(int waitFrames)
            {
                var p = Physics.CreatePlayer(new GridPos(2, 4));
                StepN(p, room, In(), 2);
                Assert.IsTrue(p.OnGround, "应站在单向平台上");
                var guard = 0;
                while (p.OnGround && guard < 60)
                {
                    Physics.Step(p, room, In(right: true), Dt, 0);
                    guard++;
                }
                Assert.IsFalse(p.OnGround, "应走出平台边缘");
                for (var i = 0; i < waitFrames; i++) Physics.Step(p, room, In(right: true), Dt, 0);
                Physics.Step(p, room, In(right: true, jump: true), Dt, 0);
                return p.Vy;
            }

            var earlyVy = JumpAfterLeaving(2);
            Assert.Less(earlyVy, -100f, "土狼时间内按跳应起跳");

            var lateVy = JumpAfterLeaving(12);
            Assert.Greater(lateVy, 0f, "超过土狼时间后按跳不应起跳");
        }

        [Test]
        public void Physics_跳跃缓冲_落地前短时间按跳_落地后自动起跳()
        {
            var room = TestRoom(
                "##########",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "##########");
            var floorTop = 11 * Tuning.Tile;

            var p = Physics.CreatePlayer(new GridPos(4, 2));
            var pressed = false;
            var jumped = false;
            for (var i = 0; i < 120; i++)
            {
                var gap = floorTop - (p.Y + p.H);
                var pressNow = !pressed && gap > 0f && gap <= 14f;
                if (pressNow) pressed = true;
                Physics.Step(p, room, In(jump: pressNow), Dt, 0);
                if (pressed && p.Vy < 0f) jumped = true;
            }
            Assert.IsTrue(pressed, "应在落地前 0.12 秒内按下跳");
            Assert.IsTrue(jumped, "缓冲期内落地后应自动起跳");

            // 对照：不按跳就只是落地
            var q = Physics.CreatePlayer(new GridPos(4, 2));
            StepN(q, room, In(), 120);
            Assert.IsTrue(q.OnGround);
            Assert.AreEqual(floorTop, q.Y + q.H, 1e-3f);
        }

        [Test]
        public void Physics_爬梯_上下匀速_脱离后小跳()
        {
            var room = TestRoom(
                "##########",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#...H....#",
                "#...H....#",
                "#...H....#",
                "##########");
            var p = Physics.CreatePlayer(new GridPos(4, 8));
            StepN(p, room, In(), 2);
            Assert.IsTrue(p.OnGround, "应站在梯脚地面上");
            var startY = p.Y;

            // 按上进入爬梯并匀速上升
            StepN(p, room, In(up: true), 30);
            Assert.IsTrue(p.OnLadder, "按上应进入爬梯");
            Assert.IsFalse(p.OnGround);
            var climbPx = Tuning.ClimbSpeed * Tuning.Tile;
            Assert.AreEqual(-climbPx, p.Vy, 1e-3f, "爬梯不受重力，垂直速度应为 -ClimbSpeed");
            Assert.AreEqual(startY - climbPx * 30f * Dt, p.Y, 0.15f, "爬梯 0.5 秒应上升 1.75 格");

            // 梯上按跳：脱离并小跳
            Physics.Step(p, room, In(up: true, jump: true), Dt, 0);
            Assert.IsFalse(p.OnLadder, "梯上按跳应脱离梯子");
            var hop = (float)Math.Sqrt(2.0 * Tuning.Gravity * 1.0) * Tuning.Tile;
            var expectedVy = -hop + Tuning.Gravity * Tuning.Tile * Dt;
            Assert.AreEqual(expectedVy, p.Vy, 0.5f, "梯上小跳应给小跳速度并脱离");
            Assert.Less(p.Vy, -100f);

            // 梯上按下：匀速下降
            var q = Physics.CreatePlayer(new GridPos(4, 5));
            q.Y = 6 * Tuning.Tile - 4f; // 中心落在梯子格（第 6 行）
            Physics.Step(q, room, In(down: true), Dt, 0);
            Assert.IsTrue(q.OnLadder, "梯子中间按下应进入爬梯");
            Assert.AreEqual(climbPx, q.Vy, 1e-3f);
        }

        [Test]
        public void Physics_单向平台_可从下方跳穿并落在上面_站着不掉()
        {
            var room = TestRoom(
                "##########",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#...==...#",
                "#........#",
                "#........#",
                "##########");
            var p = Physics.CreatePlayer(new GridPos(4, 8));
            StepN(p, room, In(), 2);
            Assert.IsTrue(p.OnGround, "应站在地板上");
            var minY = p.Y;
            for (var i = 0; i < 120; i++)
            {
                Physics.Step(p, room, In(jump: i < 30), Dt, 0);
                if (p.Y < minY) minY = p.Y;
            }
            var platformY = 6 * Tuning.Tile - Tuning.PlayerH;
            Assert.Less(minY, platformY, "跳起时应高于单向平台顶面");
            Assert.IsTrue(p.OnGround, "应落在单向平台上");
            Assert.AreEqual(platformY, p.Y, 1e-3f, "应站在单向平台顶面");

            // 站在上面继续等待不会掉下去
            StepN(p, room, In(), 30);
            Assert.IsTrue(p.OnGround);
            Assert.AreEqual(platformY, p.Y, 1e-3f);
        }

        [Test]
        public void Physics_大件减速_每件减百分之十_移动与爬梯都算()
        {
            var room = TestRoom(
                "###############",
                "#.............#",
                "#.............#",
                "#.............#",
                "###############");
            var p0 = Physics.CreatePlayer(new GridPos(2, 3));
            var p2 = Physics.CreatePlayer(new GridPos(2, 3));
            var p10 = Physics.CreatePlayer(new GridPos(2, 3));
            StepN(p0, room, In(), 2);
            StepN(p2, room, In(), 2);
            StepN(p10, room, In(), 2);
            var x0 = p0.X;
            StepN(p0, room, In(right: true), 8, 0);
            StepN(p2, room, In(right: true), 8, 2);
            var start0 = p0.X;
            var start2 = p2.X;
            StepN(p0, room, In(right: true), 20, 0);
            StepN(p2, room, In(right: true), 20, 2);
            StepN(p10, room, In(right: true), 20, 10);
            var d0 = p0.X - start0;
            var d2 = p2.X - start2;
            Assert.Greater(d0, 1f);
            Assert.AreEqual(0.8f, d2 / d0, 0.01f, "两件大件应减速 20%");
            Assert.AreEqual(x0, p10.X, 1e-4f, "减速不能变成负速度，应按 0 兜底");

            // 爬梯同样减速
            var ladderRoom = TestRoom(
                "##########",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#........#",
                "#...H....#",
                "#...H....#",
                "#...H....#",
                "##########");
            var c0 = Physics.CreatePlayer(new GridPos(4, 8));
            var c1 = Physics.CreatePlayer(new GridPos(4, 8));
            StepN(c0, ladderRoom, In(), 2);
            StepN(c1, ladderRoom, In(), 2);
            var y0 = c0.Y;
            StepN(c0, ladderRoom, In(up: true), 30, 0);
            StepN(c1, ladderRoom, In(up: true), 30, 1);
            var climb0 = y0 - c0.Y;
            var climb1 = y0 - c1.Y;
            Assert.Greater(climb0, 1f);
            Assert.AreEqual(0.9f, climb1 / climb0, 0.01f, "一件大件爬梯应减速 10%");
            Assert.IsTrue(c1.OnLadder);
        }
    }
}
