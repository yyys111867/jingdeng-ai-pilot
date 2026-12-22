// C 组测试：灯灵预设台词、首趟引导、井台逻辑（契约第 4、8 节；设计文档 12.2、18.4、18.5）。

using System.Collections.Generic;
using JingDeng.Core;
using NUnit.Framework;

namespace JingDeng.Core.Tests
{
    [TestFixture]
    public class SpiritTests
    {
        // 契约第 8 节的 24 个事件 key（独立抄一份，避免用实现校验实现）。
        private static readonly string[] ContractKeys =
        {
            "depart", "enter_room", "room_exit", "pick_up", "tool_found", "box_open", "box_swap",
            "rock_seen", "rock_hit", "shadow_touch", "dark_hint", "wick_taken", "platform", "choose",
            "scout", "descend", "oil_low", "oil_out", "fail", "return_hub", "wick_delivered", "memory",
            "shelf_add", "group_done"
        };

        private static readonly string[] PlatformKeys =
        {
            "platform_margin", "platform_premonition", "platform_memory", "platform_choose", "scout_rejected"
        };

        // —— 测试夹具 ——
        private static int HanCount(string s)
        {
            var n = 0;
            foreach (var ch in s)
            {
                if (ch >= '\u4e00' && ch <= '\u9fff') n++;
            }
            return n;
        }

        private static Pickup MakePickup(Item item)
        {
            return new Pickup { Item = item, Tx = 0, Ty = 0, Hidden = false, Taken = false };
        }

        private static RoomInstance MakeRoom(string type, string wake = null, params Pickup[] pickups)
        {
            var room = new RoomInstance
            {
                Type = type,
                Wake = wake,
                LevelIndex = 0,
                Index = 0,
                LayoutId = "test",
                W = 40,
                H = 22,
                Tiles = new string[0],
                Spawn = new GridPos(1, 1),
                Exit = new GridPos(2, 2),
                Pickups = new List<Pickup>()
            };
            if (pickups != null)
            {
                for (var i = 0; i < pickups.Length; i++) room.Pickups.Add(pickups[i]);
            }
            return room;
        }

        private static TripState MakeTrip()
        {
            return new TripState
            {
                Seed = 7,
                Phase = "platform",
                LevelIndex = 0,
                RoomIndex = 2,
                Oil = 4,
                Pack = new List<Item>(),
                Selected = 0,
                Box = null,
                Streak = 0,
                WicksThisTrip = 0,
                Room = null,
                Scouted = false,
                LostItems = new List<Item>(),
                Result = null,
                Log = new List<LogEntry>()
            };
        }

        private static SaveData MakeSave()
        {
            return new SaveData();
        }

        // 浅井的下一层：暗河（旧物屋 + 水屋 + 灯芯房·醒水）
        private static LevelPlan PlanDark()
        {
            var plan = new LevelPlan { LevelIndex = 1, HasWick = true };
            plan.Rooms.Add(MakeRoom("relic", null,
                MakePickup(ItemCatalog.Make("scissors")),
                MakePickup(ItemCatalog.Make("oil_pot"))));
            plan.Rooms.Add(MakeRoom("water", null));
            plan.Rooms.Add(MakeRoom("wick", "water"));
            return plan;
        }

        // 暗河的下一层：井底（旧物屋 + 水屋 + 灯芯房·醒落石）。
        private static LevelPlan PlanBottom(bool delivered = false)
        {
            var plan = new LevelPlan { LevelIndex = 2, HasWick = !delivered };
            plan.Rooms.Add(MakeRoom("relic", null, MakePickup(ItemCatalog.Make("tray_wood"))));
            plan.Rooms.Add(MakeRoom("water", null));
            plan.Rooms.Add(delivered ? MakeRoom("relic", null) : MakeRoom("wick", "rock"));
            return plan;
        }

        // ============ Spirit ============

        [Test]
        public void EventKeys_覆盖契约全部key与井台专用key且无重复()
        {
            foreach (var k in ContractKeys) CollectionAssert.Contains(Spirit.EventKeys, k, "EventKeys 缺 " + k);
            foreach (var k in PlatformKeys) CollectionAssert.Contains(Spirit.EventKeys, k, "EventKeys 缺 " + k);
            var set = new HashSet<string>(Spirit.EventKeys);
            Assert.AreEqual(Spirit.EventKeys.Count, set.Count, "EventKeys 有重复");
            Assert.AreEqual(ContractKeys.Length + PlatformKeys.Length, Spirit.EventKeys.Count);
        }

        [Test]
        public void Lines_每个事件key都有非空台词()
        {
            foreach (var k in Spirit.EventKeys)
            {
                Assert.IsTrue(Spirit.Lines.ContainsKey(k), "Lines 缺 key: " + k);
                var arr = Spirit.Lines[k];
                Assert.IsNotNull(arr, "Lines[" + k + "] 为 null");
                Assert.GreaterOrEqual(arr.Length, 1, "Lines[" + k + "] 为空");
                foreach (var line in arr)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(line), "Lines[" + k + "] 有空句");
                }
            }
        }

        [Test]
        public void Lines_子key齐全_旧物失败记忆分组醒法与闲聊()
        {
            foreach (var id in ItemCatalog.All.Keys)
            {
                var def = ItemCatalog.All[id];
                if (def.Kind != ItemKind.Relic) continue;
                var key = "relic_pick_" + id;
                Assert.IsTrue(Spirit.Lines.ContainsKey(key), "缺 " + key);
                Assert.AreEqual(1, Spirit.Lines[key].Length, key + " 应为一句");
                StringAssert.Contains(def.Name, Spirit.Lines[key][0], key + " 未包含中文名 " + def.Name);
            }
            var relicCount = 0;
            foreach (var def in ItemCatalog.All.Values) if (def.Kind == ItemKind.Relic) relicCount++;
            Assert.AreEqual(12, relicCount);

            foreach (var reason in new[] { "oil_out", "water", "rock_out", "wind" })
            {
                Assert.IsTrue(Spirit.Lines.ContainsKey("fail_" + reason), "缺 fail_" + reason);
            }
            foreach (var id in new[] { "m1", "m2", "m3" })
            {
                Assert.IsTrue(Spirit.Lines.ContainsKey("memory_" + id), "缺 memory_" + id);
            }
            foreach (var g in new[] { "tea", "sewing", "toy" })
            {
                Assert.IsTrue(Spirit.Lines.ContainsKey("group_done_" + g), "缺 group_done_" + g);
            }
            foreach (var wake in new[] { "rock", "water", "wind", "shadow", "root" })
            {
                Assert.IsTrue(Spirit.Lines.ContainsKey("wake_" + wake), "缺 wake_" + wake);
            }
            Assert.IsTrue(Spirit.Lines.ContainsKey("wake_none"));
            Assert.IsTrue(Spirit.Lines.ContainsKey("platform_margin_bottom"));
            Assert.IsTrue(Spirit.Lines.ContainsKey("chat"));
            CollectionAssert.Contains(Spirit.Lines["shadow_touch"], "它拿走了……井会替你收着的。");
        }

        [Test]
        public void Lines_所有台词不超过24个汉字()
        {
            var total = 0;
            foreach (var kv in Spirit.Lines)
            {
                Assert.GreaterOrEqual(kv.Value.Length, 1, "Lines[" + kv.Key + "] 应为非空数组");
                foreach (var line in kv.Value)
                {
                    total++;
                    Assert.LessOrEqual(HanCount(line), 24, "超过 24 字: " + kv.Key + " -> " + line);
                    Assert.LessOrEqual(line.Length, 26, "总长度异常: " + kv.Key + " -> " + line);
                }
            }
            Assert.Greater(total, 60, "台词总数过少: " + total);
        }

        [Test]
        public void PickLine_未知key与空参数返回null_无rng取第一句_有rng落在表内()
        {
            Assert.IsNull(Spirit.PickLine("no_such_key", new LineContext(), new Rng(1)));
            Assert.IsNull(Spirit.PickLine(null, new LineContext(), new Rng(1)));
            Assert.IsNull(Spirit.PickLine("", new LineContext(), new Rng(1)));
            Assert.AreEqual(Spirit.Lines["depart"][0], Spirit.PickLine("depart", null, null));
            var rng = new Rng(123);
            for (var i = 0; i < 20; i++)
            {
                var line = Spirit.PickLine("depart", new LineContext(), rng);
                CollectionAssert.Contains(Spirit.Lines["depart"], line);
            }
        }

        [Test]
        public void PickLine_井台余量按正零负分档与井底专属句()
        {
            Assert.AreEqual(Spirit.Lines["platform_margin"][0], Spirit.PickLine("platform_margin", new LineContext { Margin = 2 }, null));
            Assert.AreEqual(Spirit.Lines["platform_margin"][1], Spirit.PickLine("platform_margin", new LineContext { Margin = 0 }, null));
            Assert.AreEqual(Spirit.Lines["platform_margin"][2], Spirit.PickLine("platform_margin", new LineContext { Margin = -1 }, null));
            Assert.AreEqual("到井底了，这趟只能回井。", Spirit.PickLine("platform_margin", new LineContext { Bottom = true }, null));
        }

        [Test]
        public void Lines_余量刚好句说明第二间与进第三间就灯灭()
        {
            Assert.AreEqual("油只够到第二间，进第三间就灯灭，要么赌油壶。",
                Spirit.Lines["platform_margin"][1]);
        }

        [Test]
        public void PickLine_预感句按五种醒法与灯芯已拿走()
        {
            foreach (var wake in new[] { "rock", "water", "wind", "shadow", "root" })
            {
                var line = Spirit.PickLine("platform_premonition", new LineContext { Wake = wake }, null);
                Assert.AreEqual(Spirit.Lines["wake_" + wake][0], line, "醒法 " + wake);
            }
            Assert.AreEqual("下面的灯芯已经拿走了，那间房不会再醒。",
                Spirit.PickLine("platform_premonition", new LineContext { HasWick = false }, null));
            Assert.AreEqual(Spirit.Lines["platform_premonition"][0],
                Spirit.PickLine("platform_premonition", new LineContext { Wake = "unknown" }, null));
        }

        [Test]
        public void PickLine_记忆提示_有记忆出句_无记忆返回空字符串()
        {
            Assert.AreEqual(Spirit.Lines["platform_memory"][0], Spirit.PickLine("platform_memory", new LineContext { Memory = "m1" }, null));
            Assert.AreEqual("", Spirit.PickLine("platform_memory", new LineContext { Memory = null }, null));
            Assert.AreEqual("", Spirit.PickLine("platform_memory", new LineContext(), null));
        }

        [Test]
        public void PickLine_拾到句按物品类型分流()
        {
            foreach (var id in ItemCatalog.All.Keys)
            {
                var def = ItemCatalog.All[id];
                if (def.Kind != ItemKind.Relic) continue;
                Assert.AreEqual(Spirit.Lines["relic_pick_" + id][0],
                    Spirit.PickLine("pick_up", new LineContext { ItemId = id }, null));
            }
            Assert.AreEqual(Spirit.Lines["tool_found"][0],
                Spirit.PickLine("pick_up", new LineContext { ItemId = "oil_pot" }, null));
            Assert.AreEqual(Spirit.Lines["pick_up"][0],
                Spirit.PickLine("pick_up", new LineContext { ItemId = "wick_0" }, null));
            Assert.AreEqual(Spirit.Lines["pick_up"][0],
                Spirit.PickLine("pick_up", new LineContext { ItemId = "no_such_item" }, null));
            Assert.AreEqual(Spirit.Lines["pick_up"][0],
                Spirit.PickLine("pick_up", new LineContext(), null));
        }

        [Test]
        public void PickLine_失败原因_记忆id_分组_看前路被拒()
        {
            foreach (var reason in new[] { "oil_out", "water", "rock_out", "wind" })
            {
                Assert.AreEqual(Spirit.Lines["fail_" + reason][0],
                    Spirit.PickLine("fail", new LineContext { Reason = reason }, null));
            }
            Assert.AreEqual(Spirit.Lines["fail"][0], Spirit.PickLine("fail", new LineContext { Reason = "unknown" }, null));
            foreach (var id in new[] { "m1", "m2", "m3" })
            {
                Assert.AreEqual(Spirit.Lines["memory_" + id][0],
                    Spirit.PickLine("memory", new LineContext { Memory = id }, null));
            }
            foreach (var g in new[] { "tea", "sewing", "toy" })
            {
                Assert.AreEqual(Spirit.Lines["group_done_" + g][0],
                    Spirit.PickLine("group_done", new LineContext { Group = g }, null));
            }
            Assert.AreEqual(Spirit.Lines["group_done"][0], Spirit.PickLine("group_done", new LineContext(), null));
            Assert.AreEqual("火不够亮，看不清下面。", Spirit.PickLine("scout_rejected", null, null));
            Assert.AreEqual("火不够亮，看不清下面。", Spirit.PickLine("scout", new LineContext { Rejected = true }, null));
            Assert.AreEqual(Spirit.Lines["scout"][0], Spirit.PickLine("scout", new LineContext { Rejected = false }, null));
        }

        [Test]
        public void Say_大变动不受频率影响_闲聊按间隔()
        {
            var rng = new Rng(42);
            Assert.IsNull(Spirit.Say(null, null, rng, "normal", 0f));
            Assert.IsNull(Spirit.Say("no_such_key", null, rng, "normal", 0f));
            CollectionAssert.Contains(Spirit.Lines["depart"], Spirit.Say("depart", null, rng, "quiet", 0f));
            CollectionAssert.Contains(Spirit.Lines["wick_taken"], Spirit.Say("wick_taken", new LineContext(), rng, "quiet", 0f));
            Assert.AreEqual(Spirit.Lines["platform_margin"][1],
                Spirit.Say("platform_margin", new LineContext { Margin = 0 }, rng, "chatty", 0f));
            Assert.AreEqual("", Spirit.Say("platform_memory", new LineContext { Memory = null }, rng, "normal", 0f));
            Assert.AreEqual(Spirit.Lines["tool_found"][0],
                Spirit.Say("pick_up", new LineContext { ItemId = "oil_pot" }, null, "quiet", 1f));

            // 闲聊：安静 25 秒 / 正常 20 秒 / 话痨 15 秒
            Assert.IsNull(Spirit.Say("chat", null, rng, "quiet", 24f));
            CollectionAssert.Contains(Spirit.Lines["chat"], Spirit.Say("chat", null, rng, "quiet", 25f));
            Assert.IsNull(Spirit.Say("chat", null, rng, "normal", 19f));
            CollectionAssert.Contains(Spirit.Lines["chat"], Spirit.Say("chat", null, rng, "normal", 20f));
            Assert.IsNull(Spirit.Say("chat", null, rng, "chatty", 14f));
            CollectionAssert.Contains(Spirit.Lines["chat"], Spirit.Say("chat", null, rng, "chatty", 15f));
            // 未知频率按 normal 处理
            Assert.IsNull(Spirit.Say("chat", null, rng, "weird", 19f));
            CollectionAssert.Contains(Spirit.Lines["chat"], Spirit.Say("chat", null, rng, "weird", 20f));
            // 没有闲聊记录（负数）时直接开口
            CollectionAssert.Contains(Spirit.Lines["chat"], Spirit.Say("chat", null, rng, "quiet", -1f));
            // freq 为 null 按 normal 处理
            Assert.IsNull(Spirit.Say("chat", null, rng, null, 19f));
        }

        // ============ Tutorial ============

        [Test]
        public void Steps_12条齐全_trigger合法且按12点2表覆盖()
        {
            Assert.AreEqual(12, Tutorial.Steps.Count);
            var ids = new HashSet<string>();
            foreach (var step in Tutorial.Steps)
            {
                Assert.IsTrue(ids.Add(step.Id), "步骤 id 重复: " + step.Id);
                CollectionAssert.Contains(Spirit.EventKeys, step.Trigger, "非法 trigger: " + step.Trigger);
                Assert.IsFalse(string.IsNullOrWhiteSpace(step.Line), step.Id + " 台词为空");
                Assert.IsFalse(string.IsNullOrWhiteSpace(step.HudHighlight), step.Id + " 缺 HUD 高亮");
                Assert.IsTrue(step.Once, step.Id + " 必须 Once = true");
                Assert.LessOrEqual(HanCount(step.Line), 24, step.Id + " 超过 24 字");
            }

            var triggers = new List<string>();
            foreach (var step in Tutorial.Steps) triggers.Add(step.Trigger);
            CollectionAssert.AreEqual(new[]
            {
                "depart", "pick_up", "tool_found", "box_open", "room_exit", "rock_seen",
                "dark_hint", "wick_taken", "platform", "choose", "descend", "fail"
            }, triggers);

            Assert.AreEqual("灯油五格。每进一间房，耗一格。", Tutorial.Steps[0].Line);
            Assert.AreEqual("oil", Tutorial.Steps[0].HudHighlight);
            Assert.AreEqual("灯匣只装得下小件，跨趟不丢。灯芯太大，我记不住。", Tutorial.Steps[3].Line);
            Assert.AreEqual("被砸到，灯油少一格，背篓最上面那件会掉。灯匣里的碰不到。", Tutorial.Steps[5].Line);
            Assert.AreEqual("井忘了这一趟。灯匣里的东西，我带回来了。", Tutorial.Steps[11].Line);
        }

        [Test]
        public void For_按trigger筛选_无匹配返回空列表()
        {
            var dep = Tutorial.For("depart");
            Assert.AreEqual(1, dep.Count);
            Assert.AreEqual("t01", dep[0].Id);
            Assert.AreEqual(0, Tutorial.For("no_such_trigger").Count);
            Assert.AreEqual(0, Tutorial.For(null).Count);
            Assert.AreEqual(0, Tutorial.For("enter_room").Count);
        }

        [Test]
        public void Next_引导关闭与非首趟返回null()
        {
            var saveOff = MakeSave();
            saveOff.TutorialOn = false;
            Assert.IsNull(Tutorial.Next(MakeTrip(), saveOff, "depart"));

            var saveAfter = MakeSave();
            saveAfter.Trips = 1;
            Assert.IsNull(Tutorial.Next(MakeTrip(), saveAfter, "depart"));

            Assert.IsNull(Tutorial.Next(MakeTrip(), null, "depart"));
            Assert.IsNull(Tutorial.Next(null, MakeSave(), "depart"));
        }

        [Test]
        public void Next_首趟每条只说一次_新的一趟重置()
        {
            var save = MakeSave();
            var trip = MakeTrip();

            var first = Tutorial.Next(trip, save, "depart");
            Assert.IsNotNull(first);
            Assert.AreEqual("t01", first.Id);
            Assert.IsNull(Tutorial.Next(trip, save, "depart"), "同一条再触发应返回 null");

            var pickup = Tutorial.Next(trip, save, "pick_up");
            Assert.AreEqual("t02", pickup.Id);
            Assert.IsNull(Tutorial.Next(trip, save, "enter_room"));

            // 新的一趟（Trips 仍为 0）可重新获得该步骤
            var trip2 = MakeTrip();
            var again = Tutorial.Next(trip2, save, "depart");
            Assert.AreEqual("t01", again.Id);

            // 12 条全部走一遍后，重复触发全部返回 null
            var trip3 = MakeTrip();
            foreach (var step in Tutorial.Steps)
            {
                var got = Tutorial.Next(trip3, save, step.Trigger);
                Assert.IsNotNull(got);
                Assert.AreEqual(step.Id, got.Id);
            }
            foreach (var step in Tutorial.Steps)
            {
                Assert.IsNull(Tutorial.Next(trip3, save, step.Trigger));
            }
        }

        // ============ PlatformView ============

        [Test]
        public void Build_有余量_浅井井台下一层暗河()
        {
            var trip = MakeTrip(); // 浅井、油 4
            var view = PlatformView.Build(trip, MakeSave(), PlanDark());

            Assert.AreEqual("浅井", view.LevelName);
            Assert.AreEqual(4, view.Oil);
            Assert.AreEqual(3, view.Need);
            Assert.AreEqual(4, view.Have);
            Assert.AreEqual(1, view.Margin);

            // 三句话固定顺序：margin / premonition / memory
            Assert.AreEqual(3, view.Lines.Count);
            Assert.AreEqual("margin", view.Lines[0].Key);
            Assert.AreEqual("premonition", view.Lines[1].Key);
            Assert.AreEqual("memory", view.Lines[2].Key);
            Assert.AreEqual(Spirit.Lines["platform_margin"][0], view.Lines[0].Text);
            Assert.AreEqual(Spirit.Lines["wake_water"][0], view.Lines[1].Text);
            Assert.AreEqual(Spirit.Lines["platform_memory"][0], view.Lines[2].Text);

            // 记忆图标：只有 m1 下一层可达成
            Assert.AreEqual(3, view.MemoryIcons.Count);
            Assert.AreEqual("m1", view.MemoryIcons[0].Id);
            Assert.IsFalse(view.MemoryIcons[0].Recalled);
            Assert.IsTrue(view.MemoryIcons[0].AvailableNext);
            Assert.AreEqual("m2", view.MemoryIcons[1].Id);
            Assert.IsFalse(view.MemoryIcons[1].AvailableNext);
            Assert.AreEqual("m3", view.MemoryIcons[2].Id);
            Assert.IsFalse(view.MemoryIcons[2].AvailableNext);

            // 三选一正常
            Assert.AreEqual(3, view.Options.Count);
            Assert.AreEqual("return", view.Options[0].Id);
            Assert.AreEqual("回井", view.Options[0].Label);
            Assert.AreEqual("带走全部，本趟结束", view.Options[0].Sub);
            Assert.IsTrue(view.Options[0].Enabled);
            Assert.AreEqual("descend", view.Options[1].Id);
            Assert.AreEqual("继续下潜（摸黑）", view.Options[1].Label);
            Assert.AreEqual("不另扣油；进下一层第 1 间 −1", view.Options[1].Sub);
            Assert.IsTrue(view.Options[1].Enabled);
            Assert.AreEqual("scout", view.Options[2].Id);
            Assert.AreEqual("看前路再下潜", view.Options[2].Label);
            Assert.AreEqual("−1 油，看完就下，回不了头", view.Options[2].Sub);
            Assert.IsTrue(view.Options[2].Enabled);

            // 未看前路时 ScoutFacts 为 null
            Assert.IsNull(view.ScoutFacts);
        }

        [Test]
        public void Build_余量为0且前两房无追萤_保留灯灭提示且看前路置灰()
        {
            var trip = MakeTrip();
            trip.Oil = 3;
            var plan = PlanDark();
            plan.Rooms[2].LayoutId = "relic_b";
            Assert.IsNotEmpty(Fireflies.Route(plan.Rooms[2]), "进第三间才有路线已经来不及补油");
            var view = PlatformView.Build(trip, MakeSave(), plan);

            Assert.AreEqual(3, view.Need);
            Assert.AreEqual(3, view.Have);
            Assert.AreEqual(0, view.Margin);
            Assert.AreEqual(Spirit.Lines["platform_margin"][1], view.Lines[0].Text);
            Assert.AreEqual("进第三间就灯灭", view.Options[1].Sub);
            Assert.IsTrue(view.Options[1].Enabled, "余量为 0 时继续下潜仍可选");
            Assert.IsFalse(view.Options[2].Enabled);
            Assert.AreEqual("火不够亮，看不清下面。", view.Options[2].Sub);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void Build_真实下一层余量为0且无油壶_提示途中追萤补油(int level)
        {
            var save = MakeSave();
            var plan = Levels.PlanLevel(save, new Rng(3), level, false);
            var trip = MakeTrip();
            trip.LevelIndex = level - 1;
            trip.Oil = 3;
            var view = PlatformView.Build(trip, save, plan);

            Assert.AreEqual(0, view.Margin);
            StringAssert.Contains("进第三间就灯灭", view.Lines[0].Text);
            StringAssert.Contains("途中可追萤或找油壶", view.Lines[0].Text);
            Assert.AreEqual("途中追萤补 1 油", view.Options[1].Sub);
            Assert.IsTrue(view.Options[1].Enabled);
            Assert.IsFalse(view.Options[2].Enabled, "提示追萤不改变看前路门槛");

            trip.Box = ItemCatalog.Make("oil_pot");
            var withPot = PlatformView.Build(trip, save, plan);
            Assert.AreEqual("先用油壶补油", withPot.Options[1].Sub);
            Assert.IsTrue(withPot.Options[2].Enabled);
        }

        [Test]
        public void Build_余量为0但有油壶_看前路可用()
        {
            var trip = MakeTrip();
            trip.Oil = 3;
            trip.Pack.Add(ItemCatalog.Make("cup_half"));
            trip.Pack.Add(ItemCatalog.Make("oil_pot"));
            var view = PlatformView.Build(trip, MakeSave(), PlanDark());

            Assert.AreEqual(0, view.Margin);
            Assert.IsTrue(view.Options[2].Enabled);
            Assert.AreEqual("−1 油，看完就下，回不了头", view.Options[2].Sub);
        }

        [Test]
        public void Build_负余量_余量句取不够档_继续仍可选_看前路不可用()
        {
            var trip = MakeTrip();
            trip.Oil = 1;
            var view = PlatformView.Build(trip, MakeSave(), PlanDark());

            Assert.AreEqual(3, view.Need);
            Assert.AreEqual(-2, view.Margin);
            Assert.AreEqual(Spirit.Lines["platform_margin"][2], view.Lines[0].Text);
            Assert.IsTrue(view.Options[1].Enabled);
            Assert.AreEqual("不另扣油；进下一层第 1 间 −1", view.Options[1].Sub);
            Assert.IsFalse(view.Options[2].Enabled);
            Assert.AreEqual("火不够亮，看不清下面。", view.Options[2].Sub);
        }

        [Test]
        public void Build_井底有三间且余量0_副标题提示进第三间灯灭()
        {
            var save = MakeSave();
            save.M1 = true;
            save.M3 = true;
            var trip = MakeTrip();
            trip.LevelIndex = 1;
            trip.Oil = 3;
            trip.WicksThisTrip = 2;
            var view = PlatformView.Build(trip, save, PlanBottom());

            Assert.AreEqual("暗河", view.LevelName);
            Assert.AreEqual(3, view.Need);
            Assert.AreEqual(3, view.Have);
            Assert.AreEqual(0, view.Margin);
            Assert.AreEqual(Spirit.Lines["platform_margin"][1], view.Lines[0].Text);
            Assert.AreEqual(Spirit.PickLine("platform_premonition", new LineContext { Wake = "rock" }, null), view.Lines[1].Text);
            Assert.AreEqual(Spirit.Lines["platform_memory"][0], view.Lines[2].Text);
            Assert.IsFalse(view.MemoryIcons[0].AvailableNext);
            Assert.IsTrue(view.MemoryIcons[1].AvailableNext);
            Assert.IsFalse(view.MemoryIcons[2].AvailableNext);
            Assert.AreEqual("进第三间就灯灭", view.Options[1].Sub);
            Assert.IsFalse(view.Options[2].Enabled);
            Assert.AreEqual("火不够亮，看不清下面。", view.Options[2].Sub);

            // 已带回井底灯芯时仍是三间，预感句改用无灯芯台词。
            trip.Oil = 4;
            var view2 = PlatformView.Build(trip, save, PlanBottom(true));
            Assert.AreEqual(1, view2.Margin);
            Assert.AreEqual(Spirit.Lines["platform_margin"][0], view2.Lines[0].Text);
            Assert.AreEqual("下面的灯芯已经拿走了，那间房不会再醒。", view2.Lines[1].Text);
            Assert.AreEqual("不另扣油；进下一层第 1 间 −1", view2.Options[1].Sub);
            Assert.IsTrue(view2.Options[2].Enabled);
            Assert.AreEqual("−1 油，看完就下，回不了头", view2.Options[2].Sub);
        }

        [Test]
        public void Build_余量为0且背篓有油壶_副标题提示先补油()
        {
            var save = MakeSave();
            var trip = MakeTrip(); // 浅井井台：LevelIndex 0
            trip.Oil = 3;
            trip.Pack.Add(ItemCatalog.Make("oil_pot"));
            var view = PlatformView.Build(trip, save, PlanDark());

            Assert.AreEqual(3, view.Need);
            Assert.AreEqual(3, view.Have);
            Assert.AreEqual(0, view.Margin);
            Assert.AreEqual("先用油壶补油", view.Options[1].Sub);
            Assert.IsTrue(view.Options[1].Enabled);
        }

        [Test]
        public void Build_余量为0且灯匣有油壶_显示提示与看前路_补油后即时更新()
        {
            var save = MakeSave();
            var trip = MakeTrip();
            trip.LevelIndex = 1;
            trip.Oil = 3;
            trip.Box = ItemCatalog.Make("oil_pot");
            var next = PlanBottom();
            var view = PlatformView.Build(trip, save, next);
            Assert.AreEqual(0, view.Margin);
            StringAssert.Contains("进第三间就会灯灭", view.Lines[0].Text);
            Assert.AreEqual("先用油壶补油", view.Options[1].Sub);
            Assert.IsTrue(view.Options[2].Enabled);

            Assert.IsTrue(Trip.UseOilPotOnPlatform(trip).Ok);
            Assert.IsNull(trip.Box);
            var after = PlatformView.Build(trip, save, next);
            Assert.AreEqual(2, after.Margin);
            Assert.AreEqual(Spirit.Lines["platform_margin"][0], after.Lines[0].Text);
            Assert.IsTrue(after.Options[2].Enabled);
        }

        [Test]
        public void Build_井底nextPlan为null_只留回井与专属余量句()
        {
            var save = MakeSave();
            save.M1 = true;
            save.M3 = true;
            var trip = MakeTrip();
            trip.LevelIndex = 2;
            trip.Oil = 2;
            trip.Scouted = true;
            var view = PlatformView.Build(trip, save, null);

            Assert.AreEqual("井底", view.LevelName);
            Assert.AreEqual(2, view.Oil);
            Assert.AreEqual(0, view.Need);
            Assert.AreEqual(2, view.Have);
            Assert.AreEqual(2, view.Margin);
            Assert.AreEqual(3, view.Lines.Count);
            Assert.AreEqual("margin", view.Lines[0].Key);
            Assert.AreEqual("premonition", view.Lines[1].Key);
            Assert.AreEqual("memory", view.Lines[2].Key);
            Assert.AreEqual("到井底了，这趟只能回井。", view.Lines[0].Text);
            Assert.AreEqual("", view.Lines[1].Text);
            Assert.AreEqual("", view.Lines[2].Text);

            Assert.AreEqual(1, view.Options.Count);
            Assert.AreEqual("return", view.Options[0].Id);
            Assert.AreEqual("回井", view.Options[0].Label);
            Assert.AreEqual("带走全部，本趟结束", view.Options[0].Sub);
            Assert.IsTrue(view.Options[0].Enabled);
            Assert.IsNull(view.ScoutFacts);

            Assert.AreEqual(3, view.MemoryIcons.Count);
            foreach (var icon in view.MemoryIcons) Assert.IsFalse(icon.AvailableNext);
            Assert.IsTrue(view.MemoryIcons[0].Recalled);
            Assert.IsFalse(view.MemoryIcons[1].Recalled);
            Assert.IsTrue(view.MemoryIcons[2].Recalled);
        }

        [Test]
        public void Build_已看前路_带出事实且不可再看()
        {
            var plan = PlanDark();
            var trip = MakeTrip();
            trip.Oil = 4;
            trip.Scouted = true;
            var view = PlatformView.Build(trip, MakeSave(), plan);

            Assert.IsNotNull(view.ScoutFacts);
            Assert.AreEqual(3, view.ScoutFacts.Rooms.Count);
            Assert.AreEqual("relic", view.ScoutFacts.Rooms[0].Type);
            Assert.IsNull(view.ScoutFacts.Rooms[0].Wake);
            Assert.IsTrue(view.ScoutFacts.Rooms[0].HasTool);
            Assert.AreEqual(1, view.ScoutFacts.Rooms[0].RelicCount);
            Assert.AreEqual("wick", view.ScoutFacts.Rooms[2].Type);
            Assert.AreEqual("water", view.ScoutFacts.Rooms[2].Wake);
            Assert.AreEqual(3, view.Options.Count);
            Assert.IsFalse(view.Options[2].Enabled, "看过一次后不能再看");
            Assert.AreEqual("火不够亮，看不清下面。", view.Options[2].Sub);
        }

        [Test]
        public void Facts_正确数出用具与旧物()
        {
            var plan = new LevelPlan { LevelIndex = 1, HasWick = true };
            plan.Rooms.Add(MakeRoom("relic", null,
                MakePickup(ItemCatalog.Make("spool")),
                MakePickup(ItemCatalog.Make("cup_half")),
                MakePickup(ItemCatalog.Make("oil_pot"))));
            plan.Rooms.Add(MakeRoom("water", null));
            plan.Rooms.Add(MakeRoom("wick", "water", MakePickup(ItemCatalog.Make("saucer"))));

            var facts = PlatformView.Facts(plan);
            Assert.IsNotNull(facts);
            Assert.AreEqual(3, facts.Rooms.Count);
            Assert.AreEqual("relic", facts.Rooms[0].Type);
            Assert.IsNull(facts.Rooms[0].Wake);
            Assert.IsTrue(facts.Rooms[0].HasTool);
            Assert.AreEqual(2, facts.Rooms[0].RelicCount);
            Assert.AreEqual("water", facts.Rooms[1].Type);
            Assert.IsFalse(facts.Rooms[1].HasTool);
            Assert.AreEqual(0, facts.Rooms[1].RelicCount);
            Assert.AreEqual("wick", facts.Rooms[2].Type);
            Assert.AreEqual("water", facts.Rooms[2].Wake);
            Assert.IsFalse(facts.Rooms[2].HasTool);
            Assert.AreEqual(1, facts.Rooms[2].RelicCount);
        }

        [Test]
        public void Facts_null返回null_缺字段与空物品不崩()
        {
            Assert.IsNull(PlatformView.Facts(null));
            var plan = new LevelPlan { LevelIndex = 1 };
            plan.Rooms.Add(new RoomInstance { Type = "rock", Wake = null, Pickups = null });
            var second = new RoomInstance { Type = "relic", Wake = null, Pickups = new List<Pickup>() };
            second.Pickups.Add(new Pickup { Item = ItemCatalog.Make("oil_pot") });
            second.Pickups.Add(new Pickup { Item = null });
            second.Pickups.Add(null);
            plan.Rooms.Add(second);

            var facts = PlatformView.Facts(plan);
            Assert.AreEqual(2, facts.Rooms.Count);
            Assert.AreEqual("rock", facts.Rooms[0].Type);
            Assert.IsFalse(facts.Rooms[0].HasTool);
            Assert.AreEqual(0, facts.Rooms[0].RelicCount);
            Assert.AreEqual("relic", facts.Rooms[1].Type);
            Assert.IsTrue(facts.Rooms[1].HasTool);
            Assert.AreEqual(0, facts.Rooms[1].RelicCount);
        }

        [Test]
        public void NextMemory_四种情形()
        {
            var trip = MakeTrip();
            // 1) 浅井井台、未想起 m1 → m1
            Assert.AreEqual("m1", PlatformView.NextMemory(trip, MakeSave()));
            // m1 已想起，浅井井台 → null
            var saveM1 = MakeSave();
            saveM1.M1 = true;
            Assert.IsNull(PlatformView.NextMemory(trip, saveM1));

            // 2) 暗河井台、m2 未想起 → m2
            trip.LevelIndex = 1;
            trip.Pack.Add(ItemCatalog.Make("wick_0"));
            Assert.AreEqual("m2", PlatformView.NextMemory(trip, saveM1));

            // 3) 暗河井台、m2 已想起、带两枚灯芯、m3 未想起 → m3
            var saveM12 = MakeSave();
            saveM12.M1 = true;
            saveM12.M2 = true;
            trip.Pack.Add(ItemCatalog.Make("wick_1"));
            Assert.AreEqual("m3", PlatformView.NextMemory(trip, saveM12));
            // m3 已想起 → null
            var saveAll = MakeSave();
            saveAll.M1 = true;
            saveAll.M2 = true;
            saveAll.M3 = true;
            Assert.IsNull(PlatformView.NextMemory(trip, saveAll));
            // 只有一枚在身上时，下一层还有不同的灯芯才可达成 m3。
            trip.Pack.RemoveAt(1);
            Assert.AreEqual("m3", PlatformView.NextMemory(trip, saveM12));
            saveM12.WickDelivered[2] = true;
            Assert.IsNull(PlatformView.NextMemory(trip, saveM12));

            // 4) 井底井台（无下一层）→ null
            trip.LevelIndex = 2;
            trip.Pack.Add(ItemCatalog.Make("wick_1"));
            Assert.IsNull(PlatformView.NextMemory(trip, MakeSave()));
        }

        [Test]
        public void NextMemory_三枚灯芯已入架_浅井井台指向m3_已想起则null()
        {
            var save = MakeSave();
            save.M1 = true;
            save.M2 = true;
            save.WickDelivered[0] = true;
            save.WickDelivered[1] = true;
            save.WickDelivered[2] = true;
            var trip = MakeTrip(); // 浅井井台：LevelIndex 0、本趟没带灯芯
            Assert.AreEqual(0, trip.LevelIndex);
            Assert.AreEqual(0, trip.WicksThisTrip);

            Assert.AreEqual("m3", PlatformView.NextMemory(trip, save));

            // m3 已想起 → null，不重复提示
            save.M3 = true;
            Assert.IsNull(PlatformView.NextMemory(trip, save));

            // 井底灯芯未带回时不能补得记忆三。
            save.M3 = false;
            save.WickDelivered[2] = false;
            Assert.IsNull(PlatformView.NextMemory(trip, save));
        }

        [Test]
        public void Build_记忆图标与NextMemory一致()
        {
            var save = MakeSave();
            save.M1 = true;
            save.M2 = true;
            var trip = MakeTrip();
            trip.LevelIndex = 1;
            trip.Oil = 3;
            trip.Pack.Add(ItemCatalog.Make("wick_0"));
            trip.Pack.Add(ItemCatalog.Make("wick_1"));

            var view = PlatformView.Build(trip, save, PlanBottom());
            Assert.AreEqual(Spirit.Lines["platform_memory"][0], view.Lines[2].Text);
            Assert.IsFalse(view.MemoryIcons[0].AvailableNext);
            Assert.IsFalse(view.MemoryIcons[1].AvailableNext);
            Assert.IsTrue(view.MemoryIcons[2].AvailableNext);
            Assert.IsTrue(view.MemoryIcons[0].Recalled);
            Assert.IsTrue(view.MemoryIcons[1].Recalled);
            Assert.IsFalse(view.MemoryIcons[2].Recalled);

            // 全部想起后记忆句为空字符串，图标全部常亮且无可达成
            var saveAll = MakeSave();
            saveAll.M1 = true;
            saveAll.M2 = true;
            saveAll.M3 = true;
            var view2 = PlatformView.Build(trip, saveAll, PlanBottom());
            Assert.AreEqual("", view2.Lines[2].Text);
            foreach (var icon in view2.MemoryIcons)
            {
                Assert.IsTrue(icon.Recalled);
                Assert.IsFalse(icon.AvailableNext);
            }
        }

        [Test]
        public void Build_只有一枚在身上且前方能取得不同灯芯_有条件提示记忆三()
        {
            var save = MakeSave();
            save.M1 = true;
            save.M2 = true;
            var trip = MakeTrip();
            trip.LevelIndex = 1;
            trip.WicksThisTrip = 2;

            var droppedBoth = PlatformView.Build(trip, save, PlanBottom());
            Assert.IsFalse(droppedBoth.MemoryIcons[2].AvailableNext);
            Assert.IsEmpty(droppedBoth.Lines[2].Text);

            trip.Pack.Add(ItemCatalog.Make("wick_1"));
            var nextHasWick = PlatformView.Build(trip, save, PlanBottom());
            Assert.IsTrue(nextHasWick.MemoryIcons[2].AvailableNext);
            StringAssert.Contains("带着两枚灯芯到井台", nextHasWick.Lines[2].Text);

            var nextHasNoWick = PlatformView.Build(trip, save, PlanBottom(true));
            Assert.IsFalse(nextHasNoWick.MemoryIcons[2].AvailableNext);
            Assert.IsEmpty(nextHasNoWick.Lines[2].Text);

            trip.Pack[0] = ItemCatalog.Make("wick_2");
            var onlySameWick = PlatformView.Build(trip, save, PlanBottom());
            Assert.IsFalse(onlySameWick.MemoryIcons[2].AvailableNext);
            Assert.IsEmpty(onlySameWick.Lines[2].Text);
        }

        [Test]
        public void Build_三枚灯芯已入架_记忆图标与提示指向m3()
        {
            var save = MakeSave();
            save.M1 = true;
            save.M2 = true;
            save.WickDelivered[0] = true;
            save.WickDelivered[1] = true;
            save.WickDelivered[2] = true;
            var trip = MakeTrip();
            trip.LevelIndex = 0;
            trip.WicksThisTrip = 0;

            var view = PlatformView.Build(trip, save, PlanDark());
            Assert.IsFalse(view.MemoryIcons[0].AvailableNext);
            Assert.IsFalse(view.MemoryIcons[1].AvailableNext);
            Assert.IsTrue(view.MemoryIcons[2].AvailableNext);
            Assert.IsFalse(view.MemoryIcons[2].Recalled);
            Assert.AreEqual(Spirit.Lines["platform_memory"][0], view.Lines[2].Text);

            // m3 已想起后不再提示
            save.M3 = true;
            var view2 = PlatformView.Build(trip, save, PlanDark());
            Assert.IsFalse(view2.MemoryIcons[2].AvailableNext);
            Assert.IsTrue(view2.MemoryIcons[2].Recalled);
            Assert.AreEqual("", view2.Lines[2].Text);
        }

        [Test]
        public void Build_三枚灯芯已入架且M1未想起_浅井井台m1与m3图标均可达成()
        {
            var save = MakeSave();
            save.M1 = false;
            save.M2 = true;
            save.M3 = false;
            save.WickDelivered[0] = true;
            save.WickDelivered[1] = true;
            save.WickDelivered[2] = true;
            var trip = MakeTrip(); // 浅井井台、本趟没带灯芯
            trip.Oil = 4;
            trip.LevelIndex = 0;
            trip.WicksThisTrip = 0;

            Assert.AreEqual("m1", PlatformView.NextMemory(trip, save));
            var view = PlatformView.Build(trip, save, PlanDark());
            Assert.IsTrue(view.MemoryIcons[0].AvailableNext);
            Assert.IsFalse(view.MemoryIcons[1].AvailableNext);
            Assert.IsTrue(view.MemoryIcons[2].AvailableNext);
            Assert.IsFalse(string.IsNullOrEmpty(view.Lines[2].Text));
        }

        [Test]
        public void Preview_前后油量与余量()
        {
            var trip = MakeTrip();
            trip.Oil = 4;
            var p1 = PlatformView.Preview(trip, PlanDark());
            Assert.AreEqual(3, p1.OilAfter);
            Assert.AreEqual(3, p1.Need);
            Assert.AreEqual(0, p1.MarginAfter);

            trip.Oil = 5;
            var p2 = PlatformView.Preview(trip, PlanDark());
            Assert.AreEqual(4, p2.OilAfter);
            Assert.AreEqual(3, p2.Need);
            Assert.AreEqual(1, p2.MarginAfter);

            trip.Oil = 3;
            var p3 = PlatformView.Preview(trip, PlanDark());
            Assert.AreEqual(2, p3.OilAfter);
            Assert.AreEqual(3, p3.Need);
            Assert.AreEqual(-1, p3.MarginAfter);

            // 油为 0 时不出现负数
            trip.Oil = 0;
            var p4 = PlatformView.Preview(trip, PlanDark());
            Assert.AreEqual(0, p4.OilAfter);
            Assert.AreEqual(3, p4.Need);
            Assert.AreEqual(-3, p4.MarginAfter);

            // 井底也要预留三间房的油。
            trip.Oil = 1;
            var p5 = PlatformView.Preview(trip, PlanBottom());
            Assert.AreEqual(0, p5.OilAfter);
            Assert.AreEqual(3, p5.Need);
            Assert.AreEqual(-3, p5.MarginAfter);

            // nextPlan 为 null
            trip.Oil = 2;
            var p6 = PlatformView.Preview(trip, null);
            Assert.AreEqual(1, p6.OilAfter);
            Assert.AreEqual(0, p6.Need);
            Assert.AreEqual(1, p6.MarginAfter);
        }
    }
}
