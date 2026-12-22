// A 组规则核心测试：背篓栈、灯油与光圈、一趟状态机、存档仓库。
import test from "node:test";
import assert from "node:assert/strict";
import {
  PACK_SLOTS, OIL_MAX, OIL_START, LIGHT_RADIUS, LEVEL_COUNT, MEMORY_IDS
} from "../src/core/constants.js";
import { makeItem, ITEMS, SHELF_GROUPS } from "../src/core/items.js";
import * as backpack from "../src/core/backpack.js";
import * as oil from "../src/core/oil.js";
import * as tripMod from "../src/core/trip.js";
import * as saveMod from "../src/core/save.js";

const {
  usedSlots, canAdd, pushItem, topItem, removeAt, takeTop, swapWithBox, reindexSelection
} = backpack;
const { spendOil, addOil, lightTier, lightRadius } = oil;
const {
  startTrip, enterRoom, pickUp, pickUpDrop, takeWick, hitByRock, touchedByShadow,
  useSelected, discardSelected, boxSwapSelected, reachPlatform, platformMargin,
  canScout, scout, descend, returnToHub, failTrip
} = tripMod;
const { defaultSave, serialize, deserialize, createStore } = saveMod;

const item = (id) => makeItem(id);

function makePickup(inst, extra = {}) {
  return { item: inst, tx: 1, ty: 1, hidden: false, taken: false, ...extra };
}

function makeRoom(opts = {}) {
  return {
    type: opts.type ?? "relic",
    wake: opts.wake ?? null,
    levelIndex: opts.levelIndex ?? 0,
    index: opts.index ?? 0,
    layoutId: opts.layoutId ?? "test",
    w: 12,
    h: 8,
    tiles: [],
    spawn: opts.spawn ?? { tx: 1, ty: 1 },
    exit: opts.exit ?? { tx: 10, ty: 1 },
    pickups: opts.pickups ?? [],
    wick: opts.wick ?? null,
    drops: opts.drops ?? [],
    rockLanes: [],
    water: null,
    awake: opts.awake ?? false,
    elapsed: 0
  };
}

function events(trip, name) {
  return trip.log.filter((e) => e.event === name);
}

function lastEvent(trip) {
  return trip.log[trip.log.length - 1];
}

// ---------- 接口形状 ----------

test("导出接口名与契约一致，背篓没有排序 / 交换两格的接口", () => {
  assert.deepEqual(Object.keys(backpack).sort(), [
    "canAdd", "pushItem", "reindexSelection", "removeAt",
    "swapWithBox", "takeTop", "topItem", "usedSlots"
  ]);
  assert.deepEqual(Object.keys(oil).sort(), ["addOil", "lightRadius", "lightTier", "spendOil"]);
  assert.deepEqual(Object.keys(saveMod).sort(), ["createStore", "defaultSave", "deserialize", "serialize"]);
  assert.deepEqual(Object.keys(tripMod).sort(), [
    "boxSwapSelected", "canScout", "descend", "discardSelected", "enterRoom", "failTrip",
    "hitByRock", "pickUp", "pickUpDrop", "platformMargin", "reachPlatform", "returnToHub",
    "scout", "startTrip", "takeWick", "touchedByShadow", "useSelected"
  ]);
});

// ---------- backpack.js ----------

test("背篓占格按 size 累加，大件占 2 格，上限 4 格", () => {
  assert.equal(usedSlots([]), 0);
  const cup = item("cup_half");
  const big = item("tray_wood");
  assert.equal(big.size, 2);
  assert.equal(usedSlots([cup, big]), 3);

  const four = [item("cup_half"), item("saucer"), item("spool"), item("oil_pot")];
  assert.equal(usedSlots(four), PACK_SLOTS);
  // 第四件小件放满后，第五件小件放不下
  assert.equal(canAdd(four, item("cup_half")), false);
  assert.equal(pushItem(four, item("cup_half")), null);
  // 3 件小件 + 1 件大件 = 5 格，放不下
  const three = [item("cup_half"), item("saucer"), item("spool")];
  assert.equal(canAdd(three, big), false);
  assert.equal(pushItem(three, big), null);
  // 2 件小件 + 1 件大件 = 4 格，放得下
  const two = [item("cup_half"), item("saucer")];
  assert.equal(canAdd(two, big), true);
  const pushed = pushItem(two, big);
  assert.equal(pushed.length, 3);
  assert.equal(usedSlots(pushed), PACK_SLOTS);
  // 不改原数组
  assert.equal(two.length, 2);
});

test("压顶 / 顶件 / 空包", () => {
  assert.equal(topItem([]), null);
  const a = item("cup_half");
  const b = item("saucer");
  const pack = pushItem(pushItem([], a), b);
  assert.equal(topItem(pack), b);
  assert.deepEqual(takeTop([]), { pack: [], item: null });
  const taken = takeTop(pack);
  assert.equal(taken.item, b);
  assert.deepEqual(taken.pack, [a]);
  assert.equal(pack.length, 2);
});

test("removeAt 取任意一格，上面的自然下落", () => {
  const a = item("cup_half");
  const b = item("saucer");
  const c = item("spool");
  const pack = [a, b, c];
  const mid = removeAt(pack, 1);
  assert.equal(mid.item, b);
  assert.deepEqual(mid.pack, [a, c]);
  assert.equal(mid.pack[mid.pack.length - 1], c);
  const invalid = removeAt(pack, 5);
  assert.equal(invalid.item, null);
  assert.deepEqual(invalid.pack, [a, b, c]);
});

test("swapWithBox：空匣放入、非空互换（匣中件压到背篓顶）", () => {
  const cup = item("cup_half");
  const pot = item("oil_pot");
  const saucer = item("saucer");

  const first = swapWithBox([cup, pot], 0, null);
  assert.equal(first.put, cup);
  assert.equal(first.took, null);
  assert.equal(first.box, cup);
  assert.deepEqual(first.pack, [pot]);

  const second = swapWithBox([pot, saucer], 1, cup);
  assert.equal(second.put, saucer);
  assert.equal(second.took, cup);
  assert.equal(second.box, saucer);
  assert.deepEqual(second.pack, [pot, cup]);
  assert.equal(second.pack[second.pack.length - 1], cup);
});

test("swapWithBox：灯芯与大件放不进灯匣，返回 null 且不改变输入", () => {
  const wick = item("wick_0");
  const big = item("tray_wood");
  const pack = [wick, big];
  assert.equal(swapWithBox(pack, 0, null), null);
  assert.equal(swapWithBox(pack, 1, null), null);
  assert.equal(swapWithBox(pack, 9, null), null);
  assert.deepEqual(pack, [wick, big]);
});

test("reindexSelection 内容变化后回到顶件", () => {
  assert.equal(reindexSelection([], 0), 0);
  const pack = [item("cup_half"), item("saucer"), item("spool")];
  assert.equal(reindexSelection(pack, 0), 2);
  assert.equal(reindexSelection(pack, 99), 2);
  assert.equal(reindexSelection(pack.slice(0, 1), 0), 0);
});

// ---------- oil.js ----------

test("spendOil 减到 0 为止并记 oil_out / oil_low", () => {
  const trip = { oil: 2, log: [] };
  assert.equal(spendOil(trip, 1, "enter_room"), 1);
  assert.equal(trip.oil, 1);
  assert.equal(lastEvent(trip).event, "oil_low");
  assert.deepEqual(lastEvent(trip).detail, { oil: 1 });

  assert.equal(spendOil(trip, 5, "test"), 0);
  assert.equal(trip.oil, 0);
  assert.equal(lastEvent(trip).event, "oil_out");
  const len = trip.log.length;
  // 已经是 0 时再扣不会变成负数，也不重复记 oil_out
  assert.equal(spendOil(trip, 1, "again"), 0);
  assert.equal(trip.log.length, len);

  const jump = { oil: 5, log: [] };
  spendOil(jump, 5, "big");
  assert.equal(jump.oil, 0);
  assert.equal(lastEvent(jump).event, "oil_out");
});

test("addOil 不超过 OIL_MAX", () => {
  const trip = { oil: 4, log: [] };
  assert.equal(addOil(trip, 2, "platform"), OIL_MAX);
  assert.equal(trip.oil, OIL_MAX);
  assert.equal(addOil(trip, 0, "none"), OIL_MAX);
});

test("lightTier 与 lightRadius：档位、风屋降一档、掩灯 1.5", () => {
  assert.equal(lightTier(5), "large");
  assert.equal(lightTier(4), "large");
  assert.equal(lightTier(3), "mid");
  assert.equal(lightTier(2), "mid");
  assert.equal(lightTier(1), "small");
  assert.equal(lightTier(0), "small");

  assert.equal(lightRadius(5), LIGHT_RADIUS.large);
  assert.equal(lightRadius(4), LIGHT_RADIUS.large);
  assert.equal(lightRadius(3), LIGHT_RADIUS.mid);
  assert.equal(lightRadius(2), LIGHT_RADIUS.mid);
  assert.equal(lightRadius(1), LIGHT_RADIUS.small);

  // 风屋降一档
  assert.equal(lightRadius(5, { wind: true }), LIGHT_RADIUS.mid);
  assert.equal(lightRadius(3, { wind: true }), LIGHT_RADIUS.small);
  assert.equal(lightRadius(1, { wind: true }), LIGHT_RADIUS.small);

  // 掩灯固定 1.5 格；风屋不叠加改变掩灯
  assert.equal(lightRadius(5, { veiled: true }), 1.5);
  assert.equal(lightRadius(5, { veiled: true, wind: true }), 1.5);
});

// ---------- trip.js：出发与进房 ----------

test("startTrip：灯油 5、背篓空、灯匣沿用存档", () => {
  const save = defaultSave();
  const trip = startTrip(save, 42);
  assert.equal(trip.seed, 42);
  assert.equal(trip.oil, OIL_START);
  assert.equal(trip.oil, OIL_MAX);
  assert.deepEqual(trip.pack, []);
  assert.equal(trip.selected, 0);
  assert.equal(trip.box, null);
  assert.equal(trip.phase, "room");
  assert.equal(trip.levelIndex, 0);
  assert.equal(trip.roomIndex, 0);
  assert.equal(trip.streak, 0);
  assert.equal(trip.wicksThisTrip, 0);
  assert.equal(trip.room, null);
  assert.equal(trip.scouted, false);
  assert.deepEqual(trip.lostItems, []);
  assert.equal(trip.result, null);
  assert.equal(trip.log[0].event, "depart");
  assert.equal(typeof trip.log[0].t, "number");

  save.box = item("oil_pot");
  const trip2 = startTrip(save, 43);
  assert.deepEqual(trip2.box, item("oil_pot"));
  assert.notEqual(trip2.box, save.box);
});

test("enterRoom：灯油 -1、绑定房间、同步层与房间下标", () => {
  const save = defaultSave();
  const trip = startTrip(save, 1);
  const room = makeRoom({ levelIndex: 0, index: 2, type: "relic" });
  const res = enterRoom(trip, room);
  assert.equal(res.ok, true);
  assert.equal(trip.oil, 4);
  assert.equal(trip.room, room);
  assert.equal(trip.roomIndex, 2);
  assert.equal(trip.phase, "room");
  const ev = lastEvent(trip);
  assert.equal(ev.event, "enter_room");
  assert.deepEqual(ev.detail, { levelIndex: 0, roomIndex: 2, type: "relic" });

  // 灯油降到 0：记 oil_out，不自动结算
  trip.oil = 1;
  enterRoom(trip, makeRoom({ levelIndex: 1, index: 0, type: "rock" }));
  assert.equal(trip.oil, 0);
  assert.equal(trip.levelIndex, 1);
  assert.equal(lastEvent(trip).event, "oil_out");
  assert.equal(trip.phase, "room");
});

// ---------- trip.js：拾取 ----------

test("pickUp：捡起、压顶、选中回顶；放不下与无效下标被拒", () => {
  const trip = startTrip(defaultSave(), 1);
  const room = makeRoom({
    pickups: [
      makePickup(item("cup_half")),
      makePickup(item("oil_pot")),
      makePickup(item("saucer")),
      makePickup(item("spool"))
    ]
  });
  enterRoom(trip, room);

  const r0 = pickUp(trip, 0);
  assert.equal(r0.ok, true);
  assert.equal(trip.pack.length, 1);
  assert.equal(trip.selected, 0);
  assert.equal(room.pickups[0].taken, true);
  assert.equal(events(trip, "pick_up").length, 1);

  // 重复捡同一件被拒
  assert.equal(pickUp(trip, 0).ok, false);
  assert.equal(pickUp(trip, 99).ok, false);

  const r1 = pickUp(trip, 1);
  assert.equal(r1.ok, true);
  assert.equal(trip.pack[trip.pack.length - 1].id, "oil_pot");
  assert.equal(trip.selected, 1);
  assert.equal(events(trip, "tool_found").length, 1);

  // 再捡两件小件占满 4 格
  assert.equal(pickUp(trip, 2).ok, true);
  assert.equal(pickUp(trip, 3).ok, true);
  assert.equal(usedSlots(trip.pack), PACK_SLOTS);
  assert.equal(trip.selected, 3);

  // 满格后再放一件小件 / 大件都失败，且不改状态
  room.pickups.push(makePickup(item("cup_half")));
  room.pickups.push(makePickup(item("tray_wood")));
  const fullSmall = pickUp(trip, 4);
  assert.equal(fullSmall.ok, false);
  assert.equal(room.pickups[4].taken, false);
  const fullBig = pickUp(trip, 5);
  assert.equal(fullBig.ok, false);
  assert.equal(trip.pack.length, 4);
});

test("pickUp：大件占 2 格，剩 1 格时放不下大件但放得下小件", () => {
  const trip = startTrip(defaultSave(), 1);
  const room = makeRoom({
    pickups: [makePickup(item("cup_half")), makePickup(item("saucer")), makePickup(item("spool")), makePickup(item("tray_wood"))]
  });
  enterRoom(trip, room);
  pickUp(trip, 0);
  pickUp(trip, 1);
  pickUp(trip, 2);
  assert.equal(usedSlots(trip.pack), 3);
  const res = pickUp(trip, 3);
  assert.equal(res.ok, false);
  assert.equal(res.reason, "full");
  assert.equal(room.pickups[3].taken, false);

  // 只剩 2 格时大件恰好放得下
  const trip2 = startTrip(defaultSave(), 2);
  const room2 = makeRoom({ pickups: [makePickup(item("cup_half")), makePickup(item("saucer")), makePickup(item("tray_wood"))] });
  enterRoom(trip2, room2);
  pickUp(trip2, 0);
  pickUp(trip2, 1);
  const big = pickUp(trip2, 2);
  assert.equal(big.ok, true);
  assert.equal(usedSlots(trip2.pack), 4);
});

test("pickUpDrop：捡回落石 / 丢弃物；满格时留在原地", () => {
  const trip = startTrip(defaultSave(), 1);
  const room = makeRoom();
  room.drops.push({ item: item("oil_pot"), tx: 3, ty: 4 });
  enterRoom(trip, room);

  const res = pickUpDrop(trip, 0);
  assert.equal(res.ok, true);
  assert.deepEqual(trip.pack.map((i) => i.id), ["oil_pot"]);
  assert.equal(room.drops.length, 0);
  assert.equal(events(trip, "tool_found").length, 1);

  assert.equal(pickUpDrop(trip, 0).ok, false);

  // 背篓满时捡不回，掉落物仍在
  while (trip.pack.length < 4) trip.pack.push(item("cup_half"));
  room.drops.push({ item: item("saucer"), tx: 2, ty: 2 });
  const full = pickUpDrop(trip, 0);
  assert.equal(full.ok, false);
  assert.equal(full.reason, "full");
  assert.equal(room.drops.length, 1);
});

// ---------- trip.js：灯芯 ----------

test("takeWick：拿到后房间醒、计数 +1、选中回顶", () => {
  const trip = startTrip(defaultSave(), 1);
  const room = makeRoom({
    type: "wick",
    levelIndex: 0,
    index: 2,
    wick: { item: item("wick_0"), tx: 8, ty: 2, taken: false }
  });
  enterRoom(trip, room);
  trip.pack = [item("cup_half"), item("saucer")];
  trip.selected = 0;

  const res = takeWick(trip);
  assert.equal(res.ok, true);
  assert.equal(res.wicksThisTrip, 1);
  assert.equal(room.awake, true);
  assert.equal(room.wick.taken, true);
  assert.equal(usedSlots(trip.pack), 4);
  assert.equal(trip.pack[trip.pack.length - 1].id, "wick_0");
  assert.equal(trip.selected, 2);
  assert.equal(trip.wicksThisTrip, 1);
  const ev = lastEvent(trip);
  assert.equal(ev.event, "wick_taken");
  assert.deepEqual(ev.detail, { levelIndex: 0 });

  // 同一枚灯芯不能再拿
  assert.equal(takeWick(trip).ok, false);
  assert.equal(trip.wicksThisTrip, 1);
});

test("takeWick：背篓放不下灯芯时失败，房间不醒、计数不变", () => {
  const trip = startTrip(defaultSave(), 1);
  const room = makeRoom({
    type: "wick",
    wick: { item: item("wick_0"), tx: 8, ty: 2, taken: false }
  });
  trip.pack = [item("cup_half"), item("saucer"), item("spool"), item("oil_pot")];
  enterRoom(trip, room);
  const before = trip.log.length;
  const res = takeWick(trip);
  assert.equal(res.ok, false);
  assert.equal(res.reason, "full");
  assert.equal(room.awake, false);
  assert.equal(room.wick.taken, false);
  assert.equal(trip.wicksThisTrip, 0);
  assert.equal(trip.log.length, before);
});

test("takeWick：灯芯房已入架（无灯芯，按旧物屋处理）时不醒、不计数", () => {
  const trip = startTrip(defaultSave(), 1);
  const room = makeRoom({ type: "relic", wake: null, wick: null });
  enterRoom(trip, room);
  const before = trip.log.length;
  const res = takeWick(trip);
  assert.equal(res.ok, false);
  assert.equal(res.reason, "no_wick");
  assert.equal(room.awake, false);
  assert.equal(trip.wicksThisTrip, 0);
  assert.equal(trip.pack.length, 0);
  assert.equal(trip.log.length, before);
});

test("背篓 4 格最多装两枚灯芯，第三枚拿不下；两枚踏上暗河井台记 m1 与 m3", () => {
  const save = defaultSave();
  const trip = startTrip(save, 1);
  const roomA = makeRoom({ type: "wick", levelIndex: 0, index: 2, wick: { item: item("wick_0"), tx: 1, ty: 1, taken: false } });
  enterRoom(trip, roomA);
  assert.equal(takeWick(trip).ok, true);

  // 下潜到暗河
  trip.phase = "platform";
  descend(trip);
  assert.equal(trip.levelIndex, 1);
  const roomB = makeRoom({ type: "wick", levelIndex: 1, index: 2, wick: { item: item("wick_1"), tx: 1, ty: 1, taken: false } });
  enterRoom(trip, roomB);
  assert.equal(takeWick(trip).ok, true);
  assert.equal(usedSlots(trip.pack), 4);
  assert.equal(trip.wicksThisTrip, 2);

  // 带着两枚灯芯踏上暗河井台：m1 与 m3
  trip.oil = 3;
  trip.phase = "platform";
  const plat = reachPlatform(trip, save);
  assert.deepEqual(plat.memories, ["m1", "m3"]);
  assert.equal(save.memories.m1, true);
  assert.equal(save.memories.m3, true);
  assert.equal(save.memories.m2, false);

  // 继续下到井底：第三枚灯芯放不下
  descend(trip);
  const roomC = makeRoom({ type: "wick", levelIndex: 2, index: 0, wick: { item: item("wick_2"), tx: 1, ty: 1, taken: false } });
  enterRoom(trip, roomC);
  const third = takeWick(trip);
  assert.equal(third.ok, false);
  assert.equal(third.reason, "full");
  assert.equal(roomC.awake, false);
  assert.equal(trip.wicksThisTrip, 2);
});

// ---------- trip.js：危险 ----------

test("hitByRock：灯油 -1、顶件掉在原地可捡回、空包只扣油", () => {
  const trip = startTrip(defaultSave(), 1);
  const room = makeRoom();
  enterRoom(trip, room); // oil 4
  trip.pack = [item("cup_half"), item("oil_pot")];
  trip.selected = 1;

  const res = hitByRock(trip, { tx: 6, ty: 5 });
  assert.equal(res.ok, true);
  assert.equal(res.dropped.id, "oil_pot");
  assert.equal(trip.oil, 3);
  assert.deepEqual(trip.pack.map((i) => i.id), ["cup_half"]);
  assert.equal(trip.selected, 0);
  assert.equal(room.drops.length, 1);
  assert.equal(room.drops[0].item.id, "oil_pot");
  assert.equal(room.drops[0].tx, 6);
  assert.equal(room.drops[0].ty, 5);
  const ev = lastEvent(trip);
  assert.equal(ev.event, "rock_hit");
  assert.equal(ev.detail.dropped.id, "oil_pot");

  // 捡回后压到顶上
  const back = pickUpDrop(trip, 0);
  assert.equal(back.ok, true);
  assert.deepEqual(trip.pack.map((i) => i.id), ["cup_half", "oil_pot"]);
  assert.equal(room.drops.length, 0);

  // 空包被砸：只扣油
  trip.pack = [];
  const empty = hitByRock(trip);
  assert.equal(empty.dropped, null);
  assert.equal(trip.oil, 2);
  assert.equal(room.drops.length, 0);
  assert.equal(lastEvent(trip).detail.dropped, null);

  // 不传坐标时掉在房间出生点
  trip.pack = [item("saucer")];
  hitByRock(trip);
  assert.equal(room.drops.length, 1);
  assert.equal(room.drops[0].tx, room.spawn.tx);
  assert.equal(room.drops[0].ty, room.spawn.ty);

  // 油扣到 0 记 oil_out（随后仍记 rock_hit）
  trip.oil = 1;
  hitByRock(trip);
  assert.equal(trip.oil, 0);
  assert.equal(events(trip, "oil_out").length, 1);
  assert.equal(lastEvent(trip).event, "rock_hit");
});

test("touchedByShadow：顶件进 lostItems、灯匣不动；空包则灯油 -1", () => {
  const trip = startTrip(defaultSave(), 1);
  const room = makeRoom();
  enterRoom(trip, room); // oil 4
  trip.pack = [item("cup_half"), item("oil_pot")];
  trip.box = item("saucer");
  trip.selected = 1;

  const res = touchedByShadow(trip);
  assert.equal(res.ok, true);
  assert.equal(res.taken.id, "oil_pot");
  assert.equal(trip.oil, 4);
  assert.deepEqual(trip.pack.map((i) => i.id), ["cup_half"]);
  assert.deepEqual(trip.lostItems.map((i) => i.id), ["oil_pot"]);
  assert.equal(trip.box.id, "saucer");
  assert.equal(trip.selected, 0);
  const ev = lastEvent(trip);
  assert.equal(ev.event, "shadow_touch");
  assert.equal(ev.detail.taken.id, "oil_pot");
  assert.equal(room.drops.length, 0);

  // 再碰一次：拿走剩下的 cup_half，灯油不变
  const res2 = touchedByShadow(trip);
  assert.equal(res2.taken.id, "cup_half");
  assert.equal(trip.oil, 4);
  assert.equal(trip.pack.length, 0);
  assert.equal(events(trip, "shadow_touch").length, 2);

  // 背篓空时再碰：灯油 -1
  const res3 = touchedByShadow(trip);
  assert.equal(res3.taken, null);
  assert.equal(trip.oil, 3);
  assert.equal(events(trip, "shadow_touch").length, 2);
  assert.equal(trip.box.id, "saucer");

  // 空包且灯油为 1 → 归 0 记 oil_out
  trip.pack = [];
  trip.oil = 1;
  touchedByShadow(trip);
  assert.equal(trip.oil, 0);
  assert.equal(lastEvent(trip).event, "oil_out");
});

// ---------- trip.js：玩家主动操作 ----------

test("useSelected：用选中格油壶 +2 油（不超过上限），不是用具返回 ok:false", () => {
  const trip = startTrip(defaultSave(), 1);
  const room = makeRoom();
  enterRoom(trip, room); // oil 4
  trip.pack = [item("cup_half"), item("oil_pot")];
  trip.selected = 1;
  trip.oil = 2;

  const used = useSelected(trip);
  assert.equal(used.ok, true);
  assert.equal(used.item.id, "oil_pot");
  assert.equal(trip.oil, 4);
  assert.deepEqual(trip.pack.map((i) => i.id), ["cup_half"]);
  assert.equal(trip.selected, 0);
  assert.equal(lastEvent(trip).event, "tool_used");

  // 油壶在 4 格油时使用，封顶在 OIL_MAX
  trip.pack = [item("oil_pot")];
  trip.selected = 0;
  trip.oil = 4;
  useSelected(trip);
  assert.equal(trip.oil, OIL_MAX);

  // 旧物不是用具
  trip.pack = [item("cup_half")];
  trip.selected = 0;
  const before = trip.log.length;
  const bad = useSelected(trip);
  assert.equal(bad.ok, false);
  assert.equal(bad.reason, "not_tool");
  assert.equal(trip.pack.length, 1);
  assert.equal(trip.log.length, before);

  // 空背篓
  trip.pack = [];
  assert.equal(useSelected(trip).ok, false);
});

test("discardSelected：丢掉选中格（可选中段），上面的自然下落、选中回顶", () => {
  const trip = startTrip(defaultSave(), 1);
  const room = makeRoom();
  enterRoom(trip, room);
  trip.pack = [item("cup_half"), item("oil_pot"), item("saucer")];
  trip.selected = 1;

  const res = discardSelected(trip, { tx: 3, ty: 2 });
  assert.equal(res.ok, true);
  assert.equal(res.item.id, "oil_pot");
  assert.deepEqual(trip.pack.map((i) => i.id), ["cup_half", "saucer"]);
  assert.equal(trip.selected, 1);
  assert.equal(room.drops.length, 1);
  assert.equal(room.drops[0].item.id, "oil_pot");
  assert.equal(room.drops[0].tx, 3);
  assert.equal(room.drops[0].ty, 2);
  assert.equal(lastEvent(trip).event, "discard");

  trip.pack = [];
  assert.equal(discardSelected(trip).ok, false);
});

test("boxSwapSelected：放入 / 互换 / 灯芯和大件装不进灯匣", () => {
  const trip = startTrip(defaultSave(), 1);
  const room = makeRoom();
  enterRoom(trip, room);
  trip.pack = [item("cup_half"), item("oil_pot")];
  trip.selected = 0;
  trip.box = null;

  // 空匣：放入
  const put = boxSwapSelected(trip);
  assert.equal(put.ok, true);
  assert.equal(put.put.id, "cup_half");
  assert.equal(put.took, null);
  assert.equal(trip.box.id, "cup_half");
  assert.deepEqual(trip.pack.map((i) => i.id), ["oil_pot"]);
  assert.equal(trip.selected, 0);
  let ev = lastEvent(trip);
  assert.equal(ev.event, "box_swap");
  assert.equal(ev.detail.put.id, "cup_half");
  assert.equal(ev.detail.took, null);

  // 非空匣：互换，匣中件压到背篓顶
  trip.pack = [item("oil_pot"), item("saucer")];
  trip.selected = 1;
  const swap = boxSwapSelected(trip);
  assert.equal(swap.ok, true);
  assert.equal(swap.put.id, "saucer");
  assert.equal(swap.took.id, "cup_half");
  assert.equal(trip.box.id, "saucer");
  assert.deepEqual(trip.pack.map((i) => i.id), ["oil_pot", "cup_half"]);
  assert.equal(trip.selected, 1);
  ev = lastEvent(trip);
  assert.equal(ev.detail.took.id, "cup_half");

  // 灯芯装不进灯匣
  trip.pack = [item("wick_0")];
  trip.selected = 0;
  const wickBefore = trip.log.length;
  const wickRes = boxSwapSelected(trip);
  assert.equal(wickRes.ok, false);
  assert.equal(trip.box.id, "saucer");
  assert.deepEqual(trip.pack.map((i) => i.id), ["wick_0"]);
  assert.equal(trip.log.length, wickBefore);

  // 大件装不进灯匣
  trip.box = null;
  trip.pack = [item("tray_wood")];
  trip.selected = 0;
  assert.equal(boxSwapSelected(trip).ok, false);
  assert.equal(trip.box, null);

  // 空背篓
  trip.pack = [];
  assert.equal(boxSwapSelected(trip).ok, false);
});

// ---------- trip.js：井台、记忆、看前路、下潜 ----------

test("reachPlatform：灯油 +2 封顶、streak +1、记忆判定写入存档", () => {
  const save = defaultSave();
  const trip = startTrip(save, 1);
  enterRoom(trip, makeRoom()); // oil 4
  trip.levelIndex = 1;
  const res = reachPlatform(trip, save);
  assert.equal(trip.oil, OIL_MAX);
  assert.equal(trip.streak, 1);
  assert.equal(trip.phase, "platform");
  assert.equal(trip.scouted, false);
  assert.deepEqual(res.memories, ["m1"]);
  assert.equal(save.memories.m1, true);
  assert.equal(save.memories.m2, false);
  assert.equal(save.memories.m3, false);
  const platEvents = events(trip, "platform");
  assert.equal(platEvents.length, 1);
  assert.deepEqual(platEvents[0].detail, { levelIndex: 1, streak: 1 });
  assert.equal(events(trip, "memory").length, 1);
  assert.deepEqual(events(trip, "memory")[0].detail, { id: "m1" });

  // 井底井台记 m2
  const save2 = defaultSave();
  const trip2 = startTrip(save2, 2);
  trip2.levelIndex = 2;
  trip2.oil = 1;
  const res2 = reachPlatform(trip2, save2);
  assert.equal(trip2.oil, 3);
  assert.deepEqual(res2.memories, ["m2"]);
  assert.equal(save2.memories.m2, true);
  assert.equal(save2.memories.m1, false);

  // 已记下的不重复记
  const res3 = reachPlatform(trip2, save2);
  assert.deepEqual(res3.memories, []);
  assert.equal(events(trip2, "memory").length, 1);
  assert.equal(trip2.streak, 2);
});

test("platformMargin 与 canScout / scout：余量、油壶兜底、被拒时不扣油", () => {
  const trip = startTrip(defaultSave(), 1);
  trip.oil = 4;
  assert.deepEqual(platformMargin(trip, 3), { need: 3, have: 4, margin: 1 });
  assert.deepEqual(platformMargin(trip, 5), { need: 5, have: 4, margin: -1 });
  assert.deepEqual(platformMargin(trip, 0), { need: 0, have: 4, margin: 4 });

  // 4 油走 3 间：够
  assert.equal(canScout(trip, 3), true);
  const ok = scout(trip, 3);
  assert.equal(ok.ok, true);
  assert.equal(ok.rejected, false);
  assert.equal(trip.oil, 3);
  assert.equal(trip.scouted, true);
  const scoutEvents = events(trip, "scout");
  assert.deepEqual(scoutEvents[0].detail, { rejected: false });
  assert.equal(events(trip, "choose").some((e) => e.detail.option === "scout"), true);

  // 3 油走 3 间且没有油壶：不能看，也不扣油
  const trip2 = startTrip(defaultSave(), 2);
  trip2.oil = 3;
  trip2.pack = [item("cup_half")];
  assert.equal(canScout(trip2, 3), false);
  const rejected = scout(trip2, 3);
  assert.equal(rejected.ok, false);
  assert.equal(rejected.rejected, true);
  assert.equal(trip2.oil, 3);
  assert.equal(trip2.scouted, false);
  assert.deepEqual(events(trip2, "scout")[0].detail, { rejected: true });

  // 同样油不够，但背篓里有油壶：可以看
  trip2.pack.push(item("oil_pot"));
  assert.equal(canScout(trip2, 3), true);
  const potScout = scout(trip2, 3);
  assert.equal(potScout.ok, true);
  assert.equal(trip2.oil, 2);
  assert.equal(trip2.scouted, true);

  // 只有油壶也不行时（油不够走完且无油壶）
  const trip3 = startTrip(defaultSave(), 3);
  trip3.oil = 2;
  trip3.pack = [item("cup_half")];
  assert.equal(canScout(trip3, 3), false);
});

test("descend：层号 +1、房间下标归 0、phase 回 room、清 scouted", () => {
  const trip = startTrip(defaultSave(), 1);
  trip.phase = "platform";
  trip.roomIndex = 2;
  trip.scouted = true;
  trip.room = makeRoom();
  const res = descend(trip);
  assert.equal(res.ok, true);
  assert.equal(trip.levelIndex, 1);
  assert.equal(trip.roomIndex, 0);
  assert.equal(trip.phase, "room");
  assert.equal(trip.scouted, false);
  assert.equal(trip.room, null);
  assert.equal(events(trip, "choose")[0].detail.option, "descend");
  assert.deepEqual(lastEvent(trip).detail, { levelIndex: 1 });
});

// ---------- trip.js：结算 ----------

test("returnToHub：背篓旧物入架、灯芯计进度、用具消失；灯匣旧物入架、用具写回", () => {
  const save = defaultSave();
  const trip = startTrip(save, 7);
  trip.pack = [item("cup_half"), item("wick_0"), item("oil_pot")];
  trip.box = item("saucer");
  const res = returnToHub(trip, save);
  assert.equal(trip.phase, "settled");
  assert.equal(res.kind, "return");
  assert.equal(res.reason, null);
  assert.deepEqual(res.shelfAdded, ["cup_half", "saucer"]);
  assert.deepEqual(res.wickDelivered, [0]);
  assert.equal(res.boxKept.id, "saucer");
  assert.deepEqual(res.lost, []);
  assert.equal(save.shelf.cup_half, true);
  assert.equal(save.shelf.saucer, true);
  assert.equal(save.shelf.oil_pot, undefined);
  assert.deepEqual(save.wickDelivered, [true, false, false]);
  assert.equal(save.box, null);
  assert.equal(save.stats.trips, 1);
  assert.equal(save.stats.failures, 0);
  assert.equal(events(trip, "return_hub").length, 1);
  assert.deepEqual(events(trip, "wick_delivered")[0].detail, { levels: [0] });
  assert.deepEqual(events(trip, "shelf_add")[0].detail, { ids: ["cup_half", "saucer"] });
  assert.equal(trip.result, res);

  // 重复结算不重复加统计
  const again = returnToHub(trip, save);
  assert.equal(again, res);
  assert.equal(save.stats.trips, 1);

  // 灯匣里的用具写回 save.box
  const save2 = defaultSave();
  const trip2 = startTrip(save2, 8);
  trip2.pack = [item("cup_half")];
  trip2.box = item("oil_pot");
  const res2 = returnToHub(trip2, save2);
  assert.equal(save2.box.id, "oil_pot");
  assert.equal(res2.boxKept.id, "oil_pot");
  assert.deepEqual(res2.shelfAdded, ["cup_half"]);
  assert.deepEqual(res2.wickDelivered, []);
  assert.equal(save2.shelf.oil_pot, undefined);

  // 暗河灯芯计到第 1 层
  const save3 = defaultSave();
  const trip3 = startTrip(save3, 9);
  trip3.pack = [item("wick_1")];
  const res3 = returnToHub(trip3, save3);
  assert.deepEqual(save3.wickDelivered, [false, true, false]);
  assert.deepEqual(res3.wickDelivered, [1]);
});

test("returnToHub：旧物集齐一组时记 group_done", () => {
  const save = defaultSave();
  save.shelf[ "spool"] = true;
  save.shelf["thimble"] = true;
  save.shelf["scissors"] = true;
  const trip = startTrip(save, 1);
  trip.box = item("sewing_box");
  returnToHub(trip, save);
  assert.equal(save.shelf.sewing_box, true);
  const done = events(trip, "group_done");
  assert.equal(done.length, 1);
  assert.deepEqual(done[0].detail, { group: "sewing" });
  for (const id of SHELF_GROUPS.sewing) assert.equal(save.shelf[id], true);
});

test("failTrip：背篓一律不进存档；灯匣那件带出；统计与失败原因", () => {
  const save = defaultSave();
  const trip = startTrip(save, 5);
  trip.pack = [item("cup_half"), item("wick_0"), item("oil_pot")];
  trip.box = item("saucer");
  const res = failTrip(trip, save, "oil_out");

  assert.equal(trip.phase, "settled");
  assert.equal(res.kind, "fail");
  assert.equal(res.reason, "oil_out");
  assert.deepEqual(res.shelfAdded, ["saucer"]);
  assert.deepEqual(res.wickDelivered, []);
  assert.equal(res.boxKept.id, "saucer");
  assert.deepEqual(res.lost.map((i) => i.id), ["cup_half", "wick_0", "oil_pot"]);
  assert.equal(trip.result, res);

  // 旧物回池：不入架
  assert.equal(save.shelf.cup_half, undefined);
  assert.equal(save.shelf.oil_pot, undefined);
  // 灯芯回原位
  assert.deepEqual(save.wickDelivered, [false, false, false]);
  // 用具消失
  assert.equal(save.box, null);
  // 灯匣旧物入架
  assert.equal(save.shelf.saucer, true);
  assert.equal(save.stats.failures, 1);
  assert.equal(save.stats.lastFailReason, "oil_out");
  assert.equal(save.stats.trips, 0);
  assert.deepEqual(events(trip, "fail")[0].detail, { reason: "oil_out" });
  assert.deepEqual(events(trip, "shelf_add")[0].detail, { ids: ["saucer"] });

  // 重复失败结算不重复计数
  failTrip(trip, save, "water");
  assert.equal(save.stats.failures, 1);
  assert.equal(save.stats.lastFailReason, "oil_out");
});

test("failTrip：灯匣里的用具保留；灯匣旧物凑齐分组；记忆不丢", () => {
  const save = defaultSave();
  save.memories.m1 = true;
  save.shelf["spool"] = true;
  save.shelf["thimble"] = true;
  save.shelf["scissors"] = true;
  const trip = startTrip(save, 6);
  trip.pack = [item("wick_1"), item("cup_half")];
  trip.box = item("oil_pot");
  failTrip(trip, save, "water");
  assert.equal(save.box.id, "oil_pot");
  assert.equal(save.shelf.cup_half, undefined);
  assert.deepEqual(save.wickDelivered, [false, false, false]);
  assert.equal(save.stats.lastFailReason, "water");
  assert.equal(save.memories.m1, true);

  // 灯匣旧物入架并凑齐分组
  const save2 = defaultSave();
  save2.shelf["spool"] = true;
  save2.shelf["thimble"] = true;
  save2.shelf["scissors"] = true;
  const trip2 = startTrip(save2, 7);
  trip2.pack = [item("cup_half")];
  trip2.box = item("sewing_box");
  const res2 = failTrip(trip2, save2, "wind");
  assert.equal(save2.shelf.sewing_box, true);
  assert.equal(save2.shelf.cup_half, undefined);
  assert.deepEqual(res2.shelfAdded, ["sewing_box"]);
  assert.equal(events(trip2, "group_done").length, 1);
  assert.equal(events(trip2, "group_done")[0].detail.group, "sewing");
});

test("跨趟：灯匣里的用具回井保留、下一趟出发还在、失败也保留", () => {
  const save = defaultSave();
  let trip = startTrip(save, 1);
  const room = makeRoom({ pickups: [makePickup(item("oil_pot")), makePickup(item("cup_half"))] });
  enterRoom(trip, room);
  assert.equal(pickUp(trip, 0).ok, true);
  assert.equal(pickUp(trip, 1).ok, true);
  // 背篓顶是 cup_half，选到下面的油壶放进灯匣
  trip.selected = 0;
  const swap = boxSwapSelected(trip);
  assert.equal(swap.ok, true);
  assert.equal(trip.box.id, "oil_pot");
  assert.deepEqual(trip.pack.map((i) => i.id), ["cup_half"]);

  returnToHub(trip, save);
  assert.equal(save.box.id, "oil_pot");
  assert.equal(save.shelf.cup_half, true);

  // 第二趟出发：灯匣里的油壶还在
  trip = startTrip(save, 2);
  assert.equal(trip.box.id, "oil_pot");
  assert.equal(trip.box.kind, "tool");
  enterRoom(trip, makeRoom({ levelIndex: 0, index: 1, type: "rock" }));
  assert.equal(trip.oil, 4);
  // 没动灯匣就失败：用具仍保留在灯匣
  failTrip(trip, save, "water");
  assert.equal(save.box.id, "oil_pot");
  assert.equal(save.stats.trips, 1);
  assert.equal(save.stats.failures, 1);

  // 把灯匣里的油壶取出来带在背篓里再失败：背篓用具消失
  trip = startTrip(save, 3);
  enterRoom(trip, makeRoom());
  trip.selected = 0;
  // 空背篓不能与灯匣互换
  assert.equal(boxSwapSelected(trip).ok, false);
  assert.equal(trip.box.id, "oil_pot");
  // 背篓里有一件小旧物时与灯匣互换，油壶被换到背篓顶
  trip.pack = [item("cup_half")];
  trip.selected = 0;
  const out = boxSwapSelected(trip);
  assert.equal(out.ok, true);
  assert.equal(out.took.id, "oil_pot");
  assert.equal(trip.box.id, "cup_half");
  assert.equal(usedSlots(trip.pack), 1);
  assert.equal(trip.pack[trip.pack.length - 1].id, "oil_pot");
  failTrip(trip, save, "oil_out");
  // 匣里旧物入架，灯匣清空
  assert.equal(save.box, null);
  assert.equal(save.shelf.cup_half, true);
  assert.equal(save.shelf.oil_pot, undefined);
  // 背篓里带出的油壶消失：下一趟灯匣只剩空
  trip = startTrip(save, 4);
  assert.equal(trip.box, null);
});

test("记忆在踏井台时写下，之后失败也不丢", () => {
  const save = defaultSave();
  const trip = startTrip(save, 1);
  trip.levelIndex = 2;
  trip.oil = 5;
  reachPlatform(trip, save);
  assert.equal(save.memories.m2, true);
  failTrip(trip, save, "water");
  assert.equal(save.memories.m2, true);
  const next = startTrip(save, 2);
  assert.equal(next.levelIndex, 0);
  assert.equal(next.oil, OIL_START);
  assert.deepEqual(next.pack, []);
  assert.equal(save.memories.m2, true);
});

test("日志条目 t 为递增数字，事件 key 来自统一表", () => {
  const save = defaultSave();
  const trip = startTrip(save, 1);
  const room = makeRoom({
    pickups: [makePickup(item("oil_pot"))],
    type: "wick",
    wick: { item: item("wick_0"), tx: 1, ty: 1, taken: false }
  });
  enterRoom(trip, room);
  pickUp(trip, 0);
  takeWick(trip);
  touchTest(trip);
  reachPlatform(trip, save);
  returnToHub(trip, save);
  for (let i = 1; i < trip.log.length; i++) {
    assert.equal(trip.log[i].t, i);
    assert.equal(trip.log[i].t > trip.log[i - 1].t, true);
  }
  const allowed = new Set([
    "depart", "enter_room", "room_exit", "pick_up", "tool_found", "box_open", "box_swap",
    "rock_seen", "rock_hit", "shadow_touch", "dark_hint", "wick_taken", "platform", "choose",
    "scout", "descend", "oil_low", "oil_out", "fail", "return_hub", "wick_delivered",
    "memory", "shelf_add", "group_done",
    // 契约事件表未给「使用用具」「主动丢弃」定义 key，见汇报偏离说明
    "tool_used", "discard"
  ]);
  for (const entry of trip.log) assert.equal(allowed.has(entry.event), true, "未知事件 " + entry.event);
});

function touchTest(trip) {
  touchedByShadow(trip);
}

// ---------- save.js ----------

test("defaultSave：全新存档的形状与默认值", () => {
  const save = defaultSave();
  assert.equal(save.version, 1);
  assert.equal(save.spiritName, "阿灯");
  assert.equal(save.spiritMood, "calm");
  assert.deepEqual(save.memories, { m1: false, m2: false, m3: false });
  assert.deepEqual(Object.keys(save.memories).sort(), [...MEMORY_IDS].sort());
  assert.deepEqual(save.shelf, {});
  assert.deepEqual(save.wickDelivered, new Array(LEVEL_COUNT).fill(false));
  assert.equal(save.box, null);
  assert.deepEqual(save.keybinds, {});
  assert.deepEqual(save.settings, { spiritFreq: "normal", tutorial: true, muted: false });
  assert.deepEqual(save.stats, { trips: 0, failures: 0, lastFailReason: null });

  const other = defaultSave();
  other.memories.m1 = true;
  other.shelf.cup_half = true;
  assert.equal(save.memories.m1, false);
  assert.equal(save.shelf.cup_half, undefined);
});

test("serialize / deserialize 往返，坏数据返回 defaultSave", () => {
  const save = defaultSave();
  save.spiritName = "小灯";
  save.spiritMood = "glad";
  save.memories.m1 = true;
  save.memories.m3 = true;
  save.shelf.cup_half = true;
  save.shelf.tray_wood = true;
  save.wickDelivered = [true, false, true];
  save.box = item("oil_pot");
  save.keybinds.jump = "KeyW";
  save.settings = { spiritFreq: "chatty", tutorial: false, muted: true };
  save.stats = { trips: 4, failures: 2, lastFailReason: "water" };

  const text = serialize(save);
  assert.equal(typeof text, "string");
  assert.deepEqual(deserialize(text), save);

  for (const bad of ["", "not json", "null", "[]", "123", '"str"', '{"version":2}', '{"version":1,"wickDelivered":"x"}']) {
    const out = deserialize(bad);
    assert.equal(out.version, 1);
    assert.equal(out.spiritName, "阿灯");
  }
  // version 不对直接回默认
  assert.deepEqual(deserialize('{"version":2,"spiritName":"旧"}'), defaultSave());
  // 未知物品 id 的灯匣被丢弃
  const unknownBox = deserialize('{"version":1,"box":{"id":"no_such_item"}}');
  assert.equal(unknownBox.box, null);
});

test("createStore：注入内存 adapter 的 load / save 往返与坏数据兜底", () => {
  const map = new Map();
  const adapter = {
    getItem: (key) => (map.has(key) ? map.get(key) : null),
    setItem: (key, value) => { map.set(key, value); }
  };
  const store = createStore(adapter);

  // 没有存档时返回全新存档
  assert.deepEqual(store.load(), defaultSave());

  const save = defaultSave();
  save.shelf.cup_half = true;
  save.stats.trips = 2;
  save.box = item("oil_pot");
  store.save(save);
  assert.equal(map.size, 1);
  const loaded = store.load();
  assert.equal(loaded.shelf.cup_half, true);
  assert.equal(loaded.stats.trips, 2);
  assert.equal(loaded.box.id, "oil_pot");

  // 存储里的文本损坏时返回全新存档
  const key = [...map.keys()][0];
  map.set(key, "{broken");
  assert.deepEqual(store.load(), defaultSave());

  // 读取抛错时也返回全新存档
  const broken = createStore({
    getItem: () => { throw new Error("denied"); },
    setItem: () => {}
  });
  assert.deepEqual(broken.load(), defaultSave());

  // 非法 adapter 直接报错
  assert.throws(() => createStore({}));
  assert.throws(() => createStore(null));
});
