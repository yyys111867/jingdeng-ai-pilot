
using System;
using System.Collections.Generic;
using System.Globalization;

namespace JingDeng.Core
{
    /// 一趟的状态机（设计 4.1–4.3、18.2–18.5）。
    /// 全部是静态规则函数：接收 trip / save，就地修改，返回小结果对象；不引用世界层。
    public static class Trip
    {
        /// 新建一趟：灯油 5、背篓空、灯匣沿用存档里的那件。
        public static TripState Start(SaveData save, int seed)
        {
            var trip = new TripState
            {
                Seed = seed,
                Phase = "room",
                LevelIndex = 0,
                RoomIndex = 0,
                Oil = Tuning.OilStart,
                Pack = new List<Item>(),
                Selected = 0,
                Box = save != null ? save.Box : null,
                Streak = 0,
                WicksThisTrip = 0,
                Room = null,
                Scouted = false,
                LostItems = new List<Item>(),
                Result = null,
                Log = new List<LogEntry>()
            };
            TripLog.Record(trip, "depart");
            return trip;
        }

        /// 进入一间房：灯油 -1；绑定房间并同步层与房间下标；phase 回到 room。
        public static void EnterRoom(TripState trip, RoomInstance room)
        {
            trip.Room = room;
            trip.Phase = "room";
            if (room != null)
            {
                trip.LevelIndex = room.LevelIndex;
                trip.RoomIndex = room.Index;
            }
            var type = room != null && room.Type != null ? room.Type : "";
            TripLog.Record(trip, "enter_room", "level=" + trip.LevelIndex + ",room=" + trip.RoomIndex + ",type=" + type);
            Oil.Spend(trip, -Tuning.OilEnterRoom, "enter_room");
        }

        /// 捡房间里的一件物品。放不下或下标无效返回 Ok=false，不改任何状态。
        public static OpResult PickUp(TripState trip, int pickupIndex)
        {
            var room = trip.Room;
            var pickups = room != null ? room.Pickups : null;
            var pickup = pickups != null && pickupIndex >= 0 && pickupIndex < pickups.Count ? pickups[pickupIndex] : null;
            if (pickup == null || pickup.Taken || pickup.Item == null) return Fail(trip, "invalid");
            var item = pickup.Item;
            if (!Backpack.CanAdd(trip.Pack, item)) return Fail(trip, "full", item);
            trip.Pack = Backpack.Push(trip.Pack, item);
            pickup.Taken = true;
            trip.Selected = Backpack.ReindexSelection(trip.Pack, trip.Selected);
            TripLog.Record(trip, "pick_up", item.Id);
            if (ItemCatalog.IsTool(item)) TripLog.Record(trip, "tool_found", item.Id);
            return Success(trip, item);
        }

        /// 捡回掉在地上的一件（落石掉落 / 主动丢弃）。捡回后压到背篓顶。
        public static OpResult PickUpDrop(TripState trip, int dropIndex)
        {
            var room = trip.Room;
            var drops = room != null ? room.Drops : null;
            var drop = drops != null && dropIndex >= 0 && dropIndex < drops.Count ? drops[dropIndex] : null;
            if (drop == null || drop.Item == null) return Fail(trip, "invalid");
            var item = drop.Item;
            if (!Backpack.CanAdd(trip.Pack, item)) return Fail(trip, "full", item);
            trip.Pack = Backpack.Push(trip.Pack, item);
            drops.RemoveAt(dropIndex);
            trip.Selected = Backpack.ReindexSelection(trip.Pack, trip.Selected);
            TripLog.Record(trip, "pick_up", item.Id);
            if (ItemCatalog.IsTool(item)) TripLog.Record(trip, "tool_found", item.Id);
            return Success(trip, item);
        }

        /// 拿灯芯：背篓放得下才拿；拿到后房间醒（Awake = true），本趟灯芯计数 +1。
        /// 房间没有灯芯（已带回灯芯的层按旧物屋处理）或灯芯已被拿走时返回 Ok=false。
        public static OpResult TakeWick(TripState trip)
        {
            var room = trip.Room;
            var wick = room != null ? room.Wick : null;
            if (wick == null || wick.Taken || wick.Item == null) return Fail(trip, "no_wick");
            var item = wick.Item;
            if (!Backpack.CanAdd(trip.Pack, item)) return Fail(trip, "full", item);
            trip.Pack = Backpack.Push(trip.Pack, item);
            wick.Taken = true;
            room.Awake = true;
            if (room.RockLanes?.Count > 0) room.RockStart = room.Elapsed;
            trip.WicksThisTrip = trip.WicksThisTrip + 1;
            trip.Selected = Backpack.ReindexSelection(trip.Pack, trip.Selected);
            TripLog.Record(trip, "wick_taken", "level=" + trip.LevelIndex);
            return Success(trip, item);
        }

        /// 被落石砸中：灯油 -1；背篓顶件掉在原地（进 room.Drops，可捡回）。
        public static OpResult HitByRock(TripState trip, GridPos? at)
        {
            Oil.Spend(trip, -Tuning.OilRockHit, "rock_hit");
            var res = Backpack.TakeTop(trip.Pack);
            trip.Pack = res.pack;
            trip.Selected = Backpack.ReindexSelection(trip.Pack, trip.Selected);
            if (res.item != null) DropToRoom(trip, res.item, at);
            TripLog.Record(trip, "rock_hit", "dropped=" + (res.item != null ? res.item.Id : ""));
            return Success(trip, res.item);
        }

        /// 被井影碰到：顶件被拿走（记入 LostItems，本趟拿不回来）；背篓为空则灯油 -1。灯匣不受影响。
        public static OpResult TouchedByShadow(TripState trip)
        {
            if (trip.Pack != null && trip.Pack.Count > 0)
            {
                var res = Backpack.TakeTop(trip.Pack);
                trip.Pack = res.pack;
                trip.Selected = Backpack.ReindexSelection(trip.Pack, trip.Selected);
                if (trip.LostItems == null) trip.LostItems = new List<Item>();
                trip.LostItems.Add(res.item);
                TripLog.Record(trip, "shadow_touch", "taken=" + (res.item != null ? res.item.Id : ""));
                return Success(trip, res.item);
            }
            Oil.Spend(trip, -Tuning.OilShadowEmpty, "shadow_empty");
            return Success(trip, null);
        }

        /// 使用选中格的用具（切片只有油壶：灯油 +2，不超过上限）。用后该件消失。
        public static OpResult UseSelected(TripState trip)
        {
            var pack = trip.Pack ?? new List<Item>();
            var item = ValidIndex(pack, trip.Selected) ? pack[trip.Selected] : null;
            if (item == null) return Fail(trip, "empty");
            if (!ItemCatalog.IsTool(item)) return Fail(trip, "not_tool");
            var res = Backpack.RemoveAt(pack, trip.Selected);
            trip.Pack = res.pack;
            trip.Selected = Backpack.ReindexSelection(trip.Pack, trip.Selected);
            return RefillOil(trip, res.item);
        }

        /// 从背篓或灯匣用一只油壶。满油时保留油壶。
        public static OpResult UseOilPotOnPlatform(TripState trip)
        {
            if (trip == null || trip.Phase != "platform") return Fail(trip, "not_platform");
            if (trip.Oil >= Tuning.OilMax) return Fail(trip, "oil_full");

            var pack = trip.Pack;
            var index = ValidIndex(pack, trip.Selected) && IsOilPot(pack[trip.Selected])
                ? trip.Selected : FindOilPot(pack);
            if (index >= 0)
            {
                var res = Backpack.RemoveAt(pack, index);
                trip.Pack = res.pack;
                trip.Selected = Backpack.ReindexSelection(trip.Pack, trip.Selected);
                return RefillOil(trip, res.item);
            }
            if (!IsOilPot(trip.Box)) return Fail(trip, "no_oil_pot");

            var item = trip.Box;
            trip.Box = null;
            return RefillOil(trip, item);
        }

        private static OpResult RefillOil(TripState trip, Item item)
        {
            Oil.Add(trip, Tuning.OilPot, "use_tool");
            TripLog.Record(trip, "tool_used", "item=" + item.Id + ",oil=" + trip.Oil);
            return Success(trip, item);
        }

        /// 丢弃选中格那件到原地（room.Drops）。位置省略时落在房间出生点。
        public static OpResult DiscardSelected(TripState trip, GridPos? at)
        {
            var pack = trip.Pack ?? new List<Item>();
            var item = ValidIndex(pack, trip.Selected) ? pack[trip.Selected] : null;
            if (item == null) return Fail(trip, "empty");
            var res = Backpack.RemoveAt(pack, trip.Selected);
            trip.Pack = res.pack;
            trip.Selected = Backpack.ReindexSelection(trip.Pack, trip.Selected);
            DropToRoom(trip, res.item, at);
            TripLog.Record(trip, "discard", res.item.Id);
            return Success(trip, res.item);
        }

        /// 选中格与灯匣互换。灯芯和大件放不进灯匣时返回 Ok=false。
        public static OpResult BoxSwapSelected(TripState trip)
        {
            var pack = trip.Pack ?? new List<Item>();
            if (!ValidIndex(pack, trip.Selected)) return Fail(trip, "empty");
            var res = Backpack.SwapWithBox(pack, trip.Selected, trip.Box);
            if (res.pack == null) return Fail(trip, "not_fit");
            trip.Pack = res.pack;
            trip.Box = res.box;
            trip.Selected = Backpack.ReindexSelection(trip.Pack, trip.Selected);
            var putId = res.put != null ? res.put.Id : "";
            var tookId = res.took != null ? res.took.Id : "";
            TripLog.Record(trip, "box_swap", "put=" + putId + ",took=" + tookId);
            return Success(trip, res.put);
        }

        /// 踏上井台：灯油 +2（不超过上限）；Streak +1；phase = platform；记忆判定写进存档。
        /// M1 = 暗河井台（LevelIndex == 1），M2 = 井底井台（LevelIndex == 2）。
        /// M3 = 带着两枚不同层的灯芯踏上井台；或者三枚灯芯都已入架后，在暗河 / 井底井台补得。
        public static OpResult ReachPlatform(TripState trip, SaveData save)
        {
            Oil.Add(trip, Tuning.OilPlatform, "platform");
            trip.Streak = trip.Streak + 1;
            trip.Phase = "platform";
            trip.Scouted = false;
            TripLog.Record(trip, "platform", "level=" + trip.LevelIndex + ",streak=" + trip.Streak);
            if (save != null)
            {
                if (trip.LevelIndex == 1) Remember(save, "m1", trip);
                if (trip.LevelIndex == 2) Remember(save, "m2", trip);
                if (CanRecallThirdMemory(trip, save, trip.LevelIndex)) Remember(save, "m3", trip);
            }
            return Success(trip, null);
        }

        // 井台预告可以传入下一层可取得的灯芯；实际踏上井台时只检查背篓。
        internal static bool CanRecallThirdMemory(TripState trip, SaveData save, int platformLevel, int? nextWickLevel = null)
        {
            if (platformLevel >= 1 && Ending.AllWicksDelivered(save)) return true;
            var pack = trip?.Pack;
            if (pack == null) return false;

            var first = nextWickLevel;
            for (var i = 0; i < pack.Count; i++)
            {
                if (!ItemCatalog.IsWick(pack[i])) continue;
                var level = WickLevel(pack[i]);
                if (!level.HasValue) continue;
                if (first.HasValue && first != level) return true;
                first = level;
            }
            return false;
        }

        /// 余量：need = 下一层房间数，have = 当前灯油，margin = have - need。
        public static (int need, int have, int margin) Margin(TripState trip, int nextRoomCount)
        {
            var need = nextRoomCount > 0 ? nextRoomCount : 0;
            var have = trip.Oil;
            return (need, have, have - need);
        }

        /// 能否看前路：扣掉 1 格油后仍满足余量门槛，或者带着油壶。
        public static bool CanScout(TripState trip, int nextRoomCount)
        {
            if (trip == null) return false;
            var need = nextRoomCount > 0 ? nextRoomCount : 0;
            var oilAfter = trip.Oil + Tuning.OilScout;
            if (oilAfter >= need) return true;
            return HasOilPot(trip);
        }

        /// 看前路再下潜：扣 1 格油，Scouted = true。看不了时记 scout(rejected)，不扣油。
        public static OpResult Scout(TripState trip, int nextRoomCount)
        {
            if (!CanScout(trip, nextRoomCount))
            {
                TripLog.Record(trip, "scout", "rejected=true");
                return Fail(trip, "rejected");
            }
            Oil.Spend(trip, -Tuning.OilScout, "scout");
            trip.Scouted = true;
            TripLog.Record(trip, "scout", "rejected=false");
            TripLog.Record(trip, "choose", "option=scout");
            return Success(trip, null);
        }

        /// 继续下潜：LevelIndex + 1、RoomIndex 归 0、phase 回 room、清 scouted。
        public static void Descend(TripState trip)
        {
            TripLog.Record(trip, "choose", "option=descend");
            trip.LevelIndex = trip.LevelIndex + 1;
            trip.RoomIndex = 0;
            trip.Phase = "room";
            trip.Scouted = false;
            trip.Room = null;
            TripLog.Record(trip, "descend", "level=" + trip.LevelIndex);
        }

        /// 回井结算：背篓旧物入架、背篓灯芯计进度、背篓用具消失；
        /// 灯匣旧物入架、灯匣用具写回 save.Box；Trips + 1。
        public static void ReturnToHub(TripState trip, SaveData save)
        {
            if (trip.Phase == "settled" && trip.Result != null) return;
            TripLog.Record(trip, "choose", "option=return");
            var beforeGroups = CompletedGroups(save);
            var pack = trip.Pack != null ? new List<Item>(trip.Pack) : new List<Item>();
            var shelfAdded = new List<string>();
            var wickDelivered = new List<int>();

            for (var i = 0; i < pack.Count; i++)
            {
                var item = pack[i];
                if (item == null) continue;
                if (ItemCatalog.IsRelic(item))
                {
                    AddRelicToShelf(save, item, shelfAdded);
                }
                else if (ItemCatalog.IsWick(item))
                {
                    var lvl = WickLevel(item);
                    if (lvl.HasValue && save.WickDelivered != null && lvl.Value >= 0 && lvl.Value < save.WickDelivered.Length)
                    {
                        save.WickDelivered[lvl.Value] = true;
                        if (!wickDelivered.Contains(lvl.Value)) wickDelivered.Add(lvl.Value);
                    }
                }
                // 背篓里的用具：消失，不进任何存档。
            }

            var boxKept = SettleBox(trip, save, shelfAdded);
            save.Trips = save.Trips + 1;
            trip.Phase = "settled";

            TripLog.Record(trip, "return_hub");
            if (wickDelivered.Count > 0)
            {
                var levels = new List<string>();
                for (var i = 0; i < wickDelivered.Count; i++) levels.Add(wickDelivered[i].ToString(CultureInfo.InvariantCulture));
                TripLog.Record(trip, "wick_delivered", "levels=" + string.Join(",", levels));
            }
            if (shelfAdded.Count > 0) TripLog.Record(trip, "shelf_add", "ids=" + string.Join(",", shelfAdded));
            WithGroupDone(save, beforeGroups, trip);

            trip.Result = new TripResult
            {
                Kind = "return",
                Reason = null,
                ShelfAdded = shelfAdded,
                WickDelivered = wickDelivered,
                BoxKept = boxKept,
                Lost = new List<Item>()
            };
        }

        /// 失败结算（灯油耗尽 / 被水或根须合拢 / 被风吹出平台）：
        /// 背篓里的东西一律不进存档（旧物回池、灯芯回原位、用具消失）；
        /// 灯匣里那件带出（旧物入架、用具写回 save.Box）；Failures + 1、LastFailReason。
        public static void Fail(TripState trip, SaveData save, string reason)
        {
            if (trip.Phase == "settled" && trip.Result != null) return;
            var beforeGroups = CompletedGroups(save);
            var lost = trip.Pack != null ? new List<Item>(trip.Pack) : new List<Item>();
            var shelfAdded = new List<string>();

            var boxKept = SettleBox(trip, save, shelfAdded);
            save.Failures = save.Failures + 1;
            save.LastFailReason = reason;
            trip.Phase = "settled";

            TripLog.Record(trip, "fail", "reason=" + (reason ?? ""));
            if (shelfAdded.Count > 0) TripLog.Record(trip, "shelf_add", "ids=" + string.Join(",", shelfAdded));
            WithGroupDone(save, beforeGroups, trip);

            trip.Result = new TripResult
            {
                Kind = "fail",
                Reason = reason,
                ShelfAdded = shelfAdded,
                WickDelivered = new List<int>(),
                BoxKept = boxKept,
                Lost = lost
            };
        }

        // —— 内部辅助 ——

        private static OpResult Success(TripState trip, Item item)
        {
            return new OpResult { Ok = true, Reason = null, Item = item, Oil = trip != null ? trip.Oil : 0 };
        }

        private static OpResult Fail(TripState trip, string reason, Item item = null)
        {
            return new OpResult { Ok = false, Reason = reason, Item = item, Oil = trip != null ? trip.Oil : 0 };
        }

        private static bool ValidIndex(IReadOnlyList<Item> list, int index)
        {
            return list != null && index >= 0 && index < list.Count;
        }

        private static Drop DropToRoom(TripState trip, Item item, GridPos? at)
        {
            var room = trip.Room;
            if (room == null || room.Drops == null) return null;
            var pos = at.HasValue ? at.Value : room.Spawn;
            var drop = new Drop { Item = item, Tx = pos.Tx, Ty = pos.Ty };
            room.Drops.Add(drop);
            return drop;
        }

        public static bool HasOilPot(TripState trip)
        {
            return trip != null && (IsOilPot(trip.Box) || FindOilPot(trip.Pack) >= 0);
        }

        private static bool IsOilPot(Item item) => item != null && item.Id == "oil_pot";

        private static int FindOilPot(IReadOnlyList<Item> pack)
        {
            if (pack == null) return -1;
            for (var i = pack.Count - 1; i >= 0; i--)
                if (IsOilPot(pack[i])) return i;
            return -1;
        }
        private static void Remember(SaveData save, string id, TripState trip)
        {
            if (id == "m1") { if (save.M1) return; save.M1 = true; }
            else if (id == "m2") { if (save.M2) return; save.M2 = true; }
            else if (id == "m3") { if (save.M3) return; save.M3 = true; }
            else return;
            TripLog.Record(trip, "memory", id);
        }

        private static bool AddRelicToShelf(SaveData save, Item item, List<string> shelfAdded)
        {
            if (save == null || !ItemCatalog.IsRelic(item)) return false;
            if (save.Shelf == null) save.Shelf = new List<string>();
            if (save.Shelf.Contains(item.Id)) return false;
            save.Shelf.Add(item.Id);
            if (!shelfAdded.Contains(item.Id)) shelfAdded.Add(item.Id);
            return true;
        }

        internal static HashSet<string> CompletedGroups(SaveData save)
        {
            var done = new HashSet<string>();
            if (save == null || save.Shelf == null) return done;
            var owned = new HashSet<string>(save.Shelf);
            foreach (var pair in ItemCatalog.ShelfGroups)
            {
                var all = true;
                for (var i = 0; i < pair.Value.Length; i++)
                {
                    if (!owned.Contains(pair.Value[i])) { all = false; break; }
                }
                if (all) done.Add(pair.Key);
            }
            return done;
        }

        private static void WithGroupDone(SaveData save, HashSet<string> beforeGroups, TripState trip)
        {
            var after = CompletedGroups(save);
            foreach (var group in after)
            {
                if (!beforeGroups.Contains(group)) TripLog.Record(trip, "group_done", "group=" + group);
            }
        }

        private static int? WickLevel(Item item)
        {
            if (item == null || string.IsNullOrEmpty(item.Id)) return null;
            if (ItemCatalog.All.TryGetValue(item.Id, out var def) && def != null && def.Level >= 0) return def.Level;
            if (item.Id.StartsWith("wick_", StringComparison.Ordinal))
            {
                if (int.TryParse(item.Id.Substring(5), NumberStyles.None, CultureInfo.InvariantCulture, out var lvl)) return lvl;
            }
            return null;
        }

        private static Item SettleBox(TripState trip, SaveData save, List<string> shelfAdded)
        {
            var boxItem = trip.Box;
            if (boxItem != null && ItemCatalog.IsRelic(boxItem)) AddRelicToShelf(save, boxItem, shelfAdded);
            if (save != null) save.Box = boxItem != null && ItemCatalog.IsTool(boxItem) ? boxItem : null;
            return boxItem;
        }
    }
}
