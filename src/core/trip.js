// 一趟的状态机（设计 4.1–4.3、18.2–18.5）。
// 全部是纯函数风格的规则函数：接收 trip / save，就地修改 trip（必要时改 save），返回小结果对象。
// 不 import 世界层（levels / rooms / platform），需要房间时由参数传入。
import {
  OIL_START, OIL_ENTER_ROOM, OIL_PLATFORM, OIL_POT, OIL_SCOUT,
  OIL_ROCK_HIT, OIL_SHADOW_EMPTY
} from "./constants.js";
import {
  ITEMS, SHELF_GROUPS,
  isRelic, isTool, isWick
} from "./items.js";
import {
  canAdd, pushItem, removeAt, takeTop,
  swapWithBox, reindexSelection
} from "./backpack.js";
import { spendOil, addOil } from "./oil.js";

// 往 trip.log 推一条事件；t 取已记录条数，作为确定性的逻辑序号（规则层不读时钟）。
function record(trip, event, detail) {
  if (!Array.isArray(trip.log)) trip.log = [];
  const entry = { t: trip.log.length, event };
  if (detail !== undefined) entry.detail = detail;
  trip.log.push(entry);
  return entry;
}

// 每层房间数之外不需要世界知识；这里只处理「下一层用几格油」的余量计算。

// 新建一趟：灯油 5、背篓空、灯匣沿用存档里的那件。
export function startTrip(save, seed) {
  const trip = {
    seed,
    phase: "room",
    levelIndex: 0,
    roomIndex: 0,
    oil: OIL_START,
    pack: [],
    selected: 0,
    box: save && save.box ? { ...save.box } : null,
    streak: 0,
    wicksThisTrip: 0,
    room: null,
    scouted: false,
    lostItems: [],
    result: null,
    log: []
  };
  record(trip, "depart");
  return trip;
}

// 进入一间房：灯油 -1；绑定房间；phase 回到 room。
// 房间若带 levelIndex / index，以房间为准同步到 trip。
export function enterRoom(trip, room) {
  trip.room = room;
  trip.phase = "room";
  if (room) {
    if (Number.isInteger(room.levelIndex)) trip.levelIndex = room.levelIndex;
    if (Number.isInteger(room.index)) trip.roomIndex = room.index;
  }
  record(trip, "enter_room", {
    levelIndex: trip.levelIndex,
    roomIndex: trip.roomIndex,
    type: room ? room.type : null
  });
  spendOil(trip, -OIL_ENTER_ROOM, "enter_room");
  return { ok: true, oil: trip.oil, room: room || null };
}

// 捡房间里的一件物品。放不下或下标无效返回 { ok: false }，不改任何状态。
export function pickUp(trip, pickupIndex) {
  const room = trip.room;
  const pickup = room && Array.isArray(room.pickups) ? room.pickups[pickupIndex] : null;
  if (!pickup || pickup.taken || !pickup.item) return { ok: false, reason: "invalid" };
  const item = pickup.item;
  if (!canAdd(trip.pack, item)) return { ok: false, reason: "full", item };
  trip.pack = pushItem(trip.pack, item);
  pickup.taken = true;
  trip.selected = reindexSelection(trip.pack, trip.selected);
  record(trip, "pick_up", { item });
  if (isTool(item)) record(trip, "tool_found", { item });
  return { ok: true, item };
}

// 捡回掉在地上的一件（落石掉落 / 主动丢弃）。捡回后压到背篓顶。
export function pickUpDrop(trip, dropIndex) {
  const room = trip.room;
  const drops = room && Array.isArray(room.drops) ? room.drops : null;
  const drop = drops ? drops[dropIndex] : null;
  if (!drop || !drop.item) return { ok: false, reason: "invalid" };
  const item = drop.item;
  if (!canAdd(trip.pack, item)) return { ok: false, reason: "full", item };
  trip.pack = pushItem(trip.pack, item);
  drops.splice(dropIndex, 1);
  trip.selected = reindexSelection(trip.pack, trip.selected);
  record(trip, "pick_up", { item });
  if (isTool(item)) record(trip, "tool_found", { item });
  return { ok: true, item };
}

// 拿灯芯：背篓放得下才拿；拿到后房间醒（awake = true），本趟灯芯计数 +1。
// 房间没有灯芯（已带回灯芯的层按旧物屋处理）或灯芯已被拿走时返回 { ok: false }。
export function takeWick(trip) {
  const room = trip.room;
  const wick = room ? room.wick : null;
  if (!wick || wick.taken || !wick.item) return { ok: false, reason: "no_wick" };
  const item = wick.item;
  if (!canAdd(trip.pack, item)) return { ok: false, reason: "full" };
  trip.pack = pushItem(trip.pack, item);
  wick.taken = true;
  room.awake = true;
  trip.wicksThisTrip = (trip.wicksThisTrip || 0) + 1;
  trip.selected = reindexSelection(trip.pack, trip.selected);
  record(trip, "wick_taken", { levelIndex: trip.levelIndex });
  return { ok: true, item, wicksThisTrip: trip.wicksThisTrip };
}

// 把一件东西放到当前房间的地上（落石掉落 / 主动丢弃）。pos 可省略，默认房间出生点。
function dropToRoom(trip, item, pos) {
  const room = trip.room;
  if (!room || !Array.isArray(room.drops)) return null;
  const at = pos && Number.isFinite(pos.tx) && Number.isFinite(pos.ty)
    ? pos
    : (room.spawn || { tx: 0, ty: 0 });
  const drop = { item, tx: at.tx, ty: at.ty };
  room.drops.push(drop);
  return drop;
}

// 被落石砸中：灯油 -1；背篓顶件掉在原地（进 room.drops，可捡回）。
// pos 为可选的玩家所在格坐标 { tx, ty }；不传则落在房间出生点。
export function hitByRock(trip, pos) {
  spendOil(trip, -OIL_ROCK_HIT, "rock_hit");
  const res = takeTop(trip.pack);
  trip.pack = res.pack;
  trip.selected = reindexSelection(trip.pack, trip.selected);
  if (res.item) dropToRoom(trip, res.item, pos);
  record(trip, "rock_hit", { dropped: res.item || null });
  return { ok: true, dropped: res.item || null, oil: trip.oil };
}

// 被井影碰到：顶件被拿走（记入 lostItems，本趟拿不回来）；背篓为空则灯油 -1。
// 灯匣不受影响。
export function touchedByShadow(trip) {
  if (Array.isArray(trip.pack) && trip.pack.length > 0) {
    const res = takeTop(trip.pack);
    trip.pack = res.pack;
    trip.selected = reindexSelection(trip.pack, trip.selected);
    if (!Array.isArray(trip.lostItems)) trip.lostItems = [];
    trip.lostItems.push(res.item);
    record(trip, "shadow_touch", { taken: res.item });
    return { ok: true, taken: res.item, oil: trip.oil };
  }
  spendOil(trip, -OIL_SHADOW_EMPTY, "shadow_empty");
  return { ok: true, taken: null, oil: trip.oil };
}

// 使用选中格的用具（切片只有油壶：灯油 +2，不超过上限）。用后该件消失。
// 选中格不是用具（或为空）返回 { ok: false }，不改任何状态。
export function useSelected(trip) {
  const pack = Array.isArray(trip.pack) ? trip.pack : [];
  const item = pack[trip.selected];
  if (!item) return { ok: false, reason: "empty" };
  if (!isTool(item)) return { ok: false, reason: "not_tool" };
  const res = removeAt(pack, trip.selected);
  trip.pack = res.pack;
  trip.selected = reindexSelection(trip.pack, trip.selected);
  addOil(trip, OIL_POT, "use_tool");
  record(trip, "tool_used", { item: res.item, oil: trip.oil });
  return { ok: true, item: res.item, oil: trip.oil };
}

// 丢弃选中格那件到原地（room.drops）。pos 可选，默认房间出生点。
export function discardSelected(trip, pos) {
  const pack = Array.isArray(trip.pack) ? trip.pack : [];
  const item = pack[trip.selected];
  if (!item) return { ok: false, reason: "empty" };
  const res = removeAt(pack, trip.selected);
  trip.pack = res.pack;
  trip.selected = reindexSelection(trip.pack, trip.selected);
  dropToRoom(trip, res.item, pos);
  record(trip, "discard", { item: res.item });
  return { ok: true, item: res.item };
}

// 选中格与灯匣互换。灯芯和大件放不进灯匣（fitsInBox 为假）时返回 { ok: false }。
export function boxSwapSelected(trip) {
  const pack = Array.isArray(trip.pack) ? trip.pack : [];
  const index = trip.selected;
  if (!pack[index]) return { ok: false, reason: "empty" };
  const res = swapWithBox(pack, index, trip.box || null);
  if (!res) return { ok: false, reason: "not_fit" };
  trip.pack = res.pack;
  trip.box = res.box;
  trip.selected = reindexSelection(trip.pack, trip.selected);
  record(trip, "box_swap", { put: res.put, took: res.took });
  return { ok: true, put: res.put, took: res.took, box: trip.box };
}

// 记住一段记忆（达成即写进 save，之后失败也不丢）。
function remember(save, id, trip, recalled) {
  if (!save.memories) save.memories = {};
  if (save.memories[id]) return false;
  save.memories[id] = true;
  recalled.push(id);
  record(trip, "memory", { id });
  return true;
}

// 踏上井台：灯油 +2（不超过上限）；streak +1；记忆判定；phase = platform。
// m1 = 暗河井台（levelIndex === 1），m2 = 井底井台（levelIndex === 2），
// m3 = 踏上井台时本趟已有两枚灯芯（wicksThisTrip >= 2）。
export function reachPlatform(trip, save) {
  addOil(trip, OIL_PLATFORM, "platform");
  trip.streak = (trip.streak || 0) + 1;
  trip.phase = "platform";
  trip.scouted = false;
  record(trip, "platform", { levelIndex: trip.levelIndex, streak: trip.streak });
  const recalled = [];
  if (save) {
    if (trip.levelIndex === 1) remember(save, "m1", trip, recalled);
    if (trip.levelIndex === 2) remember(save, "m2", trip, recalled);
    if ((trip.wicksThisTrip || 0) >= 2) remember(save, "m3", trip, recalled);
  }
  return { ok: true, oil: trip.oil, streak: trip.streak, memories: recalled };
}

// 余量：need = 下一层房间数，have = 当前灯油，margin = have - need。
export function platformMargin(trip, nextRoomCount) {
  const need = Number.isFinite(nextRoomCount) && nextRoomCount > 0 ? nextRoomCount : 0;
  const have = trip.oil;
  return { need, have, margin: have - need };
}

// 背篓里有没有油壶（看前路被拒时的兜底）。
function hasOilPot(pack) {
  if (!Array.isArray(pack)) return false;
  return pack.some((item) => isTool(item) && item.id === "oil_pot");
}

// 能否看前路：扣掉 1 格油后仍够走完下一层，或者背篓里有油壶。
export function canScout(trip, nextRoomCount) {
  const need = Number.isFinite(nextRoomCount) && nextRoomCount > 0 ? nextRoomCount : 0;
  const oilAfter = trip.oil + OIL_SCOUT;
  if (oilAfter >= need) return true;
  return hasOilPot(trip.pack);
}

// 看前路再下潜：扣 1 格油，trip.scouted = true。看不了时记 scout { rejected: true }，不扣油。
export function scout(trip, nextRoomCount) {
  if (!canScout(trip, nextRoomCount)) {
    record(trip, "scout", { rejected: true });
    return { ok: false, rejected: true, oil: trip.oil };
  }
  spendOil(trip, -OIL_SCOUT, "scout");
  trip.scouted = true;
  record(trip, "scout", { rejected: false });
  record(trip, "choose", { option: "scout" });
  return { ok: true, rejected: false, oil: trip.oil, scouted: true };
}

// 继续下潜：levelIndex + 1、roomIndex 归 0、phase = room（房间由调用方随后给）。
export function descend(trip) {
  record(trip, "choose", { option: "descend" });
  trip.levelIndex += 1;
  trip.roomIndex = 0;
  trip.phase = "room";
  trip.scouted = false;
  trip.room = null;
  record(trip, "descend", { levelIndex: trip.levelIndex });
  return { ok: true, levelIndex: trip.levelIndex };
}

// 把一件旧物写进失物架；已在架上的不重复记。
function addRelicToShelf(save, item, shelfAdded) {
  if (!isRelic(item)) return false;
  if (!save.shelf) save.shelf = {};
  if (save.shelf[item.id]) return false;
  save.shelf[item.id] = true;
  if (!shelfAdded.includes(item.id)) shelfAdded.push(item.id);
  return true;
}

// 当前已集齐的分组集合（用于判断本次是否新集齐一组）。
function completedGroups(save) {
  const done = new Set();
  const shelf = save && save.shelf ? save.shelf : {};
  for (const [group, ids] of Object.entries(SHELF_GROUPS)) {
    if (ids.every((id) => shelf[id] === true)) done.add(group);
  }
  return done;
}

// 灯芯所属层：优先读物品表，回退解析 id（wick_0 等）。
function wickLevel(item) {
  const def = ITEMS[item.id];
  if (def && Number.isInteger(def.level)) return def.level;
  const m = /^wick_(\d+)$/.exec(item.id || "");
  return m ? Number(m[1]) : null;
}

// 灯匣结算：旧物入架；用具写回 save.box；其他清空。返回结果里的 boxKept（带出的那件）。
function settleBox(trip, save, shelfAdded) {
  const boxItem = trip.box || null;
  if (boxItem && isRelic(boxItem)) addRelicToShelf(save, boxItem, shelfAdded);
  save.box = boxItem && isTool(boxItem) ? boxItem : null;
  return boxItem;
}

function withGroupDone(save, beforeGroups, trip) {
  const after = completedGroups(save);
  for (const group of after) {
    if (!beforeGroups.has(group)) record(trip, "group_done", { group });
  }
}

// 回井结算：背篓旧物入架、背篓灯芯计入进度、背篓用具消失；
// 灯匣旧物入架、灯匣用具写回 save.box。灯油与背篓由下一趟 startTrip 重置。
export function returnToHub(trip, save) {
  if (trip.phase === "settled" && trip.result) return trip.result;
  record(trip, "choose", { option: "return" });
  const beforeGroups = completedGroups(save);
  const pack = Array.isArray(trip.pack) ? trip.pack.slice() : [];
  const shelfAdded = [];
  const wickDelivered = [];

  for (const item of pack) {
    if (!item) continue;
    if (isRelic(item)) {
      addRelicToShelf(save, item, shelfAdded);
    } else if (isWick(item)) {
      const lvl = wickLevel(item);
      if (lvl !== null && lvl >= 0 && lvl < save.wickDelivered.length) {
        save.wickDelivered[lvl] = true;
        if (!wickDelivered.includes(lvl)) wickDelivered.push(lvl);
      }
    }
    // 背篓里的用具：消失，不进任何存档。
  }

  const boxKept = settleBox(trip, save, shelfAdded);
  if (!save.stats) save.stats = { trips: 0, failures: 0, lastFailReason: null };
  save.stats.trips += 1;
  trip.phase = "settled";

  record(trip, "return_hub");
  if (wickDelivered.length > 0) record(trip, "wick_delivered", { levels: wickDelivered });
  if (shelfAdded.length > 0) record(trip, "shelf_add", { ids: shelfAdded });
  withGroupDone(save, beforeGroups, trip);

  trip.result = {
    kind: "return",
    reason: null,
    shelfAdded,
    wickDelivered,
    boxKept,
    lost: []
  };
  return trip.result;
}

// 失败结算（灯油耗尽 / 被水或根须合拢 / 被风吹出平台）：
// 背篓里的东西一律不进存档（旧物回池、灯芯回原位、用具消失）；
// 灯匣里那件带出（旧物入架、用具写回 save.box）。
export function failTrip(trip, save, reason) {
  if (trip.phase === "settled" && trip.result) return trip.result;
  const beforeGroups = completedGroups(save);
  const pack = Array.isArray(trip.pack) ? trip.pack.slice() : [];
  const lost = pack.slice();
  const shelfAdded = [];

  const boxKept = settleBox(trip, save, shelfAdded);
  if (!save.stats) save.stats = { trips: 0, failures: 0, lastFailReason: null };
  save.stats.failures += 1;
  save.stats.lastFailReason = reason !== undefined ? reason : null;
  trip.phase = "settled";

  record(trip, "fail", { reason: reason !== undefined ? reason : null });
  if (shelfAdded.length > 0) record(trip, "shelf_add", { ids: shelfAdded });
  withGroupDone(save, beforeGroups, trip);

  trip.result = {
    kind: "fail",
    reason: reason !== undefined ? reason : null,
    shelfAdded,
    wickDelivered: [],
    boxKept,
    lost
  };
  return trip.result;
}
