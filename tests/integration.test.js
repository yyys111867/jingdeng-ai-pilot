// 跨模块集成测试：由主持编写，不属于任何一组。
// 它只按 docs/开发契约-v1.md 的约定调用三组模块，用来验证「拼起来真的能跑通一趟」。
// 规则层三组各自的单元测试在 core.test.js / world.test.js / spirit.test.js。

import test from "node:test";
import assert from "node:assert/strict";

import { OIL_MAX, PACK_SLOTS } from "../src/core/constants.js";
import { makeItem, fitsInBox } from "../src/core/items.js";
import { planTrip } from "../src/core/levels.js";
import {
  startTrip, enterRoom, pickUp, takeWick, hitByRock, touchedByShadow,
  useSelected, discardSelected, boxSwapSelected, reachPlatform,
  platformMargin, canScout, scout, descend, returnToHub, failTrip
} from "../src/core/trip.js";
import { platformView, scoutFacts, nextMemory, scoutPreview } from "../src/core/platform.js";
import { TUTORIAL_STEPS } from "../src/core/tutorial.js";
import { LINES, EVENT_KEYS } from "../src/core/spirit.js";
import { defaultSave } from "../src/core/save.js";

/** 进入某层的全部房间（按顺序），返回该层井台前的状态。 */
function runLevel(trip, plan, levelIndex, hooks = {}) {
  const level = plan.levels[levelIndex];
  for (let i = 0; i < level.rooms.length; i++) {
    const room = level.rooms[i];
    enterRoom(trip, room);
    if (hooks.onRoom) hooks.onRoom(room, i, trip);
  }
  return level;
}

test("切片布局：浅井 旧物屋→落石廊→灯芯房(醒水)，暗河 旧物屋→水屋→灯芯房，井底 1 间", () => {
  const save = defaultSave();
  const plan = planTrip(save, 20261216, {});
  assert.equal(plan.levels.length, 3);

  const [shallow, dark, bottom] = plan.levels;
  assert.deepEqual(shallow.rooms.map((r) => r.type), ["relic", "rock", "wick"]);
  assert.equal(shallow.rooms[2].wake, "water");
  assert.ok(shallow.rooms[2].wick, "浅井灯芯房必须有灯芯");
  assert.equal(shallow.hasWick, true);

  assert.deepEqual(dark.rooms.map((r) => r.type), ["relic", "water", "wick"]);
  assert.ok(["water", "rock"].includes(dark.rooms[2].wake));
  assert.equal(dark.hasWick, true);

  assert.equal(bottom.rooms.length, 1);
  assert.equal(bottom.rooms[0].type, "relic");
  assert.equal(bottom.hasWick, false);
});

test("同一种子可重放：两次 planTrip 结果一致", () => {
  const save = defaultSave();
  const a = planTrip(save, 777, {});
  const b = planTrip(save, 777, {});
  assert.deepEqual(
    a.levels.map((l) => l.rooms.map((r) => [r.layoutId, r.type, r.wake, r.pickups.map((p) => p.item.id)])),
    b.levels.map((l) => l.rooms.map((r) => [r.layoutId, r.type, r.wake, r.pickups.map((p) => p.item.id)]))
  );
});

test("一趟带回两枚灯芯：灯油账、背篓 4 格、记忆一/二/三、井底拿不下第三件", () => {
  const save = defaultSave();
  const plan = planTrip(save, 42, {});
  const trip = startTrip(save, 42);
  assert.equal(trip.oil, OIL_MAX);

  // 浅井：只拿灯芯，背篓 2/4
  runLevel(trip, plan, 0, {
    onRoom: (room, i, t) => {
      if (room.type === "wick") takeWick(t);
    }
  });
  assert.equal(trip.oil, 2, "5 - 3 间房 = 2");
  assert.equal(trip.wicksThisTrip, 1);
  assert.equal(trip.pack.reduce((n, it) => n + it.size, 0), 2);

  reachPlatform(trip, save);
  assert.equal(trip.oil, 4, "井台 +2");
  assert.equal(trip.phase, "platform");
  assert.equal(save.memories.m1, false, "还没到暗河井台");

  const m1 = platformMargin(trip, plan.levels[1].rooms.length);
  assert.deepEqual(m1, { need: 3, have: 4, margin: 1 });
  assert.equal(canScout(trip, 3), true, "余 1，看前路后余 0 仍够走完");

  // 暗河：第二枚灯芯，背篓 4/4
  descend(trip);
  runLevel(trip, plan, 1, {
    onRoom: (room, i, t) => {
      if (room.type === "wick") takeWick(t);
    }
  });
  assert.equal(trip.wicksThisTrip, 2);
  assert.equal(trip.pack.reduce((n, it) => n + it.size, 0), PACK_SLOTS, "两枚灯芯占满 4 格");

  reachPlatform(trip, save);
  assert.equal(save.memories.m1, true, "暗河井台 = 记忆一");
  assert.equal(save.memories.m3, true, "同一趟带着两枚灯芯踏上井台 = 记忆三");
  assert.equal(save.memories.m2, false);

  // 井底占位：背篓已满，木托盘（大件 2 格）拿不下
  descend(trip);
  runLevel(trip, plan, 2, {
    onRoom: (room, i, t) => {
      const big = room.pickups.findIndex((p) => p.item.size === 2 && p.item.kind === "relic");
      if (big >= 0) {
        const before = t.pack.length;
        const r = pickUp(t, big);
        if (r && r.ok === false) assert.equal(t.pack.length, before, "放不下就不能拿");
      }
    }
  });
  reachPlatform(trip, save);
  assert.equal(save.memories.m2, true, "井底井台 = 记忆二");

  returnToHub(trip, save);
  assert.equal(trip.phase, "settled");
  assert.equal(save.wickDelivered[0], true);
  assert.equal(save.wickDelivered[1], true);
  assert.equal(save.wickDelivered[2], false);
  assert.equal(save.stats.trips, 1);
});

test("失败一趟：旧物回池、灯芯回原位、用具消失，灯匣里的用具跨趟保留", () => {
  const save = defaultSave();
  const plan = planTrip(save, 99, {});
  const trip = startTrip(save, 99);

  // 浅井旧物屋：捡一件旧物 + 油壶；油壶放进灯匣
  const relicRoom = plan.levels[0].rooms[0];
  enterRoom(trip, relicRoom);
  const relicIdx = relicRoom.pickups.findIndex((p) => p.item.kind === "relic");
  const toolIdx = relicRoom.pickups.findIndex((p) => p.item.kind === "tool");
  if (relicIdx >= 0) assert.notEqual(pickUp(trip, relicIdx).ok, false);
  if (toolIdx >= 0) assert.notEqual(pickUp(trip, toolIdx).ok, false);
  if (toolIdx >= 0) {
    // 选中油壶那格放进灯匣
    const idx = trip.pack.findIndex((it) => it.id === "oil_pot");
    trip.selected = idx;
    boxSwapSelected(trip);
    assert.equal(trip.box && trip.box.id, "oil_pot");
  }

  runLevel(trip, plan, 0, {
    onRoom: (room, i, t) => {
      if (room.type === "wick") takeWick(t);
    }
  });

  failTrip(trip, save, "oil_out");
  assert.equal(trip.phase, "settled");
  assert.equal(save.wickDelivered[0], false, "灯芯回原位");
  assert.equal(Object.keys(save.shelf).length, 0, "背篓里的旧物回池，不入架");
  assert.equal(save.stats.failures, 1);
  assert.equal(save.stats.lastFailReason, "oil_out");
  assert.equal(save.box && save.box.id, "oil_pot", "灯匣里的用具带出来");

  // 下一趟：灯匣里那只油壶还在
  const trip2 = startTrip(save, 100);
  assert.equal(trip2.box && trip2.box.id, "oil_pot");
  assert.equal(trip2.oil, OIL_MAX);
  assert.equal(trip2.pack.length, 0);
});

test("井台界面数据：余量、前路事实、记忆提示与三选一", () => {
  const save = defaultSave();
  const plan = planTrip(save, 5, {});
  const trip = startTrip(save, 5);
  runLevel(trip, plan, 0, {
    onRoom: (room, i, t) => {
      if (room.type === "wick") takeWick(t);
    }
  });
  reachPlatform(trip, save);

  const next = plan.levels[1];
  const view = platformView(trip, save, next);
  assert.equal(view.need, 3);
  assert.equal(view.have, trip.oil);
  assert.equal(view.margin, view.have - 3);
  assert.equal(view.lines.length, 3);
  assert.deepEqual(view.options.map((o) => o.id), ["return", "descend", "scout"]);
  assert.equal(view.scoutFacts, null, "没买之前不给前路");
  assert.equal(view.memoryIcons.length, 3);

  const preview = scoutPreview(trip, next);
  assert.equal(preview.oilAfter, trip.oil - 1);
  assert.equal(preview.need, 3);

  scout(trip, next.rooms.length);
  const after = platformView(trip, save, next);
  assert.ok(after.scoutFacts, "买了就给前路事实");
  assert.equal(after.scoutFacts.rooms.length, next.rooms.length);
  assert.equal(typeof after.scoutFacts.rooms[0].hasTool, "boolean");
  assert.equal(typeof after.scoutFacts.rooms[0].relicCount, "number");

  // 井底井台：没有下一层
  const bottomView = platformView(trip, save, null);
  assert.equal(bottomView.need, 0);
  assert.deepEqual(bottomView.options.map((o) => o.id), ["return"]);
  assert.equal(bottomView.scoutFacts, null);
});

test("轻危险：落石掉顶件、井影拿顶件、灯匣不受影响", () => {
  const save = defaultSave();
  const plan = planTrip(save, 11, {});
  const trip = startTrip(save, 11);
  const room = plan.levels[0].rooms[0];
  enterRoom(trip, room);
  const relicIdx = room.pickups.findIndex((p) => p.item.kind === "relic");
  if (relicIdx >= 0) pickUp(trip, relicIdx);

  const oilBefore = trip.oil;
  const topBefore = trip.pack[trip.pack.length - 1] || null;
  const packLenBefore = trip.pack.length;
  hitByRock(trip);
  assert.equal(trip.oil, oilBefore - 1, "被砸灯油 -1");
  if (topBefore) {
    assert.equal(trip.pack.length, packLenBefore - 1, "顶件掉了");
    assert.ok(room.drops.some((d) => d.item === topBefore), "掉在原地");
  }

  // 井影：空背篓时改为灯油 -1
  const oil2 = trip.oil;
  touchedByShadow(trip);
  assert.equal(trip.oil, oil2 - 1, "背篓空时井影改为灯油 -1");
});

test("灯芯与大件装不进灯匣", () => {
  assert.equal(fitsInBox(makeItem("wick_0")), false);
  assert.equal(fitsInBox(makeItem("tray_wood")), false);
  assert.equal(fitsInBox(makeItem("cup_half")), true);
  assert.equal(fitsInBox(makeItem("oil_pot")), true);
});

test("灯灵台词表与 12 条引导齐全", () => {
  for (const key of EVENT_KEYS) {
    assert.ok(LINES[key] && LINES[key].length > 0, "缺台词：" + key);
  }
  assert.equal(TUTORIAL_STEPS.length, 12);
});

test("用具与丢弃：油壶 +2 油，丢弃后顶件下移", () => {
  const save = defaultSave();
  const plan = planTrip(save, 13, {});
  const trip = startTrip(save, 13);
  const room = plan.levels[0].rooms[0];
  enterRoom(trip, room);
  const toolIdx = room.pickups.findIndex((p) => p.item.kind === "tool");
  if (toolIdx >= 0) {
    pickUp(trip, toolIdx);
    const idx = trip.pack.findIndex((it) => it.id === "oil_pot");
    trip.selected = idx;
    const oil = trip.oil;
    const r = useSelected(trip);
    assert.notEqual(r && r.ok, false);
    assert.equal(trip.oil, Math.min(OIL_MAX, oil + 2));
    assert.equal(trip.pack.some((it) => it.id === "oil_pot"), false, "用完即消失");
  }
  const relicIdx = room.pickups.findIndex((p) => p.item.kind === "relic" && !p.taken);
  if (relicIdx >= 0) {
    pickUp(trip, relicIdx);
    const n = trip.pack.length;
    trip.selected = trip.pack.length - 1;
    discardSelected(trip);
    assert.equal(trip.pack.length, n - 1);
  }
});
