using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace JingDeng.Core.Tests
{
    [TestFixture]
    public class CoreTests
    {
        private static readonly string NL = ((char)10).ToString();

        private static Item It(string id) => ItemCatalog.Make(id);

        private static Pickup Pk(string id, bool hidden = false)
        {
            return new Pickup { Item = It(id), Tx = 1, Ty = 1, Hidden = hidden, Taken = false };
        }

        private static WickSlot Wk(string id)
        {
            return new WickSlot { Item = It(id), Tx = 2, Ty = 2, Taken = false };
        }

        private static RoomInstance MakeRoom(
            string type = "relic",
            string wake = null,
            int levelIndex = 0,
            int index = 0,
            List<Pickup> pickups = null,
            WickSlot wick = null)
        {
            return new RoomInstance
            {
                Type = type,
                Wake = wake,
                LevelIndex = levelIndex,
                Index = index,
                Spawn = new GridPos(1, 1),
                Exit = new GridPos(5, 5),
                Pickups = pickups ?? new List<Pickup>(),
                Wick = wick,
                Drops = new List<Drop>(),
                RockLanes = new List<RockLane>(),
                Awake = false,
                Elapsed = 0f
            };
        }

        private static List<LogEntry> Events(TripState trip, string evt)
        {
            return trip.Log.Where(e => e.Event == evt).ToList();
        }

        private static LogEntry LastEvent(TripState trip)
        {
            return trip.Log[trip.Log.Count - 1];
        }

        // ---------- Backpack ----------

        [Test]
        public void Backpack_UsedSlots_AccumulatesSize_WithFourSlotCap()
        {
            Assert.AreEqual(0, Backpack.UsedSlots(new List<Item>()));
            Assert.AreEqual(0, Backpack.UsedSlots(null));
            var cup = It("cup_half");
            var big = It("tray_wood");
            Assert.AreEqual(2, big.Size);
            Assert.AreEqual(3, Backpack.UsedSlots(new[] { cup, big }));

            var four = new[] { It("cup_half"), It("saucer"), It("spool"), It("oil_pot") };
            Assert.AreEqual(Tuning.PackSlots, Backpack.UsedSlots(four));
            Assert.IsFalse(Backpack.CanAdd(four, It("cup_half")));
            Assert.IsNull(Backpack.Push(four, It("cup_half")));

            // 3 件小件 + 1 件大件 = 5 格，放不下
            var three = new[] { It("cup_half"), It("saucer"), It("spool") };
            Assert.IsFalse(Backpack.CanAdd(three, big));
            Assert.IsNull(Backpack.Push(three, big));

            // 2 件小件 + 1 件大件 = 4 格，放得下；不改原列表
            var two = new[] { It("cup_half"), It("saucer") };
            Assert.IsTrue(Backpack.CanAdd(two, big));
            var pushed = Backpack.Push(two, big);
            Assert.AreEqual(3, pushed.Count);
            Assert.AreEqual(Tuning.PackSlots, Backpack.UsedSlots(pushed));
            Assert.AreEqual(2, two.Length);
        }

        [Test]
        public void Backpack_PushTopTakeTop_StackOrder()
        {
            Assert.IsNull(Backpack.Top(new List<Item>()));
            Assert.IsNull(Backpack.Top(null));
            var a = It("cup_half");
            var b = It("saucer");
            var pack = Backpack.Push(Backpack.Push(new List<Item>(), a), b);
            Assert.AreEqual(b, Backpack.Top(pack));

            var empty = Backpack.TakeTop(new List<Item>());
            Assert.AreEqual(0, empty.pack.Count);
            Assert.IsNull(empty.item);

            var taken = Backpack.TakeTop(pack);
            Assert.AreEqual(b, taken.item);
            CollectionAssert.AreEqual(new[] { a }, taken.pack);
            Assert.AreEqual(2, pack.Count);
        }

        [Test]
        public void Backpack_RemoveAt_MiddleFallsUp_InvalidIndexUnchanged()
        {
            var a = It("cup_half");
            var b = It("saucer");
            var c = It("spool");
            var pack = new List<Item> { a, b, c };
            var mid = Backpack.RemoveAt(pack, 1);
            Assert.AreEqual(b, mid.item);
            CollectionAssert.AreEqual(new[] { a, c }, mid.pack);
            Assert.AreEqual(c, Backpack.Top(mid.pack));

            var invalid = Backpack.RemoveAt(pack, 5);
            Assert.IsNull(invalid.item);
            CollectionAssert.AreEqual(new[] { a, b, c }, invalid.pack);
            Assert.AreEqual(3, pack.Count);
        }

        [Test]
        public void Backpack_ReindexSelection_ReturnsToTop()
        {
            Assert.AreEqual(0, Backpack.ReindexSelection(new List<Item>(), 0));
            var pack = new List<Item> { It("cup_half"), It("saucer"), It("spool") };
            Assert.AreEqual(2, Backpack.ReindexSelection(pack, 0));
            Assert.AreEqual(2, Backpack.ReindexSelection(pack, 99));
            Assert.AreEqual(0, Backpack.ReindexSelection(pack.GetRange(0, 1), 0));
        }

        [Test]
        public void Backpack_SwapWithBox_EmptyBoxPutsIn_NonEmptySwapsToTop()
        {
            var cup = It("cup_half");
            var pot = It("oil_pot");
            var saucer = It("saucer");

            var first = Backpack.SwapWithBox(new[] { cup, pot }, 0, null);
            Assert.AreEqual(cup, first.put);
            Assert.IsNull(first.took);
            Assert.AreEqual(cup, first.box);
            CollectionAssert.AreEqual(new[] { pot }, first.pack);

            var second = Backpack.SwapWithBox(new[] { pot, saucer }, 1, cup);
            Assert.AreEqual(saucer, second.put);
            Assert.AreEqual(cup, second.took);
            Assert.AreEqual(saucer, second.box);
            CollectionAssert.AreEqual(new[] { pot, cup }, second.pack);
            Assert.AreEqual(cup, second.pack[second.pack.Count - 1]);
        }

        [Test]
        public void Backpack_SwapWithBox_RejectsWickBigAndInvalidIndex()
        {
            var pack = new List<Item> { It("wick_0"), It("tray_wood") };
            Assert.IsNull(Backpack.SwapWithBox(pack, 0, null).pack);
            Assert.IsNull(Backpack.SwapWithBox(pack, 1, null).pack);
            Assert.IsNull(Backpack.SwapWithBox(pack, 9, null).pack);
            Assert.AreEqual("wick_0", pack[0].Id);
            Assert.AreEqual("tray_wood", pack[1].Id);
        }

        // ---------- Oil ----------

        [Test]
        public void Oil_Spend_ToZeroLogsOilOut_To1LogsOilLow()
        {
            var trip = new TripState { Oil = 2, Log = new List<LogEntry>() };
            Oil.Spend(trip, 1, "enter_room");
            Assert.AreEqual(1, trip.Oil);
            Assert.AreEqual("oil_low", LastEvent(trip).Event);

            Oil.Spend(trip, 5, "test");
            Assert.AreEqual(0, trip.Oil);
            Assert.AreEqual("oil_out", LastEvent(trip).Event);

            // 已经是 0 时再扣不变成负数、不重复记 oil_out
            var len = trip.Log.Count;
            Oil.Spend(trip, 1, "again");
            Assert.AreEqual(0, trip.Oil);
            Assert.AreEqual(len, trip.Log.Count);

            var jump = new TripState { Oil = 5, Log = new List<LogEntry>() };
            Oil.Spend(jump, 5, "big");
            Assert.AreEqual(0, jump.Oil);
            Assert.AreEqual("oil_out", LastEvent(jump).Event);
            Assert.AreEqual(0, Events(jump, "oil_low").Count);
        }

        [Test]
        public void Oil_Add_CapsAtMax()
        {
            var trip = new TripState { Oil = 4, Log = new List<LogEntry>() };
            Oil.Add(trip, 2, "platform");
            Assert.AreEqual(Tuning.OilMax, trip.Oil);
            Oil.Add(trip, 0, "none");
            Assert.AreEqual(Tuning.OilMax, trip.Oil);
        }

        [Test]
        public void Oil_LightTierAndRadius_WindAndVeiled()
        {
            Assert.AreEqual("large", Oil.LightTier(5));
            Assert.AreEqual("large", Oil.LightTier(4));
            Assert.AreEqual("mid", Oil.LightTier(3));
            Assert.AreEqual("mid", Oil.LightTier(2));
            Assert.AreEqual("small", Oil.LightTier(1));
            Assert.AreEqual("small", Oil.LightTier(0));

            Assert.AreEqual(Tuning.LightLarge, Oil.LightRadius(5, false, false));
            Assert.AreEqual(Tuning.LightMid, Oil.LightRadius(3, false, false));
            Assert.AreEqual(Tuning.LightSmall, Oil.LightRadius(1, false, false));

            Assert.AreEqual(Tuning.LightMid, Oil.LightRadius(5, true, false));
            Assert.AreEqual(Tuning.LightSmall, Oil.LightRadius(3, true, false));
            Assert.AreEqual(Tuning.LightSmall, Oil.LightRadius(1, true, false));

            Assert.AreEqual(Tuning.LightVeiled, Oil.LightRadius(5, false, true));
            Assert.AreEqual(Tuning.LightVeiled, Oil.LightRadius(5, true, true));
        }

        // ---------- Trip：出发与进房 ----------

        [Test]
        public void Trip_Start_OilFull_PackEmpty_BoxCarriedFromSave()
        {
            var save = Save.CreateDefault();
            var trip = Trip.Start(save, 42);
            Assert.AreEqual(42, trip.Seed);
            Assert.AreEqual(Tuning.OilStart, trip.Oil);
            Assert.AreEqual(Tuning.OilMax, trip.Oil);
            Assert.AreEqual(0, trip.Pack.Count);
            Assert.AreEqual(0, trip.Selected);
            Assert.IsNull(trip.Box);
            Assert.AreEqual("room", trip.Phase);
            Assert.AreEqual(0, trip.LevelIndex);
            Assert.AreEqual(0, trip.RoomIndex);
            Assert.AreEqual(0, trip.Streak);
            Assert.AreEqual(0, trip.WicksThisTrip);
            Assert.IsNull(trip.Room);
            Assert.IsFalse(trip.Scouted);
            Assert.AreEqual(0, trip.LostItems.Count);
            Assert.IsNull(trip.Result);
            Assert.AreEqual("depart", trip.Log[0].Event);
            Assert.AreEqual(0, trip.Log[0].T);

            save.Box = It("oil_pot");
            var trip2 = Trip.Start(save, 43);
            Assert.AreEqual("oil_pot", trip2.Box.Id);
        }

        [Test]
        public void Trip_EnterRoom_CostsOil_BindsRoomAndSyncsIndex()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            var room = MakeRoom(type: "relic", levelIndex: 0, index: 2);
            Trip.EnterRoom(trip, room);
            Assert.AreEqual(4, trip.Oil);
            Assert.AreSame(room, trip.Room);
            Assert.AreEqual(2, trip.RoomIndex);
            Assert.AreEqual("room", trip.Phase);
            Assert.AreEqual("enter_room", LastEvent(trip).Event);
        }

        [Test]
        public void Trip_EnterRoom_OilReachesZero_LogsOilOut()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            trip.Oil = 1;
            Trip.EnterRoom(trip, MakeRoom(levelIndex: 1, index: 0, type: "rock"));
            Assert.AreEqual(0, trip.Oil);
            Assert.AreEqual(1, trip.LevelIndex);
            Assert.AreEqual("oil_out", LastEvent(trip).Event);
            Assert.AreEqual("room", trip.Phase);
        }

        // ---------- Trip：拾取 ----------

        [Test]
        public void Trip_PickUp_PushesToTop_RejectsTakenInvalidAndFull()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            var room = MakeRoom(pickups: new List<Pickup>
            {
                Pk("cup_half"), Pk("oil_pot"), Pk("saucer"), Pk("spool")
            });
            Trip.EnterRoom(trip, room);

            var r0 = Trip.PickUp(trip, 0);
            Assert.IsTrue(r0.Ok);
            Assert.AreEqual(1, trip.Pack.Count);
            Assert.AreEqual(0, trip.Selected);
            Assert.IsTrue(room.Pickups[0].Taken);
            Assert.AreEqual(1, Events(trip, "pick_up").Count);

            // 重复捡同一件 / 无效下标被拒
            Assert.IsFalse(Trip.PickUp(trip, 0).Ok);
            Assert.IsFalse(Trip.PickUp(trip, 99).Ok);

            var r1 = Trip.PickUp(trip, 1);
            Assert.IsTrue(r1.Ok);
            Assert.AreEqual("oil_pot", Backpack.Top(trip.Pack).Id);
            Assert.AreEqual(1, trip.Selected);
            Assert.AreEqual(1, Events(trip, "tool_found").Count);

            Assert.IsTrue(Trip.PickUp(trip, 2).Ok);
            Assert.IsTrue(Trip.PickUp(trip, 3).Ok);
            Assert.AreEqual(Tuning.PackSlots, Backpack.UsedSlots(trip.Pack));
            Assert.AreEqual(3, trip.Selected);

            // 满格后放不下，且不改状态
            room.Pickups.Add(Pk("cup_half"));
            room.Pickups.Add(Pk("tray_wood"));
            var fullSmall = Trip.PickUp(trip, 4);
            Assert.IsFalse(fullSmall.Ok);
            Assert.AreEqual("full", fullSmall.Reason);
            Assert.IsFalse(room.Pickups[4].Taken);
            var fullBig = Trip.PickUp(trip, 5);
            Assert.IsFalse(fullBig.Ok);
            Assert.AreEqual(4, trip.Pack.Count);
            Assert.AreEqual(4, trip.Oil);
        }

        [Test]
        public void Trip_PickUp_BigItemNeedsTwoSlots()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            var room = MakeRoom(pickups: new List<Pickup>
            {
                Pk("cup_half"), Pk("saucer"), Pk("spool"), Pk("tray_wood")
            });
            Trip.EnterRoom(trip, room);
            Trip.PickUp(trip, 0);
            Trip.PickUp(trip, 1);
            Trip.PickUp(trip, 2);
            Assert.AreEqual(3, Backpack.UsedSlots(trip.Pack));
            var res = Trip.PickUp(trip, 3);
            Assert.IsFalse(res.Ok);
            Assert.AreEqual("full", res.Reason);
            Assert.IsFalse(room.Pickups[3].Taken);

            // 剩 2 格时大件恰好放得下
            var trip2 = Trip.Start(Save.CreateDefault(), 2);
            var room2 = MakeRoom(pickups: new List<Pickup> { Pk("cup_half"), Pk("saucer"), Pk("tray_wood") });
            Trip.EnterRoom(trip2, room2);
            Trip.PickUp(trip2, 0);
            Trip.PickUp(trip2, 1);
            var big = Trip.PickUp(trip2, 2);
            Assert.IsTrue(big.Ok);
            Assert.AreEqual(Tuning.PackSlots, Backpack.UsedSlots(trip2.Pack));
        }

        [Test]
        public void Trip_PickUpDrop_PicksUpAndRejectsWhenFull()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            var room = MakeRoom();
            room.Drops.Add(new Drop { Item = It("oil_pot"), Tx = 3, Ty = 4 });
            Trip.EnterRoom(trip, room);

            var res = Trip.PickUpDrop(trip, 0);
            Assert.IsTrue(res.Ok);
            Assert.AreEqual("oil_pot", Backpack.Top(trip.Pack).Id);
            Assert.AreEqual(0, room.Drops.Count);
            Assert.AreEqual(1, Events(trip, "tool_found").Count);
            Assert.IsFalse(Trip.PickUpDrop(trip, 0).Ok);

            // 背篓满时捡不回，掉落物仍在
            while (trip.Pack.Count < 4) trip.Pack.Add(It("cup_half"));
            room.Drops.Add(new Drop { Item = It("saucer"), Tx = 2, Ty = 2 });
            var full = Trip.PickUpDrop(trip, 0);
            Assert.IsFalse(full.Ok);
            Assert.AreEqual("full", full.Reason);
            Assert.AreEqual(1, room.Drops.Count);
        }

        // ---------- Trip：灯芯 ----------

        [Test]
        public void Trip_TakeWick_AwakesRoomAndCounts()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            var room = MakeRoom(type: "wick", levelIndex: 0, index: 2, wick: Wk("wick_0"));
            Trip.EnterRoom(trip, room);
            trip.Pack = new List<Item> { It("cup_half"), It("saucer") };
            trip.Selected = 0;

            var res = Trip.TakeWick(trip);
            Assert.IsTrue(res.Ok);
            Assert.IsTrue(room.Awake);
            Assert.IsTrue(room.Wick.Taken);
            Assert.AreEqual(Tuning.PackSlots, Backpack.UsedSlots(trip.Pack));
            Assert.AreEqual("wick_0", Backpack.Top(trip.Pack).Id);
            Assert.AreEqual(2, trip.Selected);
            Assert.AreEqual(1, trip.WicksThisTrip);
            Assert.AreEqual("wick_taken", LastEvent(trip).Event);

            // 同一枚灯芯不能再拿
            var again = Trip.TakeWick(trip);
            Assert.IsFalse(again.Ok);
            Assert.AreEqual(1, trip.WicksThisTrip);
        }

        [Test]
        public void Trip_TakeWick_FullPackRejected_NoAwakeNoCount()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            var room = MakeRoom(type: "wick", wick: Wk("wick_0"));
            trip.Pack = new List<Item> { It("cup_half"), It("saucer"), It("spool"), It("oil_pot") };
            Trip.EnterRoom(trip, room);
            var before = trip.Log.Count;
            var res = Trip.TakeWick(trip);
            Assert.IsFalse(res.Ok);
            Assert.AreEqual("full", res.Reason);
            Assert.IsFalse(room.Awake);
            Assert.IsFalse(room.Wick.Taken);
            Assert.AreEqual(0, trip.WicksThisTrip);
            Assert.AreEqual(before, trip.Log.Count);
        }

        [Test]
        public void Trip_TakeWick_RoomWithoutWick_Rejected()
        {
            // 灯芯已入架的层：灯芯房按旧物屋处理，Wick 为 null
            var trip = Trip.Start(Save.CreateDefault(), 1);
            var room = MakeRoom(type: "relic", wake: null, wick: null);
            Trip.EnterRoom(trip, room);
            var before = trip.Log.Count;
            var res = Trip.TakeWick(trip);
            Assert.IsFalse(res.Ok);
            Assert.AreEqual("no_wick", res.Reason);
            Assert.IsFalse(room.Awake);
            Assert.AreEqual(0, trip.WicksThisTrip);
            Assert.AreEqual(0, trip.Pack.Count);
            Assert.AreEqual(before, trip.Log.Count);
        }

        [Test]
        public void Trip_TwoWicksFit_ThirdRejected_TwoWicksPlatformRecallsM1AndM3()
        {
            var save = Save.CreateDefault();
            var trip = Trip.Start(save, 1);
            var roomA = MakeRoom(type: "wick", levelIndex: 0, index: 2, wick: Wk("wick_0"));
            Trip.EnterRoom(trip, roomA);
            Assert.IsTrue(Trip.TakeWick(trip).Ok);

            trip.Phase = "platform";
            Trip.Descend(trip);
            Assert.AreEqual(1, trip.LevelIndex);
            var roomB = MakeRoom(type: "wick", levelIndex: 1, index: 2, wick: Wk("wick_1"));
            Trip.EnterRoom(trip, roomB);
            Assert.IsTrue(Trip.TakeWick(trip).Ok);
            Assert.AreEqual(Tuning.PackSlots, Backpack.UsedSlots(trip.Pack));
            Assert.AreEqual(2, trip.WicksThisTrip);

            trip.Oil = 3;
            trip.Phase = "platform";
            Trip.ReachPlatform(trip, save);
            Assert.IsTrue(save.M1);
            Assert.IsTrue(save.M3);
            Assert.IsFalse(save.M2);
            Assert.AreEqual(2, Events(trip, "memory").Count);

            Trip.Descend(trip);
            var roomC = MakeRoom(type: "wick", levelIndex: 2, index: 0, wick: Wk("wick_2"));
            Trip.EnterRoom(trip, roomC);
            var third = Trip.TakeWick(trip);
            Assert.IsFalse(third.Ok);
            Assert.AreEqual("full", third.Reason);
            Assert.IsFalse(roomC.Awake);
            Assert.AreEqual(2, trip.WicksThisTrip);
        }

        // ---------- Trip：危险 ----------

        [Test]
        public void Trip_HitByRock_CostsOil_DropsTopAtPosition_CanPickBack()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            var room = MakeRoom();
            Trip.EnterRoom(trip, room); // oil 4
            trip.Pack = new List<Item> { It("cup_half"), It("oil_pot") };
            trip.Selected = 1;

            var res = Trip.HitByRock(trip, new GridPos(6, 5));
            Assert.IsTrue(res.Ok);
            Assert.AreEqual("oil_pot", res.Item.Id);
            Assert.AreEqual(3, trip.Oil);
            CollectionAssert.AreEqual(new[] { "cup_half" }, trip.Pack.Select(i => i.Id).ToArray());
            Assert.AreEqual(0, trip.Selected);
            Assert.AreEqual(1, room.Drops.Count);
            Assert.AreEqual("oil_pot", room.Drops[0].Item.Id);
            Assert.AreEqual(6, room.Drops[0].Tx);
            Assert.AreEqual(5, room.Drops[0].Ty);
            Assert.AreEqual("rock_hit", LastEvent(trip).Event);

            // 捡回后压到顶上
            Assert.IsTrue(Trip.PickUpDrop(trip, 0).Ok);
            Assert.AreEqual("oil_pot", Backpack.Top(trip.Pack).Id);
            Assert.AreEqual(0, room.Drops.Count);

            // 不传坐标时掉在房间出生点
            trip.Pack = new List<Item> { It("saucer") };
            Trip.HitByRock(trip, null);
            Assert.AreEqual(1, room.Drops.Count);
            Assert.AreEqual(room.Spawn.Tx, room.Drops[0].Tx);
            Assert.AreEqual(room.Spawn.Ty, room.Drops[0].Ty);

            // 油扣到 0 记 oil_out，随后仍记 rock_hit
            trip.Oil = 1;
            Trip.HitByRock(trip, null);
            Assert.AreEqual(0, trip.Oil);
            Assert.AreEqual(1, Events(trip, "oil_out").Count);
            Assert.AreEqual("rock_hit", LastEvent(trip).Event);
        }

        [Test]
        public void Trip_HitByRock_EmptyPackOnlyCostsOil()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            var room = MakeRoom();
            Trip.EnterRoom(trip, room); // oil 4
            var res = Trip.HitByRock(trip, new GridPos(2, 2));
            Assert.IsTrue(res.Ok);
            Assert.IsNull(res.Item);
            Assert.AreEqual(3, trip.Oil);
            Assert.AreEqual(0, trip.Pack.Count);
            Assert.AreEqual(0, room.Drops.Count);
        }

        [Test]
        public void Trip_TouchedByShadow_TakesTopToLostItems_BoxUntouched()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            var room = MakeRoom();
            Trip.EnterRoom(trip, room); // oil 4
            trip.Pack = new List<Item> { It("cup_half"), It("oil_pot") };
            trip.Box = It("saucer");
            trip.Selected = 1;

            var res = Trip.TouchedByShadow(trip);
            Assert.IsTrue(res.Ok);
            Assert.AreEqual("oil_pot", res.Item.Id);
            Assert.AreEqual(4, trip.Oil);
            CollectionAssert.AreEqual(new[] { "cup_half" }, trip.Pack.Select(i => i.Id).ToArray());
            Assert.AreEqual(1, trip.LostItems.Count);
            Assert.AreEqual("oil_pot", trip.LostItems[0].Id);
            Assert.AreEqual("saucer", trip.Box.Id);
            Assert.AreEqual(0, trip.Selected);
            Assert.AreEqual("shadow_touch", LastEvent(trip).Event);
            Assert.AreEqual(0, room.Drops.Count);

            // 再碰一次，拿走剩下那件，灯油不变
            var res2 = Trip.TouchedByShadow(trip);
            Assert.AreEqual("cup_half", res2.Item.Id);
            Assert.AreEqual(4, trip.Oil);
            Assert.AreEqual(0, trip.Pack.Count);
            Assert.AreEqual(2, Events(trip, "shadow_touch").Count);
            Assert.AreEqual("saucer", trip.Box.Id);
        }

        [Test]
        public void Trip_TouchedByShadow_EmptyPackCostsOil()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            var room = MakeRoom();
            Trip.EnterRoom(trip, room); // oil 4
            var res = Trip.TouchedByShadow(trip);
            Assert.IsTrue(res.Ok);
            Assert.IsNull(res.Item);
            Assert.AreEqual(3, trip.Oil);
            Assert.AreEqual(0, trip.Pack.Count);
            Assert.AreEqual(0, Events(trip, "shadow_touch").Count);

            // 空包且灯油为 1：归 0 记 oil_out
            trip.Oil = 1;
            Trip.TouchedByShadow(trip);
            Assert.AreEqual(0, trip.Oil);
            Assert.AreEqual("oil_out", LastEvent(trip).Event);
        }

        // ---------- Trip：玩家主动操作 ----------

        [Test]
        public void Trip_UseSelected_OilPotAddsTwoCapped_NonToolRejected()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            var room = MakeRoom();
            Trip.EnterRoom(trip, room);
            trip.Pack = new List<Item> { It("cup_half"), It("oil_pot") };
            trip.Selected = 1;
            trip.Oil = 2;

            var used = Trip.UseSelected(trip);
            Assert.IsTrue(used.Ok);
            Assert.AreEqual("oil_pot", used.Item.Id);
            Assert.AreEqual(4, trip.Oil);
            Assert.AreEqual("cup_half", Backpack.Top(trip.Pack).Id);
            Assert.AreEqual(0, trip.Selected);
            Assert.AreEqual("tool_used", LastEvent(trip).Event);

            // 4 格油时使用封顶
            trip.Pack = new List<Item> { It("oil_pot") };
            trip.Selected = 0;
            trip.Oil = 4;
            Assert.IsTrue(Trip.UseSelected(trip).Ok);
            Assert.AreEqual(Tuning.OilMax, trip.Oil);

            // 旧物不是用具
            trip.Pack = new List<Item> { It("cup_half") };
            trip.Selected = 0;
            var before = trip.Log.Count;
            var bad = Trip.UseSelected(trip);
            Assert.IsFalse(bad.Ok);
            Assert.AreEqual("not_tool", bad.Reason);
            Assert.AreEqual(1, trip.Pack.Count);
            Assert.AreEqual(before, trip.Log.Count);

            // 空背篓
            trip.Pack = new List<Item>();
            var empty = Trip.UseSelected(trip);
            Assert.IsFalse(empty.Ok);
            Assert.AreEqual("empty", empty.Reason);
        }

        [Test]
        public void Trip_DiscardSelected_MiddleSlot_UpperFallsUp_SelectedBackToTop()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            var room = MakeRoom();
            Trip.EnterRoom(trip, room);
            trip.Pack = new List<Item> { It("cup_half"), It("oil_pot"), It("saucer") };
            trip.Selected = 1;

            var res = Trip.DiscardSelected(trip, new GridPos(3, 2));
            Assert.IsTrue(res.Ok);
            Assert.AreEqual("oil_pot", res.Item.Id);
            CollectionAssert.AreEqual(new[] { "cup_half", "saucer" }, trip.Pack.Select(i => i.Id).ToArray());
            Assert.AreEqual(1, trip.Selected);
            Assert.AreEqual(1, room.Drops.Count);
            Assert.AreEqual("oil_pot", room.Drops[0].Item.Id);
            Assert.AreEqual(3, room.Drops[0].Tx);
            Assert.AreEqual(2, room.Drops[0].Ty);
            Assert.AreEqual("discard", LastEvent(trip).Event);

            trip.Pack = new List<Item>();
            Assert.IsFalse(Trip.DiscardSelected(trip, null).Ok);
        }

        [Test]
        public void Trip_BoxSwapSelected_PutSwapRejectsWickAndBig()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            var room = MakeRoom();
            Trip.EnterRoom(trip, room);
            trip.Pack = new List<Item> { It("cup_half"), It("oil_pot") };
            trip.Selected = 0;
            trip.Box = null;

            // 空匣：放入
            var put = Trip.BoxSwapSelected(trip);
            Assert.IsTrue(put.Ok);
            Assert.AreEqual("cup_half", put.Item.Id);
            Assert.AreEqual("cup_half", trip.Box.Id);
            Assert.AreEqual("oil_pot", Backpack.Top(trip.Pack).Id);
            Assert.AreEqual(0, trip.Selected);
            Assert.AreEqual("box_swap", LastEvent(trip).Event);

            // 非空匣：互换，匣中件压到背篓顶
            trip.Pack = new List<Item> { It("oil_pot"), It("saucer") };
            trip.Selected = 1;
            var swap = Trip.BoxSwapSelected(trip);
            Assert.IsTrue(swap.Ok);
            Assert.AreEqual("saucer", swap.Item.Id);
            Assert.AreEqual("saucer", trip.Box.Id);
            CollectionAssert.AreEqual(new[] { "oil_pot", "cup_half" }, trip.Pack.Select(i => i.Id).ToArray());
            Assert.AreEqual(1, trip.Selected);

            // 灯芯装不进灯匣
            trip.Pack = new List<Item> { It("wick_0") };
            trip.Selected = 0;
            var before = trip.Log.Count;
            var wickRes = Trip.BoxSwapSelected(trip);
            Assert.IsFalse(wickRes.Ok);
            Assert.AreEqual("not_fit", wickRes.Reason);
            Assert.AreEqual("saucer", trip.Box.Id);
            Assert.AreEqual("wick_0", trip.Pack[0].Id);
            Assert.AreEqual(before, trip.Log.Count);

            // 大件装不进灯匣
            trip.Box = null;
            trip.Pack = new List<Item> { It("tray_wood") };
            trip.Selected = 0;
            Assert.IsFalse(Trip.BoxSwapSelected(trip).Ok);
            Assert.IsNull(trip.Box);

            // 空背篓
            trip.Pack = new List<Item>();
            Assert.IsFalse(Trip.BoxSwapSelected(trip).Ok);
        }

        // ---------- Trip：井台、余量、下潜 ----------

        [Test]
        public void Trip_ReachPlatform_OilCapped_StreakIncrements_MemoryRules()
        {
            var save = Save.CreateDefault();
            var trip = Trip.Start(save, 1);
            Trip.EnterRoom(trip, MakeRoom()); // oil 4
            trip.LevelIndex = 1;
            var res = Trip.ReachPlatform(trip, save);
            Assert.IsTrue(res.Ok);
            Assert.AreEqual(Tuning.OilMax, trip.Oil);
            Assert.AreEqual(1, trip.Streak);
            Assert.AreEqual("platform", trip.Phase);
            Assert.IsFalse(trip.Scouted);
            Assert.IsTrue(save.M1);
            Assert.IsFalse(save.M2);
            Assert.IsFalse(save.M3);
            Assert.AreEqual(1, Events(trip, "platform").Count);
            Assert.AreEqual(1, Events(trip, "memory").Count);

            // 井底井台记 M2
            var save2 = Save.CreateDefault();
            var trip2 = Trip.Start(save2, 2);
            trip2.LevelIndex = 2;
            trip2.Oil = 1;
            Trip.ReachPlatform(trip2, save2);
            Assert.AreEqual(3, trip2.Oil);
            Assert.IsTrue(save2.M2);
            Assert.IsFalse(save2.M1);

            // 已记下的不重复记
            Trip.ReachPlatform(trip2, save2);
            Assert.AreEqual(1, Events(trip2, "memory").Count);
            Assert.AreEqual(2, trip2.Streak);
        }

        [Test]
        public void Trip_ReachPlatform_AllWicksDelivered_DarkRiverPlatform_RecallsM3()
        {
            var save = Save.CreateDefault();
            save.M1 = true;
            save.WickDelivered[0] = true;
            save.WickDelivered[1] = true;
            save.WickDelivered[2] = true;
            var trip = Trip.Start(save, 1);
            trip.LevelIndex = 1;

            Trip.ReachPlatform(trip, save);

            Assert.IsTrue(save.M3);
            var mem = Events(trip, "memory");
            Assert.AreEqual(1, mem.Count);
            Assert.AreEqual("m3", mem[0].Detail);
        }

        [Test]
        public void Trip_ReachPlatform_AllWicksDelivered_ShallowPlatform_DoesNotRecallM3()
        {
            var save = Save.CreateDefault();
            save.WickDelivered[0] = true;
            save.WickDelivered[1] = true;
            save.WickDelivered[2] = true;
            var trip = Trip.Start(save, 1);
            trip.LevelIndex = 0;

            Trip.ReachPlatform(trip, save);

            Assert.IsFalse(save.M3);
            Assert.AreEqual(0, Events(trip, "memory").Count);
        }

        [Test]
        public void Trip_ReachPlatform_AllWicksDelivered_BottomPlatform_RecallsM3()
        {
            var save = Save.CreateDefault();
            save.M1 = true;
            save.M2 = true;
            save.WickDelivered[0] = true;
            save.WickDelivered[1] = true;
            save.WickDelivered[2] = true;
            var trip = Trip.Start(save, 1);
            trip.LevelIndex = 2;

            Trip.ReachPlatform(trip, save);

            Assert.IsTrue(save.M3);
            var mem = Events(trip, "memory");
            Assert.AreEqual(1, mem.Count);
            Assert.AreEqual("m3", mem[0].Detail);
        }

        [Test]
        public void Trip_ReachPlatform_AnyWickMissing_DarkRiverPlatform_DoesNotRecallM3()
        {
            for (var missing = 0; missing < 3; missing++)
            {
                var save = Save.CreateDefault();
                save.M1 = true;
                save.WickDelivered = new[] { true, true, true };
                save.WickDelivered[missing] = false;
                var trip = Trip.Start(save, 1);
                trip.LevelIndex = 1;

                Trip.ReachPlatform(trip, save);
                Assert.IsFalse(save.M3);
                Assert.AreEqual(0, Events(trip, "memory").Count);
            }
        }

        [Test]
        public void Trip_ReachPlatform_M3AlreadyRecalled_DoesNotRepeatMemoryEvent()
        {
            var save = Save.CreateDefault();
            save.M1 = true;
            save.M3 = true;
            save.WickDelivered[0] = true;
            save.WickDelivered[1] = true;
            save.WickDelivered[2] = true;
            var trip = Trip.Start(save, 1);
            trip.LevelIndex = 1;

            Trip.ReachPlatform(trip, save);

            Assert.IsTrue(save.M3);
            Assert.AreEqual(0, Events(trip, "memory").Count);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Trip_ReachPlatform_RequiresTheDiscardedWickToBePickedBack(bool pickBack)
        {
            var save = Save.CreateDefault();
            var trip = Trip.Start(save, 1);
            Trip.EnterRoom(trip, MakeRoom(type: "wick", levelIndex: 0, wick: Wk("wick_0")));
            Assert.IsTrue(Trip.TakeWick(trip).Ok);
            Trip.ReachPlatform(trip, save);
            Trip.Descend(trip);

            var darkWickRoom = MakeRoom(type: "wick", levelIndex: 1, wick: Wk("wick_1"));
            Trip.EnterRoom(trip, darkWickRoom);
            Assert.IsTrue(Trip.DiscardSelected(trip, null).Ok);
            Assert.IsTrue(Trip.TakeWick(trip).Ok);
            Assert.AreEqual(2, trip.WicksThisTrip, "统计仍记录原先取过的两枚灯芯");
            if (pickBack) Assert.IsTrue(Trip.PickUpDrop(trip, 0).Ok);

            Trip.ReachPlatform(trip, save);

            Assert.AreEqual(pickBack, save.M3);
            Assert.AreEqual(pickBack, Events(trip, "memory").Exists(entry => entry.Detail == "m3"));
        }

        [Test]
        public void Trip_ReachPlatform_TwoWicksFromTheSameLevel_DoNotRecallM3()
        {
            var save = Save.CreateDefault();
            var trip = Trip.Start(save, 1);
            trip.LevelIndex = 1;
            trip.Pack.Add(It("wick_0"));
            trip.Pack.Add(It("wick_0"));
            trip.WicksThisTrip = 2;

            Trip.ReachPlatform(trip, save);

            Assert.IsFalse(save.M3);
        }

        [Test]
        public void Trip_MarginAndScout_RulesAndOilPotFallback()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            trip.Oil = 4;
            var m = Trip.Margin(trip, 3);
            Assert.AreEqual(3, m.need);
            Assert.AreEqual(4, m.have);
            Assert.AreEqual(1, m.margin);
            Assert.AreEqual(-1, Trip.Margin(trip, 5).margin);
            Assert.AreEqual(4, Trip.Margin(trip, 0).margin);
            Assert.AreEqual(0, Trip.Margin(trip, -2).need);

            // 4 油走 3 间：够
            Assert.IsTrue(Trip.CanScout(trip, 3));
            var ok = Trip.Scout(trip, 3);
            Assert.IsTrue(ok.Ok);
            Assert.AreEqual(3, trip.Oil);
            Assert.IsTrue(trip.Scouted);
            Assert.AreEqual(1, Events(trip, "scout").Count);

            // 3 油走 3 间且没有油壶：不能看，也不扣油
            var trip2 = Trip.Start(Save.CreateDefault(), 2);
            trip2.Oil = 3;
            trip2.Pack = new List<Item> { It("cup_half") };
            Assert.IsFalse(Trip.CanScout(trip2, 3));
            var rejected = Trip.Scout(trip2, 3);
            Assert.IsFalse(rejected.Ok);
            Assert.AreEqual(3, trip2.Oil);
            Assert.IsFalse(trip2.Scouted);
            Assert.AreEqual(1, Events(trip2, "scout").Count);

            // 同样油不够，但背篓里有油壶：可以看
            trip2.Pack.Add(It("oil_pot"));
            Assert.IsTrue(Trip.CanScout(trip2, 3));
            Assert.IsTrue(Trip.Scout(trip2, 3).Ok);
            Assert.AreEqual(2, trip2.Oil);
            Assert.IsTrue(trip2.Scouted);

            // 2 油走 3 间且无油壶：不能看
            var trip3 = Trip.Start(Save.CreateDefault(), 3);
            trip3.Oil = 2;
            trip3.Pack = new List<Item> { It("cup_half") };
            Assert.IsFalse(Trip.CanScout(trip3, 3));
        }

        [Test]
        public void Trip_UseOilPotOnPlatform_UsesSelectedPotBeforeTheTopPot()
        {
            var save = Save.CreateDefault();
            var trip = Trip.Start(save, 1);
            trip.Phase = "platform";
            trip.Oil = 3;
            trip.Pack = new List<Item> { It("oil_pot"), It("cup_half"), It("oil_pot") };
            trip.Box = It("oil_pot");
            trip.Selected = 0;

            var used = Trip.UseOilPotOnPlatform(trip);
            Assert.IsTrue(used.Ok);
            Assert.AreSame(It("oil_pot"), used.Item);
            Assert.AreEqual(5, used.Oil);
            CollectionAssert.AreEqual(new[] { It("cup_half"), It("oil_pot") }, trip.Pack);
            Assert.AreEqual(1, trip.Selected);
            Assert.AreSame(It("oil_pot"), trip.Box);
            Assert.AreEqual("tool_used", LastEvent(trip).Event);
        }

        [Test]
        public void Trip_UseOilPotOnPlatform_PrefersTopPotWhenSelectionIsNotAPot()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            trip.Phase = "platform";
            trip.Oil = 4;
            trip.Pack = new List<Item> { It("oil_pot"), It("cup_half"), It("oil_pot") };
            trip.Box = It("oil_pot");
            trip.Selected = 1;

            var used = Trip.UseOilPotOnPlatform(trip);
            Assert.IsTrue(used.Ok);
            Assert.AreEqual(5, used.Oil, "油量只增加剩余的一格");
            CollectionAssert.AreEqual(new[] { It("oil_pot"), It("cup_half") }, trip.Pack);
            Assert.AreEqual(1, trip.Selected);
            Assert.AreSame(It("oil_pot"), trip.Box);
        }

        [Test]
        public void Trip_UseOilPotOnPlatform_ConsumesBoxPotAndClearsItOnSettlement()
        {
            var save = Save.CreateDefault();
            save.Box = It("oil_pot");
            var trip = Trip.Start(save, 1);
            trip.Phase = "platform";
            trip.Oil = 3;
            trip.Pack.Add(It("cup_half"));

            Assert.IsTrue(Trip.HasOilPot(trip));
            Assert.IsTrue(Trip.CanScout(trip, 3));
            Assert.IsTrue(Trip.UseOilPotOnPlatform(trip).Ok);
            Assert.AreEqual(5, trip.Oil);
            Assert.IsNull(trip.Box);
            Assert.IsFalse(Trip.HasOilPot(trip));
            Assert.IsTrue(Trip.CanScout(trip, 3));
            Trip.ReturnToHub(trip, save);
            Assert.IsNull(save.Box);
        }

        [Test]
        public void Trip_UseOilPotOnPlatform_RejectsFullOilWithoutConsumingPot()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            trip.Phase = "platform";
            trip.Pack.Add(It("oil_pot"));
            trip.Box = It("oil_pot");

            var rejected = Trip.UseOilPotOnPlatform(trip);
            Assert.IsFalse(rejected.Ok);
            Assert.AreEqual("oil_full", rejected.Reason);
            Assert.AreEqual(Tuning.OilMax, trip.Oil);
            Assert.AreSame(It("oil_pot"), trip.Pack[0]);
            Assert.AreSame(It("oil_pot"), trip.Box);
            Assert.IsEmpty(Events(trip, "tool_used"));
        }

        [Test]
        public void Trip_UseOilPotOnPlatform_RejectsMissingPotWithoutTouchingRelics()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            trip.Phase = "platform";
            trip.Oil = 3;
            trip.Pack.Add(It("cup_half"));
            trip.Box = It("saucer");

            var rejected = Trip.UseOilPotOnPlatform(trip);
            Assert.IsFalse(rejected.Ok);
            Assert.AreEqual("no_oil_pot", rejected.Reason);
            Assert.AreEqual(3, trip.Oil);
            Assert.AreSame(It("cup_half"), trip.Pack[0]);
            Assert.AreSame(It("saucer"), trip.Box);
            Assert.IsEmpty(Events(trip, "tool_used"));
        }

        [Test]
        public void Trip_UseOilPotOnPlatform_RejectsCallsOutsidePlatform()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            trip.Oil = 3;
            trip.Pack.Add(It("oil_pot"));
            var rejected = Trip.UseOilPotOnPlatform(trip);
            Assert.IsFalse(rejected.Ok);
            Assert.AreEqual("not_platform", rejected.Reason);
            Assert.AreEqual(3, trip.Oil);
            Assert.AreSame(It("oil_pot"), trip.Pack[0]);
            Assert.IsEmpty(Events(trip, "tool_used"));
            Assert.AreEqual("not_platform", Trip.UseOilPotOnPlatform(null).Reason);
        }

        [Test]
        public void Trip_Descend_NextLevelResetsRoomAndScout()
        {
            var trip = Trip.Start(Save.CreateDefault(), 1);
            trip.Phase = "platform";
            trip.RoomIndex = 2;
            trip.Scouted = true;
            trip.Room = MakeRoom();
            Trip.Descend(trip);
            Assert.AreEqual(1, trip.LevelIndex);
            Assert.AreEqual(0, trip.RoomIndex);
            Assert.AreEqual("room", trip.Phase);
            Assert.IsFalse(trip.Scouted);
            Assert.IsNull(trip.Room);
            Assert.AreEqual("descend", LastEvent(trip).Event);
        }

        // ---------- Trip：结算 ----------

        [Test]
        public void Trip_ReturnToHub_SettlesPackAndBox()
        {
            var save = Save.CreateDefault();
            var trip = Trip.Start(save, 7);
            trip.Pack = new List<Item> { It("cup_half"), It("wick_0"), It("oil_pot") };
            trip.Box = It("saucer");
            Trip.ReturnToHub(trip, save);

            Assert.AreEqual("settled", trip.Phase);
            Assert.IsNotNull(trip.Result);
            Assert.AreEqual("return", trip.Result.Kind);
            Assert.IsNull(trip.Result.Reason);
            CollectionAssert.AreEqual(new[] { "cup_half", "saucer" }, trip.Result.ShelfAdded);
            CollectionAssert.AreEqual(new[] { 0 }, trip.Result.WickDelivered);
            Assert.AreEqual("saucer", trip.Result.BoxKept.Id);
            Assert.AreEqual(0, trip.Result.Lost.Count);

            CollectionAssert.Contains(save.Shelf, "cup_half");
            CollectionAssert.Contains(save.Shelf, "saucer");
            CollectionAssert.DoesNotContain(save.Shelf, "oil_pot");
            CollectionAssert.AreEqual(new[] { true, false, false }, save.WickDelivered);
            Assert.IsNull(save.Box);
            Assert.AreEqual(1, save.Trips);
            Assert.AreEqual(0, save.Failures);
            Assert.AreEqual(1, Events(trip, "return_hub").Count);
            Assert.AreEqual(1, Events(trip, "wick_delivered").Count);
            Assert.AreEqual(1, Events(trip, "shelf_add").Count);

            // 重复结算不重复加统计
            Trip.ReturnToHub(trip, save);
            Assert.AreEqual(1, save.Trips);
            Assert.AreEqual(1, Events(trip, "return_hub").Count);

            // 灯匣里的用具写回 save.Box，背篓用具消失
            var save2 = Save.CreateDefault();
            var trip2 = Trip.Start(save2, 8);
            trip2.Pack = new List<Item> { It("cup_half"), It("oil_pot") };
            trip2.Box = It("oil_pot");
            Trip.ReturnToHub(trip2, save2);
            Assert.AreEqual("oil_pot", save2.Box.Id);
            Assert.AreEqual("oil_pot", trip2.Result.BoxKept.Id);
            CollectionAssert.AreEqual(new[] { "cup_half" }, trip2.Result.ShelfAdded);
            Assert.AreEqual(0, trip2.Result.WickDelivered.Count);
            CollectionAssert.DoesNotContain(save2.Shelf, "oil_pot");

            // 暗河灯芯计到第 1 层
            var save3 = Save.CreateDefault();
            var trip3 = Trip.Start(save3, 9);
            trip3.Pack = new List<Item> { It("wick_1") };
            Trip.ReturnToHub(trip3, save3);
            CollectionAssert.AreEqual(new[] { false, true, false }, save3.WickDelivered);
            CollectionAssert.AreEqual(new[] { 1 }, trip3.Result.WickDelivered);
        }

        [Test]
        public void Trip_ReturnToHub_CompletedGroupLogsGroupDone()
        {
            var save = Save.CreateDefault();
            save.Shelf.AddRange(new[] { "spool", "thimble", "scissors" });
            var trip = Trip.Start(save, 1);
            trip.Box = It("sewing_box");
            Trip.ReturnToHub(trip, save);
            CollectionAssert.Contains(save.Shelf, "sewing_box");
            Assert.AreEqual(1, Events(trip, "group_done").Count);
        }

        [Test]
        public void Trip_Fail_PackNotSaved_BoxRelicKept()
        {
            var save = Save.CreateDefault();
            var trip = Trip.Start(save, 5);
            trip.Pack = new List<Item> { It("cup_half"), It("wick_0"), It("oil_pot") };
            trip.Box = It("saucer");
            Trip.Fail(trip, save, "oil_out");

            Assert.AreEqual("settled", trip.Phase);
            Assert.AreEqual("fail", trip.Result.Kind);
            Assert.AreEqual("oil_out", trip.Result.Reason);
            CollectionAssert.AreEqual(new[] { "saucer" }, trip.Result.ShelfAdded);
            Assert.AreEqual(0, trip.Result.WickDelivered.Count);
            Assert.AreEqual("saucer", trip.Result.BoxKept.Id);
            CollectionAssert.AreEqual(new[] { "cup_half", "wick_0", "oil_pot" }, trip.Result.Lost.Select(i => i.Id).ToArray());

            // 背篓旧物回池（不入架）
            CollectionAssert.DoesNotContain(save.Shelf, "cup_half");
            CollectionAssert.DoesNotContain(save.Shelf, "oil_pot");
            // 背篓灯芯回原位
            CollectionAssert.AreEqual(new[] { false, false, false }, save.WickDelivered);
            // 灯匣那件带出
            CollectionAssert.Contains(save.Shelf, "saucer");
            Assert.IsNull(save.Box);
            Assert.AreEqual(1, save.Failures);
            Assert.AreEqual("oil_out", save.LastFailReason);
            Assert.AreEqual(0, save.Trips);
            Assert.AreEqual(1, Events(trip, "fail").Count);
            Assert.AreEqual(1, Events(trip, "shelf_add").Count);

            // 重复失败结算不重复计数、不覆盖原因
            Trip.Fail(trip, save, "water");
            Assert.AreEqual(1, save.Failures);
            Assert.AreEqual("oil_out", save.LastFailReason);
        }

        [Test]
        public void Trip_Fail_BoxToolKept_GroupDoneOnBoxRelic()
        {
            var save = Save.CreateDefault();
            save.M1 = true;
            save.Shelf.AddRange(new[] { "spool", "thimble", "scissors" });
            var trip = Trip.Start(save, 6);
            trip.Pack = new List<Item> { It("wick_1"), It("cup_half") };
            trip.Box = It("oil_pot");
            Trip.Fail(trip, save, "water");
            Assert.AreEqual("oil_pot", save.Box.Id);
            CollectionAssert.DoesNotContain(save.Shelf, "cup_half");
            CollectionAssert.AreEqual(new[] { false, false, false }, save.WickDelivered);
            Assert.AreEqual("water", save.LastFailReason);
            Assert.IsTrue(save.M1);
            Assert.AreEqual(0, Events(trip, "group_done").Count);

            var save2 = Save.CreateDefault();
            save2.Shelf.AddRange(new[] { "spool", "thimble", "scissors" });
            var trip2 = Trip.Start(save2, 7);
            trip2.Pack = new List<Item> { It("cup_half") };
            trip2.Box = It("sewing_box");
            Trip.Fail(trip2, save2, "wind");
            CollectionAssert.Contains(save2.Shelf, "sewing_box");
            CollectionAssert.DoesNotContain(save2.Shelf, "cup_half");
            CollectionAssert.AreEqual(new[] { "sewing_box" }, trip2.Result.ShelfAdded);
            Assert.AreEqual(1, Events(trip2, "group_done").Count);
        }

        [Test]
        public void Trip_BoxToolPersistsAcrossTrips_ReturnAndFail()
        {
            var save = Save.CreateDefault();
            var trip = Trip.Start(save, 1);
            var room = MakeRoom(pickups: new List<Pickup> { Pk("oil_pot"), Pk("cup_half") });
            Trip.EnterRoom(trip, room);
            Assert.IsTrue(Trip.PickUp(trip, 0).Ok);
            Assert.IsTrue(Trip.PickUp(trip, 1).Ok);
            // 顶件是 cup_half，选到下面的油壶放进灯匣
            trip.Selected = 0;
            var swap = Trip.BoxSwapSelected(trip);
            Assert.IsTrue(swap.Ok);
            Assert.AreEqual("oil_pot", trip.Box.Id);
            CollectionAssert.AreEqual(new[] { "cup_half" }, trip.Pack.Select(i => i.Id).ToArray());

            Trip.ReturnToHub(trip, save);
            Assert.AreEqual("oil_pot", save.Box.Id);
            CollectionAssert.Contains(save.Shelf, "cup_half");

            // 第二趟出发：灯匣里的油壶还在
            trip = Trip.Start(save, 2);
            Assert.AreEqual("oil_pot", trip.Box.Id);
            Assert.AreEqual(ItemKind.Tool, trip.Box.Kind);
            Trip.EnterRoom(trip, MakeRoom(levelIndex: 0, index: 1, type: "rock"));
            Assert.AreEqual(4, trip.Oil);
            // 没动灯匣就失败：用具仍保留在灯匣
            Trip.Fail(trip, save, "water");
            Assert.AreEqual("oil_pot", save.Box.Id);
            Assert.AreEqual(1, save.Trips);
            Assert.AreEqual(1, save.Failures);

            // 把灯匣里的油壶换到背篓再失败：背篓用具消失，匣里旧物入架
            trip = Trip.Start(save, 3);
            Trip.EnterRoom(trip, MakeRoom());
            trip.Selected = 0;
            Assert.IsFalse(Trip.BoxSwapSelected(trip).Ok); // 空背篓不能与灯匣互换
            Assert.AreEqual("oil_pot", trip.Box.Id);
            trip.Pack = new List<Item> { It("saucer") };
            trip.Selected = 0;
            var outRes = Trip.BoxSwapSelected(trip);
            Assert.IsTrue(outRes.Ok);
            Assert.AreEqual("oil_pot", Backpack.Top(trip.Pack).Id);
            Assert.AreEqual("saucer", trip.Box.Id);
            Assert.AreEqual(1, Backpack.UsedSlots(trip.Pack));
            Trip.Fail(trip, save, "oil_out");
            Assert.IsNull(save.Box);
            CollectionAssert.Contains(save.Shelf, "saucer");
            CollectionAssert.DoesNotContain(save.Shelf, "oil_pot");

            // 下一趟出发：灯匣为空
            trip = Trip.Start(save, 4);
            Assert.IsNull(trip.Box);
        }

        [Test]
        public void Trip_MemoryWrittenAtPlatform_SurvivesLaterFail()
        {
            var save = Save.CreateDefault();
            var trip = Trip.Start(save, 1);
            trip.LevelIndex = 2;
            trip.Oil = 5;
            Trip.ReachPlatform(trip, save);
            Assert.IsTrue(save.M2);
            Trip.Fail(trip, save, "water");
            Assert.IsTrue(save.M2);

            var next = Trip.Start(save, 2);
            Assert.AreEqual(0, next.LevelIndex);
            Assert.AreEqual(Tuning.OilStart, next.Oil);
            Assert.AreEqual(0, next.Pack.Count);
            Assert.IsTrue(save.M2);
        }

        [Test]
        public void Trip_Log_TIncrements_EventKeysFromUnifiedTable()
        {
            var save = Save.CreateDefault();
            var trip = Trip.Start(save, 1);
            var room = MakeRoom(type: "wick", pickups: new List<Pickup> { Pk("oil_pot") }, wick: Wk("wick_0"));
            Trip.EnterRoom(trip, room);
            Trip.PickUp(trip, 0);
            Trip.TakeWick(trip);
            Trip.TouchedByShadow(trip);
            Trip.ReachPlatform(trip, save);
            Trip.Scout(trip, 3);
            Trip.Descend(trip);
            Trip.Fail(trip, save, "oil_out");

            for (var i = 0; i < trip.Log.Count; i++)
            {
                Assert.AreEqual(i, trip.Log[i].T);
                if (i > 0) Assert.Greater(trip.Log[i].T, trip.Log[i - 1].T);
            }

            var allowed = new HashSet<string>
            {
                "depart", "enter_room", "room_exit", "pick_up", "tool_found", "box_open", "box_swap",
                "rock_seen", "rock_hit", "shadow_touch", "dark_hint", "wick_taken", "platform", "choose",
                "scout", "descend", "oil_low", "oil_out", "fail", "return_hub", "wick_delivered",
                "memory", "shelf_add", "group_done",
                // 契约第 8 节表未列、但任务说明列为 A 组自用的 key
                "tool_used", "discard"
            };
            foreach (var entry in trip.Log)
            {
                Assert.IsTrue(allowed.Contains(entry.Event), "未知事件 " + entry.Event);
            }
        }

        // ---------- Save ----------

        [Test]
        public void Save_CreateDefault_HasExpectedShape()
        {
            var a = Save.CreateDefault();
            Assert.AreEqual("阿灯", a.SpiritName);
            Assert.AreEqual("calm", a.SpiritMood);
            Assert.IsFalse(a.M1);
            Assert.IsFalse(a.M2);
            Assert.IsFalse(a.M3);
            Assert.IsFalse(a.LampLit);
            Assert.AreEqual(0, a.Shelf.Count);
            Assert.AreEqual(3, a.WickDelivered.Length);
            Assert.IsFalse(a.WickDelivered[0]);
            Assert.IsNull(a.Box);
            Assert.AreEqual(0, a.Keybinds.Count);
            Assert.AreEqual("normal", a.SpiritFreq);
            Assert.IsTrue(a.TutorialOn);
            Assert.AreEqual(0, a.Trips);
            Assert.AreEqual(0, a.Failures);
            Assert.IsNull(a.LastFailReason);

            var b = Save.CreateDefault();
            b.M1 = true;
            b.Shelf.Add("cup_half");
            Assert.IsFalse(a.M1);
            Assert.AreEqual(0, a.Shelf.Count);
        }

        [Test]
        public void Save_ToTextFromText_RoundTrip()
        {
            var save = Save.CreateDefault();
            save.SpiritName = "小=灯\n贰";
            save.SpiritMood = "glad";
            save.M1 = true;
            save.M3 = true;
            save.Shelf.AddRange(new[] { "cup_half", "tray_wood" });
            save.WickDelivered[0] = true;
            save.WickDelivered[2] = true;
            save.Box = It("oil_pot");
            save.Keybinds["jump"] = "KeyW";
            save.Keybinds["special=key"] = "A=B";
            save.SpiritFreq = "chatty";
            save.TutorialOn = false;
            save.Trips = 4;
            save.Failures = 2;
            save.LastFailReason = "water";

            var text = Save.ToText(save);
            Assert.IsTrue(text.Contains("version=1"));
            Assert.IsTrue(text.Contains("spirit_name="));
            var back = Save.FromText(text);

            Assert.AreEqual("小=灯\n贰", back.SpiritName);
            Assert.AreEqual("glad", back.SpiritMood);
            Assert.IsTrue(back.M1);
            Assert.IsFalse(back.M2);
            Assert.IsTrue(back.M3);
            CollectionAssert.AreEqual(new[] { "cup_half", "tray_wood" }, back.Shelf);
            CollectionAssert.AreEqual(new[] { true, false, true }, back.WickDelivered);
            Assert.AreEqual("oil_pot", back.Box.Id);
            Assert.AreEqual(ItemKind.Tool, back.Box.Kind);
            Assert.AreEqual("KeyW", back.Keybinds["jump"]);
            Assert.AreEqual("A=B", back.Keybinds["special=key"]);
            Assert.AreEqual("chatty", back.SpiritFreq);
            Assert.IsFalse(back.TutorialOn);
            Assert.AreEqual(4, back.Trips);
            Assert.AreEqual(2, back.Failures);
            Assert.AreEqual("water", back.LastFailReason);

            // 默认存档往返
            var emptyBack = Save.FromText(Save.ToText(Save.CreateDefault()));
            Assert.AreEqual("阿灯", emptyBack.SpiritName);
            Assert.IsNull(emptyBack.Box);
            Assert.IsNull(emptyBack.LastFailReason);
            Assert.AreEqual(0, emptyBack.Shelf.Count);
        }

        [Test]
        public void Save_FromText_BadDataReturnsDefault()
        {
            var badInputs = new[]
            {
                null, "", "not a save", "version=2" + NL + "spirit_name=旧" + NL,
                "spirit_name=旧" + NL
            };
            foreach (var bad in badInputs)
            {
                var outSave = Save.FromText(bad);
                Assert.AreEqual("阿灯", outSave.SpiritName);
                Assert.AreEqual("calm", outSave.SpiritMood);
                Assert.AreEqual(0, outSave.Trips);
            }

            // 版本正确但个别字段坏：坏字段回默认，好字段保留
            var text = "version=1" + NL
                + "wick_delivered=x" + NL
                + "box=no_such_item" + NL
                + "trips=abc" + NL
                + "spirit_mood=weird" + NL
                + "shelf=cup_half,no_such_item,spool" + NL;
            var partial = Save.FromText(text);
            Assert.AreEqual("阿灯", partial.SpiritName);
            CollectionAssert.AreEqual(new[] { false, false, false }, partial.WickDelivered);
            Assert.IsNull(partial.Box);
            Assert.AreEqual(0, partial.Trips);
            Assert.AreEqual("calm", partial.SpiritMood);
            CollectionAssert.AreEqual(new[] { "cup_half", "spool" }, partial.Shelf);
        }

        [Test]
        public void Save_LampLit_RoundTripAndLegacyDefault()
        {
            var legacy = Save.FromText("version=1\nwick_delivered=true,true,true\nshelf=cup_half\n");
            Assert.IsFalse(legacy.LampLit);
            Assert.IsTrue(Ending.CanLight(legacy));
            StringAssert.Contains("lamp_lit=false", Save.ToText(legacy));

            legacy.LampLit = true;
            var text = Save.ToText(legacy);
            StringAssert.Contains("lamp_lit=true", text);
            var reloaded = Save.FromText(text);
            Assert.IsTrue(reloaded.LampLit);
            Assert.IsFalse(Ending.CanLight(reloaded));
            CollectionAssert.AreEqual(new[] { true, true, true }, reloaded.WickDelivered);
            CollectionAssert.AreEqual(new[] { "cup_half" }, reloaded.Shelf);
        }

        [Test]
        public void Ending_CanLightRequiresAllThreeWicksAndAnUnlitLamp()
        {
            Assert.IsFalse(Ending.CanLight(null));
            var save = Save.CreateDefault();
            save.WickDelivered = null;
            Assert.IsFalse(Ending.CanLight(save));
            save.WickDelivered = new[] { true, true };
            Assert.IsFalse(Ending.CanLight(save));

            save.WickDelivered = new[] { true, true, true };
            for (var missing = 0; missing < 3; missing++)
            {
                save.WickDelivered[missing] = false;
                Assert.IsFalse(Ending.CanLight(save));
                save.WickDelivered[missing] = true;
            }
            Assert.IsTrue(Ending.CanLight(save));
            save.LampLit = true;
            Assert.IsFalse(Ending.CanLight(save));
        }

        [Test]
        public void Ending_BuildUsesFourMemoryTiersAndThreeGroupClosings()
        {
            var save = Save.CreateDefault();
            var titles = new HashSet<string>();
            var bodies = new HashSet<string>();
            for (var memoryCount = 0; memoryCount <= 3; memoryCount++)
            {
                save.M1 = memoryCount >= 1;
                save.M2 = memoryCount >= 2;
                save.M3 = memoryCount >= 3;
                var ending = Ending.Build(save);
                Assert.AreEqual(memoryCount, ending.MemoryCount);
                Assert.IsNotEmpty(ending.Title);
                Assert.That(ending.Body.Length, Is.InRange(80, 160));
                Assert.IsTrue(titles.Add(ending.Title));
                Assert.IsTrue(bodies.Add(ending.Body));
            }

            save.Shelf.AddRange(new[] { "cup_half", "cup_half", "oil_pot", "wick_2", "unknown", null });
            var none = Ending.Build(save);
            Assert.AreEqual(0, none.CompletedGroups);
            Assert.AreEqual(11, none.MissingRelics);

            save.Shelf.AddRange(ItemCatalog.ShelfGroups["tea"]);
            var one = Ending.Build(save);
            Assert.AreEqual(1, one.CompletedGroups);
            Assert.AreEqual(8, one.MissingRelics);

            save.Shelf.AddRange(ItemCatalog.ShelfGroups["toy"]);
            var two = Ending.Build(save);
            Assert.AreEqual(2, two.CompletedGroups);
            Assert.AreEqual(4, two.MissingRelics);
            Assert.AreEqual(one.Closing, two.Closing);

            save.Shelf.AddRange(ItemCatalog.ShelfGroups["sewing"]);
            var all = Ending.Build(save);
            Assert.AreEqual(3, all.CompletedGroups);
            Assert.AreEqual(0, all.MissingRelics);
            Assert.AreEqual(3, new HashSet<string> { none.Closing, one.Closing, all.Closing }.Count);
        }
    }
}
