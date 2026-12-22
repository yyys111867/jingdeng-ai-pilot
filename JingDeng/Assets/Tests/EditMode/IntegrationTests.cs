// 跨模块集成测试：由主持编写，不属于任何一组。
// 只按 docs/开发契约-CSharp-v1.md 的约定调用三组模块，验证「拼起来真的能跑通一趟」。

using System;
using System.Collections.Generic;
using System.Linq;
using JingDeng.Core;
using NUnit.Framework;

namespace JingDeng.Core.Tests
{
    [TestFixture]
    public class IntegrationTests
    {
        private static void RunLevel(TripState trip, TripPlan plan, int levelIndex, Action<RoomInstance, int, TripState> onRoom = null)
        {
            var level = plan.Levels[levelIndex];
            for (var i = 0; i < level.Rooms.Count; i++)
            {
                var room = level.Rooms[i];
                Trip.EnterRoom(trip, room);
                if (onRoom != null) onRoom(room, i, trip);
            }
        }

        private static int UsedSlots(TripState trip) => trip.Pack.Sum(it => it.Size);

        [Test]
        public void 三层各三间_每层最后一间有灯芯()
        {
            var save = Save.CreateDefault();
            var plan = Levels.PlanTrip(save, 20261216, false);
            Assert.AreEqual(3, plan.Levels.Count);

            var shallow = plan.Levels[0];
            var dark = plan.Levels[1];
            var bottom = plan.Levels[2];

            CollectionAssert.AreEqual(new[] { "relic", "rock", "wick" }, shallow.Rooms.Select(r => r.Type).ToArray());
            Assert.AreEqual("water", shallow.Rooms[2].Wake);
            Assert.IsNotNull(shallow.Rooms[2].Wick, "浅井灯芯房必须有灯芯");
            Assert.IsTrue(shallow.HasWick);

            CollectionAssert.AreEqual(new[] { "relic", "water", "wick" }, dark.Rooms.Select(r => r.Type).ToArray());
            Assert.IsTrue(dark.Rooms[2].Wake == "water" || dark.Rooms[2].Wake == "rock");
            Assert.IsTrue(dark.HasWick);

            CollectionAssert.AreEqual(new[] { "relic", "water", "wick" }, bottom.Rooms.Select(r => r.Type).ToArray());
            Assert.AreEqual("wick_2", bottom.Rooms[2].Wick.Item.Id);
            Assert.IsTrue(bottom.HasWick);
        }

        [Test]
        public void 同一种子可重放()
        {
            var save = Save.CreateDefault();
            var a = Levels.PlanTrip(save, 777, false);
            var b = Levels.PlanTrip(save, 777, false);
            var sigA = a.Levels.SelectMany(l => l.Rooms).Select(r => r.LayoutId + "|" + r.Type + "|" + r.Wake + "|" + string.Join(",", r.Pickups.Select(p => p.Item.Id))).ToArray();
            var sigB = b.Levels.SelectMany(l => l.Rooms).Select(r => r.LayoutId + "|" + r.Type + "|" + r.Wake + "|" + string.Join(",", r.Pickups.Select(p => p.Item.Id))).ToArray();
            CollectionAssert.AreEqual(sigA, sigB);
        }

        [Test]
        public void 一趟带回两枚灯芯_灯油账背篓四格与三段记忆()
        {
            var save = Save.CreateDefault();
            var plan = Levels.PlanTrip(save, 42, true);
            var trip = Trip.Start(save, 42);
            Assert.AreEqual(Tuning.OilMax, trip.Oil);

            // 带上首趟的油壶，进浅井灯芯房后用掉。
            RunLevel(trip, plan, 0, (room, i, t) =>
            {
                if (i == 0) Assert.IsTrue(Trip.PickUp(t, room.Pickups.FindIndex(p => p.Item.Id == "oil_pot")).Ok);
                if (room.Type == "wick")
                {
                    Assert.IsTrue(Trip.UseSelected(t).Ok);
                    Assert.IsTrue(Trip.TakeWick(t).Ok);
                }
            });
            Assert.AreEqual(4, trip.Oil, "5 - 3 间房 + 油壶 2 格 = 4");
            Assert.AreEqual(1, trip.WicksThisTrip);
            Assert.AreEqual(2, UsedSlots(trip));

            Trip.ReachPlatform(trip, save);
            Assert.AreEqual(5, trip.Oil, "井台补油不超过上限");
            Assert.AreEqual("platform", trip.Phase);
            Assert.IsFalse(save.M1, "还没到暗河井台");

            var m = Trip.Margin(trip, plan.Levels[1].Rooms.Count);
            Assert.AreEqual(3, m.Item1);
            Assert.AreEqual(5, m.Item2);
            Assert.AreEqual(2, m.Item3);
            Assert.IsTrue(Trip.CanScout(trip, 3));

            // 暗河：第二枚灯芯，背篓 4/4
            Trip.Descend(trip);
            RunLevel(trip, plan, 1, (room, i, t) => { if (room.Type == "wick") Trip.TakeWick(t); });
            Assert.AreEqual(2, trip.WicksThisTrip);
            Assert.AreEqual(Tuning.PackSlots, UsedSlots(trip), "两枚灯芯占满 4 格");

            Trip.ReachPlatform(trip, save);
            Assert.IsTrue(save.M1, "暗河井台 = 记忆一");
            Assert.IsTrue(save.M3, "同一趟带着两枚灯芯踏上井台 = 记忆三");
            Assert.IsFalse(save.M2);

            // 井底：背篓已满，第三枚灯芯和大旧物都拿不下。
            Trip.Descend(trip);
            RunLevel(trip, plan, 2, (room, i, t) =>
            {
                Assert.Greater(t.Oil, 0, "进房时灯不能灭");
                if (room.Wick != null)
                {
                    Assert.AreEqual("full", Trip.TakeWick(t).Reason);
                    Assert.IsFalse(room.Wick.Taken);
                    Assert.IsFalse(room.Awake);
                }
                var big = room.Pickups.FindIndex(p => p.Item.Size == 2 && p.Item.Kind == ItemKind.Relic);
                if (big >= 0)
                {
                    var before = t.Pack.Count;
                    Assert.AreEqual("full", Trip.PickUp(t, big).Reason);
                    Assert.AreEqual(before, t.Pack.Count, "放不下就不能拿");
                }
            });
            Trip.ReachPlatform(trip, save);
            Assert.IsTrue(save.M2, "井底井台 = 记忆二");

            Trip.ReturnToHub(trip, save);
            Assert.AreEqual("settled", trip.Phase);
            Assert.IsTrue(save.WickDelivered[0]);
            Assert.IsTrue(save.WickDelivered[1]);
            Assert.IsFalse(save.WickDelivered[2]);
            Assert.AreEqual(1, save.Trips);
        }

        [Test]
        public void 分两趟带回三枚灯芯_结局存档后继续收集()
        {
            var save = Save.CreateDefault();
            var first = Trip.Start(save, 42);
            var plan = Levels.PlanTrip(save, 42, true);
            RunLevel(first, plan, 0, (room, i, trip) =>
            {
                if (i == 0) Assert.IsTrue(Trip.PickUp(trip, room.Pickups.FindIndex(p => p.Item.Id == "oil_pot")).Ok);
                if (room.Wick != null) Assert.IsTrue(Trip.UseSelected(trip).Ok);
            });
            Trip.ReachPlatform(first, save);
            for (var li = 1; li < Tuning.LevelCount; li++)
            {
                Trip.Descend(first);
                RunLevel(first, plan, li, (room, i, trip) =>
                {
                    Assert.Greater(trip.Oil, 0, "进房时灯不能灭");
                    if (room.Wick != null) Assert.IsTrue(Trip.TakeWick(trip).Ok);
                });
                Trip.ReachPlatform(first, save);
            }
            Trip.ReturnToHub(first, save);
            CollectionAssert.AreEqual(new[] { false, true, true }, save.WickDelivered);
            Assert.IsFalse(Ending.CanLight(save));

            var second = Trip.Start(save, 5);
            var nextPlan = Levels.PlanTrip(save, 5, false);
            RunLevel(second, nextPlan, 0, (room, i, trip) =>
            {
                if (room.Wick != null) Assert.IsTrue(Trip.TakeWick(trip).Ok);
            });
            Trip.ReachPlatform(second, save);
            Trip.ReturnToHub(second, save);
            Assert.IsTrue(Ending.CanLight(save));
            Assert.AreEqual(3, Ending.Build(save).MemoryCount);

            // 表现层点灯时写入此字段。重载后仍可出发并补失物架。
            save.LampLit = true;
            save = Save.FromText(Save.ToText(save));
            Assert.IsTrue(save.LampLit);
            Assert.IsFalse(Ending.CanLight(save));
            var third = Trip.Start(save, 11);
            var afterEnding = Levels.PlanTrip(save, 11, false);
            Assert.IsFalse(afterEnding.Levels.Any(level => level.HasWick));
            RunLevel(third, afterEnding, 0, (room, i, trip) =>
            {
                var pickup = room.Pickups.FindIndex(p => p.Item.Id == "cup_half");
                if (pickup >= 0) Assert.IsTrue(Trip.PickUp(trip, pickup).Ok);
            });
            Trip.ReachPlatform(third, save);
            Trip.ReturnToHub(third, save);
            CollectionAssert.Contains(save.Shelf, "cup_half");
            Assert.IsTrue(save.LampLit);
            Assert.AreEqual(3, save.Trips);
        }

        [Test]
        public void 失败一趟_旧物回池灯芯回原位用具消失_灯匣用具跨趟保留()
        {
            var save = Save.CreateDefault();
            var plan = Levels.PlanTrip(save, 99, false);
            var trip = Trip.Start(save, 99);

            var relicRoom = plan.Levels[0].Rooms[0];
            Trip.EnterRoom(trip, relicRoom);
            var relicIdx = relicRoom.Pickups.FindIndex(p => p.Item.Kind == ItemKind.Relic);
            var toolIdx = relicRoom.Pickups.FindIndex(p => p.Item.Kind == ItemKind.Tool);
            if (relicIdx >= 0) Assert.IsTrue(Trip.PickUp(trip, relicIdx).Ok);
            if (toolIdx >= 0)
            {
                Assert.IsTrue(Trip.PickUp(trip, toolIdx).Ok);
                trip.Selected = trip.Pack.FindIndex(it => it.Id == "oil_pot");
                Assert.IsTrue(Trip.BoxSwapSelected(trip).Ok);
                Assert.IsNotNull(trip.Box);
                Assert.AreEqual("oil_pot", trip.Box.Id);
            }

            RunLevel(trip, plan, 0, (room, i, t) => { if (room.Type == "wick") Trip.TakeWick(t); });

            Trip.Fail(trip, save, "oil_out");
            Assert.AreEqual("settled", trip.Phase);
            Assert.IsFalse(save.WickDelivered[0], "灯芯回原位");
            Assert.AreEqual(0, save.Shelf.Count, "背篓里的旧物回池，不入架");
            Assert.AreEqual(1, save.Failures);
            Assert.AreEqual("oil_out", save.LastFailReason);
            if (toolIdx >= 0)
            {
                Assert.IsNotNull(save.Box);
                Assert.AreEqual("oil_pot", save.Box.Id, "灯匣里的用具带出来");
            }

            // 下一趟：灯匣里那只油壶还在
            var trip2 = Trip.Start(save, 100);
            if (toolIdx >= 0) Assert.AreEqual("oil_pot", trip2.Box.Id);
            Assert.AreEqual(Tuning.OilMax, trip2.Oil);
            Assert.AreEqual(0, trip2.Pack.Count);
        }

        [Test]
        public void 井台界面数据_余量前路事实记忆提示与三选一()
        {
            var save = Save.CreateDefault();
            var plan = Levels.PlanTrip(save, 5, false);
            var trip = Trip.Start(save, 5);
            RunLevel(trip, plan, 0, (room, i, t) => { if (room.Type == "wick") Trip.TakeWick(t); });
            Trip.ReachPlatform(trip, save);

            var next = plan.Levels[1];
            var view = PlatformView.Build(trip, save, next);
            Assert.AreEqual(3, view.Need);
            Assert.AreEqual(trip.Oil, view.Have);
            Assert.AreEqual(view.Have - 3, view.Margin);
            Assert.AreEqual(3, view.Lines.Count);
            CollectionAssert.AreEqual(new[] { "return", "descend", "scout" }, view.Options.Select(o => o.Id).ToArray());
            Assert.IsNull(view.ScoutFacts, "没买之前不给前路");
            Assert.AreEqual(3, view.MemoryIcons.Count);

            var preview = PlatformView.Preview(trip, next);
            Assert.AreEqual(trip.Oil - 1, preview.OilAfter);
            Assert.AreEqual(3, preview.Need);

            Assert.IsTrue(Trip.Scout(trip, next.Rooms.Count).Ok);
            var after = PlatformView.Build(trip, save, next);
            Assert.IsNotNull(after.ScoutFacts, "买了就给前路事实");
            Assert.AreEqual(next.Rooms.Count, after.ScoutFacts.Rooms.Count);

            // 井底井台：没有下一层
            var bottomView = PlatformView.Build(trip, save, null);
            Assert.AreEqual(0, bottomView.Need);
            CollectionAssert.AreEqual(new[] { "return" }, bottomView.Options.Select(o => o.Id).ToArray());
            Assert.IsNull(bottomView.ScoutFacts);
        }

        [Test]
        public void 轻危险_落石掉顶件_井影拿顶件_灯匣不受影响()
        {
            var save = Save.CreateDefault();
            var plan = Levels.PlanTrip(save, 11, false);
            var trip = Trip.Start(save, 11);
            var room = plan.Levels[0].Rooms[0];
            Trip.EnterRoom(trip, room);
            var relicIdx = room.Pickups.FindIndex(p => p.Item.Kind == ItemKind.Relic);
            if (relicIdx >= 0) Trip.PickUp(trip, relicIdx);

            var oilBefore = trip.Oil;
            var topBefore = trip.Pack.Count > 0 ? trip.Pack[trip.Pack.Count - 1] : null;
            var packLenBefore = trip.Pack.Count;
            Trip.HitByRock(trip, null);
            Assert.AreEqual(oilBefore - 1, trip.Oil, "被砸灯油 -1");
            if (topBefore != null)
            {
                Assert.AreEqual(packLenBefore - 1, trip.Pack.Count, "顶件掉了");
                Assert.IsTrue(room.Drops.Exists(d => ReferenceEquals(d.Item, topBefore)), "掉在原地");
            }

            // 井影：空背篓时改为灯油 -1
            var oil2 = trip.Oil;
            Trip.TouchedByShadow(trip);
            Assert.AreEqual(oil2 - 1, trip.Oil, "背篓空时井影改为灯油 -1");
        }

        [Test]
        public void 灯芯与大件装不进灯匣()
        {
            Assert.IsFalse(ItemCatalog.FitsInBox(ItemCatalog.Make("wick_0")));
            Assert.IsFalse(ItemCatalog.FitsInBox(ItemCatalog.Make("tray_wood")));
            Assert.IsTrue(ItemCatalog.FitsInBox(ItemCatalog.Make("cup_half")));
            Assert.IsTrue(ItemCatalog.FitsInBox(ItemCatalog.Make("oil_pot")));
        }

        [Test]
        public void 灯灵台词表与十二条引导齐全()
        {
            foreach (var key in Spirit.EventKeys)
            {
                Assert.IsTrue(Spirit.Lines.ContainsKey(key), "缺台词：" + key);
                Assert.Greater(Spirit.Lines[key].Length, 0, "台词表为空：" + key);
            }
            Assert.AreEqual(12, Tutorial.Steps.Count);
        }

        [Test]
        public void 用具与丢弃_油壶加二油_丢弃后顶件下移()
        {
            var save = Save.CreateDefault();
            var plan = Levels.PlanTrip(save, 13, false);
            var trip = Trip.Start(save, 13);
            var room = plan.Levels[0].Rooms[0];
            Trip.EnterRoom(trip, room);

            var toolIdx = room.Pickups.FindIndex(p => p.Item.Kind == ItemKind.Tool);
            if (toolIdx >= 0)
            {
                Trip.PickUp(trip, toolIdx);
                trip.Selected = trip.Pack.FindIndex(it => it.Id == "oil_pot");
                var oil = trip.Oil;
                Assert.IsTrue(Trip.UseSelected(trip).Ok);
                Assert.AreEqual(Math.Min(Tuning.OilMax, oil + 2), trip.Oil);
                Assert.IsFalse(trip.Pack.Exists(it => it.Id == "oil_pot"), "用完即消失");
            }

            var relicIdx = room.Pickups.FindIndex(p => p.Item.Kind == ItemKind.Relic && !p.Taken);
            if (relicIdx >= 0)
            {
                Trip.PickUp(trip, relicIdx);
                var n = trip.Pack.Count;
                trip.Selected = trip.Pack.Count - 1;
                Trip.DiscardSelected(trip, null);
                Assert.AreEqual(n - 1, trip.Pack.Count);
            }
        }
    }
}
