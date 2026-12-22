// B 组世界层测试：布局可达性、灯芯必经、房间构建、层级编排、三套房间系统。
import test from "node:test";
import assert from "node:assert/strict";

import {
  TILE, PLAYER_W, PLAYER_H, ROCK_PERIOD, ROCK_TELEGRAPH, ROCK_LANES_MIN, ROCK_LANES_MAX,
  WATER_CLOSE, WICK_WAKE_CLOSE_RATIO, RELICS_PER_LEVEL_MAX, TOOL_SPAWN_CHANCE, LEVEL_COUNT
} from "../src/core/constants.js";
import { SLICE_RELICS_BY_LEVEL, SLICE_WICK_BY_LEVEL } from "../src/core/items.js";
import { makeRng } from "../src/core/rng.js";
import { defaultSave } from "../src/core/save.js";
import {
  LAYOUTS, buildRoom, updateRoom, rockAt, hazardAt, isPickupVisible
} from "../src/core/rooms.js";
import { LEVELS, planLevel, planTrip, roomCount } from "../src/core/levels.js";

// —— 可达性搜索（简化的平台跳跃可达模型）——
// 可进入格：不是 # 也不是 =；= 是可站立/可从下方穿过的单向平台；H 是可攀爬梯子。
// 站立支撑：下方是 # / = / H。可从支撑格（或梯子上）向上跳最多 3 格，
// 途中允许穿过 =，不能穿过 # 或被当作墙的 W；梯子可上下爬。
function reachableSet(layout, opts = {}) {
  const blockW = opts.blockW === true;
  const w = layout.w;
  const h = layout.h;
  const rows = layout.tiles;
  const tile = (x, y) => {
    if (x < 0 || y < 0 || x >= w || y >= h) return "#";
    const ch = rows[y][x];
    if (blockW && ch === "W") return "#";
    return ch;
  };
  const isAir = (x, y) => {
    const c = tile(x, y);
    return c !== "#" && c !== "=";
  };
  const isSupport = (x, y) => {
    const c = tile(x, y);
    return c === "#" || c === "=" || c === "H";
  };
  let start = null;
  for (let y = 0; y < h && !start; y++) {
    for (let x = 0; x < w; x++) {
      if (rows[y][x] === "P") { start = { x, y }; break; }
    }
  }
  assert.ok(start, "布局缺少 P");
  const key = (x, y) => y * w + x;
  const seen = new Set([key(start.x, start.y)]);
  const queue = [start];
  const push = (x, y) => {
    if (x < 0 || y < 0 || x >= w || y >= h) return;
    if (!isAir(x, y)) return;
    const k = key(x, y);
    if (!seen.has(k)) { seen.add(k); queue.push({ x, y }); }
  };
  while (queue.length > 0) {
    const { x, y } = queue.shift();
    // 左右走
    push(x - 1, y);
    push(x + 1, y);
    // 下落 / 沿梯下
    push(x, y + 1);
    // 爬梯向上
    if (tile(x, y) === "H") {
      if (isAir(x, y - 1)) push(x, y - 1);
    } else if (tile(x, y - 1) === "H") {
      push(x, y - 1);
    }
    // 跳跃（站立或梯子上，最多上升 3 格）
    const supported = isSupport(x, y + 1) || tile(x, y) === "H";
    if (supported) {
      for (let k = 1; k <= 3; k++) {
        const ty = y - k;
        if (ty < 0) break;
        const c = tile(x, ty);
        if (c === "#") break;     // 实心挡住
        if (c === "=") continue;  // 单向平台：从下方穿过
        push(x, ty);
      }
    }
  }
  return { seen, key, start };
}

function hasChar(layout, ch) {
  const out = [];
  for (let y = 0; y < layout.h; y++) {
    for (let x = 0; x < layout.w; x++) {
      if (layout.tiles[y][x] === ch) out.push({ tx: x, ty: y });
    }
  }
  return out;
}

function layoutById(id) {
  return LAYOUTS.find((l) => l.id === id);
}

/** 去掉不可枚举内部状态后的可比较投影。 */
function planProjection(plan) {
  return {
    levelIndex: plan.levelIndex,
    hasWick: plan.hasWick,
    rooms: plan.rooms.map((r) => ({
      layoutId: r.layoutId, type: r.type, wake: r.wake, index: r.index,
      w: r.w, h: r.h, spawn: r.spawn, exit: r.exit,
      pickups: r.pickups.map((p) => ({ id: p.item.id, tx: p.tx, ty: p.ty, hidden: p.hidden, taken: p.taken })),
      wick: r.wick ? { id: r.wick.item.id, tx: r.wick.tx, ty: r.wick.ty, taken: r.wick.taken } : null,
      rockLanes: r.rockLanes,
      water: r.water,
      awake: r.awake
    }))
  };
}

// ———————————————————————————————————————————————
// 1. 布局结构
// ———————————————————————————————————————————————

test("布局清单：旧物屋×2 + 落石廊×1 + 水屋×1 + 灯芯房×2 + 井底占位×1", () => {
  assert.equal(LAYOUTS.length, 7);
  const kinds = LAYOUTS.map((l) => l.kind);
  assert.equal(kinds.filter((k) => k === "relic").length, 3); // 两张旧物屋 + 井底占位
  assert.equal(kinds.filter((k) => k === "rock").length, 1);
  assert.equal(kinds.filter((k) => k === "water").length, 1);
  assert.equal(kinds.filter((k) => k === "wick").length, 2);
  for (const id of ["relic_a", "relic_b", "relic_bottom", "rock_a", "water_a", "wick_a", "wick_b"]) {
    assert.ok(layoutById(id), "缺少布局 " + id);
  }
});

test("布局尺寸与封闭边界：普通房 28–40×16–22，灯芯房 24–30×12–14", () => {
  for (const l of LAYOUTS) {
    assert.equal(l.tiles.length, l.h, l.id + " 行数与 h 不一致");
    for (let y = 0; y < l.h; y++) {
      assert.equal(l.tiles[y].length, l.w, l.id + " 第 " + y + " 行宽度与 w 不一致");
    }
    // 四周必须是封闭岩壁
    for (let x = 0; x < l.w; x++) {
      assert.equal(l.tiles[0][x], "#", l.id + " 顶边未封闭 x=" + x);
      assert.equal(l.tiles[l.h - 1][x], "#", l.id + " 底边未封闭 x=" + x);
    }
    for (let y = 0; y < l.h; y++) {
      assert.equal(l.tiles[y][0], "#", l.id + " 左边未封闭 y=" + y);
      assert.equal(l.tiles[y][l.w - 1], "#", l.id + " 右边未封闭 y=" + y);
    }
    if (l.kind === "wick") {
      assert.ok(l.w >= 24 && l.w <= 30, l.id + " 宽度");
      assert.ok(l.h >= 12 && l.h <= 14, l.id + " 高度");
    } else {
      assert.ok(l.w >= 28 && l.w <= 40, l.id + " 宽度");
      assert.ok(l.h >= 16 && l.h <= 22, l.id + " 高度");
    }
    assert.equal(hasChar(l, "P").length, 1, l.id + " 应恰有一个 P");
    assert.equal(hasChar(l, "E").length, 1, l.id + " 应恰有一个 E");
    assert.ok(hasChar(l, "o").length >= 1, l.id + " 至少一个物品位");
    assert.equal(hasChar(l, "D").length, 1, l.id + " 恰有一个暗处物品位");
    if (l.kind === "wick") {
      assert.equal(hasChar(l, "W").length, 1, l.id + " 恰有一个 W");
      assert.equal(hasChar(l, "T").length, 1, l.id + " 恰有一个用具位（灯芯房当层不刷；已入架层按旧物屋处理时用）");
      assert.ok(hasChar(l, "R").length >= ROCK_LANES_MIN, l.id + " 应有足够落石落点");
    } else {
      assert.equal(hasChar(l, "W").length, 0, l.id + " 不应有 W");
      assert.equal(hasChar(l, "T").length, 1, l.id + " 恰有一个用具位");
    }
    if (l.kind === "rock") {
      assert.ok(hasChar(l, "R").length >= ROCK_LANES_MIN, l.id + " 应有足够落石落点");
    }
  }
});

test("每个布局：P 可达 E，且所有物品位 / 暗处位 / 用具位 / 灯芯都在可达处", () => {
  for (const l of LAYOUTS) {
    const { seen, key } = reachableSet(l);
    const exit = hasChar(l, "E")[0];
    assert.ok(seen.has(key(exit.tx, exit.ty)), l.id + " 的 E 从 P 不可达");
    for (const ch of ["o", "D", "T", "W"]) {
      for (const p of hasChar(l, ch)) {
        assert.ok(seen.has(key(p.tx, p.ty)), l.id + " 的 " + ch + "(" + p.tx + "," + p.ty + ") 不可达");
      }
    }
  }
});

test("灯芯必经（18.3）：灯芯房把 W 当墙后 P 不可达 E", () => {
  for (const l of LAYOUTS.filter((x) => x.kind === "wick")) {
    const exit = hasChar(l, "E")[0];
    const open = reachableSet(l);
    assert.ok(open.seen.has(open.key(exit.tx, exit.ty)), l.id + " 不挡 W 时 E 应可达");
    const blocked = reachableSet(l, { blockW: true });
    assert.equal(blocked.seen.has(blocked.key(exit.tx, exit.ty)), false, l.id + " 把 W 当墙后 E 仍可达，不是必经");
  }
});

// ———————————————————————————————————————————————
// 2. buildRoom 与 RoomInstance 形状
// ———————————————————————————————————————————————

const ROOM_KEYS = [
  "awake", "drops", "elapsed", "exit", "h", "index", "layoutId", "levelIndex",
  "pickups", "rockLanes", "spawn", "tiles", "type", "w", "water", "wake", "wick"
].sort();

test("buildRoom 返回契约第 1 节的 RoomInstance（字段名一字不差）", () => {
  const room = buildRoom({ layoutId: "relic_a", type: "relic", wake: null, index: 0 },
    { levelIndex: 0, rng: makeRng(3), save: defaultSave() });
  assert.deepEqual(Object.keys(room).sort(), ROOM_KEYS);
  assert.equal(room.type, "relic");
  assert.equal(room.wake, null);
  assert.equal(room.levelIndex, 0);
  assert.equal(room.index, 0);
  assert.equal(room.layoutId, "relic_a");
  assert.equal(room.w, 32);
  assert.equal(room.h, 18);
  assert.ok(Array.isArray(room.tiles) && room.tiles.length === room.h);
  assert.deepEqual(room.spawn, { tx: 2, ty: 16 });
  assert.deepEqual(room.exit, { tx: 29, ty: 16 });
  assert.ok(Array.isArray(room.pickups));
  assert.equal(room.wick, null);
  assert.deepEqual(room.drops, []);
  assert.deepEqual(room.rockLanes, []);
  assert.equal(room.water, null);
  assert.equal(room.awake, true);
  assert.equal(room.elapsed, 0);
  for (const p of room.pickups) {
    assert.equal(typeof p.item.id, "string");
    assert.equal(typeof p.item.name, "string");
    assert.equal(typeof p.item.size, "number");
    assert.equal(p.taken, false);
    assert.equal(typeof p.hidden, "boolean");
  }
});

test("buildRoom 未知布局抛出明确错误", () => {
  assert.throws(() => buildRoom({ layoutId: "nope" }, {}), /未知布局/);
});

test("旧物屋（relic）：无危险、无灯芯，pickups 只含旧物与油壶", () => {
  const room = buildRoom({ layoutId: "relic_b", type: "relic", wake: null, index: 0 },
    { levelIndex: 1, rng: makeRng(5), save: defaultSave() });
  assert.equal(room.wake, null);
  assert.equal(room.wick, null);
  assert.deepEqual(room.rockLanes, []);
  assert.equal(room.water, null);
  assert.ok(room.pickups.some((p) => p.item.kind === "relic" && p.item.id === "spool"));
  for (const p of room.pickups) {
    assert.ok(p.item.kind === "relic" || p.item.kind === "tool");
    assert.equal(p.item.kind === "tool" ? p.item.id : "oil_pot", "oil_pot");
  }
});

test("灯芯房：wick 单独放在 wick 字段且位于 W 格；醒水配 water，醒落石配 rockLanes", () => {
  const waterRoom = buildRoom({ layoutId: "wick_a", type: "wick", wake: "water", index: 2 },
    { levelIndex: 0, rng: makeRng(7), save: defaultSave() });
  const wPos = hasChar(layoutById("wick_a"), "W")[0];
  assert.equal(waterRoom.type, "wick");
  assert.equal(waterRoom.wake, "water");
  assert.equal(waterRoom.awake, false);
  assert.ok(waterRoom.wick);
  assert.equal(waterRoom.wick.item.id, SLICE_WICK_BY_LEVEL[0]);
  assert.equal(waterRoom.wick.item.kind, "wick");
  assert.equal(waterRoom.wick.item.size, 2);
  assert.deepEqual({ tx: waterRoom.wick.tx, ty: waterRoom.wick.ty }, wPos);
  assert.equal(waterRoom.wick.taken, false);
  assert.deepEqual(waterRoom.rockLanes, []);
  assert.ok(waterRoom.water);
  assert.equal(waterRoom.water.duration, WATER_CLOSE[0] * WICK_WAKE_CLOSE_RATIO);
  assert.equal(waterRoom.water.startRow, waterRoom.h - 1);
  assert.equal(waterRoom.water.endRow, 1);
  assert.equal(waterRoom.water.level, waterRoom.water.startRow);
  // 灯芯房不刷用具
  assert.equal(waterRoom.pickups.some((p) => p.item.kind === "tool"), false);
  // 灯芯不放 pickups
  assert.equal(waterRoom.pickups.some((p) => p.item.kind === "wick"), false);

  const rockRoom = buildRoom({ layoutId: "wick_b", type: "wick", wake: "rock", index: 2 },
    { levelIndex: 1, rng: makeRng(8), save: defaultSave() });
  assert.equal(rockRoom.water, null);
  assert.ok(rockRoom.rockLanes.length >= ROCK_LANES_MIN && rockRoom.rockLanes.length <= ROCK_LANES_MAX);
  assert.equal(rockRoom.wick.item.id, SLICE_WICK_BY_LEVEL[1]);
  assert.equal(rockRoom.pickups.some((p) => p.item.kind === "tool"), false);
});

// ———————————————————————————————————————————————
// 3. levels.js 编排
// ———————————————————————————————————————————————

test("LEVELS 三层与 roomCount：浅井/暗河 3 间，井底占位 1 间", () => {
  assert.equal(LEVELS.length, LEVEL_COUNT);
  assert.deepEqual(LEVELS.map((l) => l.id), ["shallow", "dark", "bottom"]);
  assert.deepEqual(LEVELS.map((l) => l.name), ["浅井", "暗河", "井底"]);
  assert.deepEqual(LEVELS[0].pool, ["relic", "rock"]);
  assert.deepEqual(LEVELS[0].wake, ["rock", "water"]);
  assert.deepEqual(LEVELS[1].pool, ["relic", "water"]);
  assert.deepEqual(LEVELS[1].wake, ["water", "rock"]);
  assert.deepEqual(LEVELS[2].pool, ["relic"]);
  assert.deepEqual(LEVELS[2].wake, []);
  assert.deepEqual(LEVELS.map((l) => l.speed), [1.0, 1.25, 1.5]);
  assert.equal(roomCount(0), 3);
  assert.equal(roomCount(1), 3);
  assert.equal(roomCount(2), 1);
  assert.equal(roomCount(9), 0);
});

test("planTrip 切片固定顺序与布局：浅井 旧物屋→落石廊→灯芯房(醒水)，暗河 旧物屋→水屋→灯芯房，井底 1 间旧物屋", () => {
  const save = defaultSave();
  for (const seed of [1, 42, 20261216]) {
    const plan = planTrip(save, seed, {});
    assert.equal(plan.seed, seed);
    assert.equal(plan.levels.length, 3);
    const [shallow, dark, bottom] = plan.levels;
    assert.equal(shallow.levelIndex, 0);
    assert.deepEqual(shallow.rooms.map((r) => r.type), ["relic", "rock", "wick"]);
    assert.deepEqual(shallow.rooms.map((r) => r.layoutId), ["relic_a", "rock_a", "wick_a"]);
    assert.equal(shallow.rooms[2].wake, "water");
    assert.equal(shallow.rooms[2].wick.item.id, "wick_0");
    assert.equal(shallow.hasWick, true);
    assert.equal(shallow.rooms[1].rockLanes.length >= ROCK_LANES_MIN && shallow.rooms[1].rockLanes.length <= ROCK_LANES_MAX, true);
    assert.equal(shallow.rooms[1].water, null);

    assert.equal(dark.levelIndex, 1);
    assert.deepEqual(dark.rooms.map((r) => r.type), ["relic", "water", "wick"]);
    assert.deepEqual(dark.rooms.map((r) => r.layoutId), ["relic_b", "water_a", "wick_b"]);
    assert.ok(["water", "rock"].includes(dark.rooms[2].wake));
    assert.equal(dark.rooms[2].wick.item.id, "wick_1");
    assert.equal(dark.hasWick, true);
    assert.ok(dark.rooms[1].water);
    assert.equal(dark.rooms[1].water.duration, WATER_CLOSE[1]);
    assert.equal(dark.rooms[1].awake, true);

    assert.equal(bottom.levelIndex, 2);
    assert.equal(bottom.rooms.length, 1);
    assert.equal(bottom.rooms[0].type, "relic");
    assert.equal(bottom.rooms[0].layoutId, "relic_bottom");
    assert.equal(bottom.hasWick, false);
    assert.equal(bottom.rooms[0].wick, null);
  }
});

test("暗河灯芯房醒法随种子在 water / rock 之间变化", () => {
  const save = defaultSave();
  const seen = new Set();
  for (let seed = 1; seed <= 60; seed++) {
    const plan = planTrip(save, seed, {});
    const wake = plan.levels[1].rooms[2].wake;
    seen.add(wake);
    const room = plan.levels[1].rooms[2];
    if (wake === "water") {
      assert.ok(room.water);
      assert.deepEqual(room.rockLanes, []);
      assert.equal(room.water.duration, WATER_CLOSE[1] * WICK_WAKE_CLOSE_RATIO);
    } else {
      assert.ok(room.rockLanes.length >= ROCK_LANES_MIN);
      assert.equal(room.water, null);
    }
  }
  assert.deepEqual(Array.from(seen).sort(), ["rock", "water"]);
});

test("同一种子两次 planTrip 结果一致（可重放）", () => {
  for (const seed of [1, 777, 20261216]) {
    const save = defaultSave();
    const a = planTrip(save, seed, {});
    const b = planTrip(save, seed, {});
    assert.deepEqual(a.levels.map(planProjection), b.levels.map(planProjection));
  }
  // planLevel 单独用同种子同随机流也一致
  const save = defaultSave();
  const a = planLevel(save, makeRng(99), 1, {});
  const b = planLevel(save, makeRng(99), 1, {});
  assert.deepEqual(planProjection(a), planProjection(b));
});

test("已入架旧物不再刷：save.shelf 判断生效", () => {
  const save = defaultSave();
  save.shelf = { cup_half: true };
  for (let seed = 1; seed <= 20; seed++) {
    const plan = planTrip(save, seed, {});
    const ids = plan.levels[0].rooms.flatMap((r) => r.pickups.map((p) => p.item.id));
    assert.equal(ids.includes("cup_half"), false, "已入架的 cup_half 不应再出现");
    assert.equal(ids.filter((id) => id === "saucer").length, 1, "未入架的 saucer 仍应出现 1 件");
  }
  const full = defaultSave();
  full.shelf = { cup_half: true, saucer: true, spool: true, tray_wood: true };
  const plan = planTrip(full, 7, {});
  for (const level of plan.levels) {
    for (const room of level.rooms) {
      assert.equal(room.pickups.some((p) => p.item.kind === "relic"), false, "全部入架后不应刷旧物");
    }
  }
});

test("已带回灯芯的层：不刷灯芯、hasWick=false，灯芯房按普通旧物屋处理", () => {
  const save = defaultSave();
  save.wickDelivered = [true, true, false];
  for (let seed = 1; seed <= 25; seed++) {
    const plan = planTrip(save, seed, {});
    const [shallow, dark, bottom] = plan.levels;
    assert.equal(shallow.hasWick, false);
    assert.equal(dark.hasWick, false);
    for (const level of [shallow, dark]) {
      const last = level.rooms[2];
      assert.equal(last.type, "relic");
      assert.equal(last.wake, null);
      assert.equal(last.wick, null);
      assert.deepEqual(last.rockLanes, []);
      assert.equal(last.water, null);
      assert.equal(last.awake, true);
      assert.equal(last.pickups.some((p) => p.item.kind === "wick"), false);
      assert.ok(last.pickups.filter((p) => p.item.kind === "tool").length <= 1, "按旧物屋处理时用具最多一件");
    }
    // 灯芯房保留原布局
    assert.equal(shallow.rooms[2].layoutId, "wick_a");
    assert.equal(dark.rooms[2].layoutId, "wick_b");
    // 已入架层里灯芯房照旧物屋规则刷未入架旧物
    const ids = shallow.rooms.flatMap((r) => r.pickups.filter((p) => p.item.kind === "relic").map((p) => p.item.id));
    assert.deepEqual(ids.slice().sort(), ["cup_half", "saucer"]);
    assert.equal(dark.rooms.flatMap((r) => r.pickups).filter((p) => p.item.id === "spool").length, 1);
    assert.equal(bottom.hasWick, false);
  }
  // 只带回浅井灯芯：浅井灯芯房按旧物屋处理，暗河仍刷灯芯
  const half = defaultSave();
  half.wickDelivered = [true, false, false];
  const plan = planTrip(half, 3, {});
  assert.equal(plan.levels[0].hasWick, false);
  assert.equal(plan.levels[0].rooms[2].type, "relic");
  assert.equal(plan.levels[0].rooms[2].wick, null);
  assert.equal(plan.levels[1].hasWick, true);
  assert.equal(plan.levels[1].rooms[2].type, "wick");
  assert.equal(plan.levels[1].rooms[2].wick.item.id, "wick_1");
});

test("firstTrip（12.2）：浅井旧物屋固定 2 件小旧物 + 1 只油壶，落石廊与灯芯房不刷别的", () => {
  const save = defaultSave();
  for (const seed of [1, 2, 12345, 987654]) {
    const plan = planTrip(save, seed, { firstTrip: true });
    const shallow = plan.levels[0];
    const relicRoom = shallow.rooms[0];
    assert.equal(relicRoom.layoutId, "relic_a");
    const ids = relicRoom.pickups.map((p) => p.item.id);
    assert.deepEqual(ids.slice().sort(), ["cup_half", "oil_pot", "saucer"]);
    for (const p of relicRoom.pickups) {
      if (p.item.kind === "relic") assert.equal(p.item.size, 1, "两件都是小旧物");
      if (p.item.id === "oil_pot") assert.equal(p.item.kind, "tool");
    }
    // 固定物品位：saucer 在暗处位，cup_half 在普通位，油壶在用具位 T
    const saucer = relicRoom.pickups.find((p) => p.item.id === "saucer");
    const cup = relicRoom.pickups.find((p) => p.item.id === "cup_half");
    const pot = relicRoom.pickups.find((p) => p.item.id === "oil_pot");
    assert.equal(saucer.hidden, true);
    assert.equal(cup.hidden, false);
    assert.equal(pot.hidden, false);
    const layout = layoutById("relic_a");
    assert.equal(layout.tiles[pot.ty][pot.tx], "T");
    assert.equal(layout.tiles[saucer.ty][saucer.tx], "D");
    assert.equal(layout.tiles[cup.ty][cup.tx], "o");
    // 落石廊与灯芯房不刷别的
    assert.equal(shallow.rooms[1].pickups.length, 0);
    assert.equal(shallow.rooms[2].pickups.length, 0);
    assert.ok(shallow.rooms[2].wick, "灯芯房仍有灯芯");
    // 井底仍放一件大旧物
    const bottomBig = plan.levels[2].rooms[0].pickups.find((p) => p.item.id === "tray_wood");
    assert.ok(bottomBig && bottomBig.item.size === 2);
  }
  // 不同种子下浅井旧物屋的物品位完全一致
  const pa = planTrip(save, 1, { firstTrip: true }).levels[0].rooms;
  const pb = planTrip(save, 999, { firstTrip: true }).levels[0].rooms;
  assert.deepEqual(planProjection({ levelIndex: 0, hasWick: true, rooms: [pa[0]] }).rooms[0].pickups,
    planProjection({ levelIndex: 0, hasWick: true, rooms: [pb[0]] }).rooms[0].pickups);
  assert.deepEqual(pa[0].pickups.map((p) => p.item.id), pb[0].pickups.map((p) => p.item.id));
});

test("旧物上限与分布：每层最多 RELICS_PER_LEVEL_MAX 件未入架旧物、不重复、分布在不同房间、旧物屋最多 2 件", () => {
  const save = defaultSave();
  let sawShallowSplit = false;
  for (let seed = 1; seed <= 80; seed++) {
    const plan = planTrip(save, seed, {});
    for (let li = 0; li < LEVEL_COUNT; li++) {
      const rooms = plan.levels[li].rooms;
      const allRelics = [];
      let relicRoomMax = 0;
      for (const room of rooms) {
        const relics = room.pickups.filter((p) => p.item.kind === "relic");
        const isOldRoom = room.type === "relic";
        if (isOldRoom) relicRoomMax = Math.max(relicRoomMax, relics.length);
        assert.ok(relics.length <= (isOldRoom ? 2 : 1), "单房旧物超限：" + room.layoutId + " " + relics.length);
        for (const p of relics) allRelics.push(p.item.id);
      }
      assert.ok(allRelics.length <= RELICS_PER_LEVEL_MAX);
      assert.equal(new Set(allRelics).size, allRelics.length, "同层旧物不应重复");
      const roomsWithRelics = rooms.filter((r) => r.pickups.some((p) => p.item.kind === "relic")).length;
      assert.equal(roomsWithRelics, allRelics.length, "旧物应分布在不同的房间");
      if (li === 0) {
        assert.equal(allRelics.slice().sort().join(","), "cup_half,saucer");
        if (roomsWithRelics === 2) sawShallowSplit = true;
      }
      if (li === 1) assert.deepEqual(allRelics, ["spool"]);
      if (li === 2) assert.deepEqual(allRelics, ["tray_wood"]);
    }
  }
  assert.ok(sawShallowSplit, "浅井两件旧物应出现分布在不同房间的情况");
});

test("用具规则：普通房按 TOOL_SPAWN_CHANCE 刷油壶；灯芯房不刷；已入架层按旧物屋处理时用具位照常", () => {
  const save = defaultSave();
  let withTool = 0;
  let withoutTool = 0;
  for (let seed = 1; seed <= 120; seed++) {
    const plan = planTrip(save, seed, {});
    for (const level of plan.levels) {
      for (const room of level.rooms) {
        const tools = room.pickups.filter((p) => p.item.kind === "tool");
        assert.ok(tools.length <= 1);
        if (room.type === "wick") {
          assert.equal(tools.length, 0, "灯芯房不刷用具");
        }
        if (tools.length === 1) {
          assert.equal(tools[0].item.id, "oil_pot");
          const layout = layoutById(room.layoutId);
          assert.equal(layout.tiles[tools[0].ty][tools[0].tx], "T");
        }
        if (room.type === "relic") {
          if (tools.length) withTool++; else withoutTool++;
        }
      }
    }
  }
  assert.ok(withTool > 0, "应出现刷出油壶的普通房");
  assert.ok(withoutTool > 0, "应出现不刷油壶的普通房");
  assert.ok(Math.abs(withTool / (withTool + withoutTool) - TOOL_SPAWN_CHANCE) < 0.15, "刷新率应接近 TOOL_SPAWN_CHANCE");

  // 已带回灯芯的层：灯芯房按普通旧物屋处理，用具位照常（设计 18.3）
  const delivered = defaultSave();
  delivered.wickDelivered = [true, true, false];
  let seenToolInWickLayout = false;
  for (let seed = 1; seed <= 60; seed++) {
    const plan = planTrip(delivered, seed, {});
    for (const level of plan.levels) {
      for (const room of level.rooms) {
        const tools = room.pickups.filter((p) => p.item.kind === "tool");
        if (room.type === "wick") assert.equal(tools.length, 0, "灯芯房不刷用具");
        if (room.layoutId.startsWith("wick") && tools.length === 1) seenToolInWickLayout = true;
      }
    }
  }
  assert.ok(seenToolInWickLayout, "已入架层的灯芯房按旧物屋处理，应能刷出油壶");
});

// ———————————————————————————————————————————————
// 4. 落石系统
// ———————————————————————————————————————————————

test("落石道：3–4 条、周期 ROCK_PERIOD[level]、相位错开、tx 来自 R 列", () => {
  for (const li of [0, 1]) {
    for (let seed = 1; seed <= 12; seed++) {
      const room = buildRoom({ layoutId: "rock_a", type: "rock", wake: null, index: 0 },
        { levelIndex: li, rng: makeRng(seed), save: defaultSave() });
      const layout = layoutById("rock_a");
      const rCols = Array.from(new Set(hasChar(layout, "R").map((p) => p.tx))).sort((a, b) => a - b);
      assert.ok(room.rockLanes.length >= ROCK_LANES_MIN && room.rockLanes.length <= ROCK_LANES_MAX);
      const seenTx = new Set();
      for (const lane of room.rockLanes) {
        assert.equal(lane.period, ROCK_PERIOD[li]);
        assert.ok(rCols.includes(lane.tx), "落石道应落在 R 标记列");
        assert.equal(seenTx.has(lane.tx), false);
        seenTx.add(lane.tx);
        assert.ok(lane.phase >= 0 && lane.phase < ROCK_PERIOD[li]);
      }
      const phases = room.rockLanes.map((l) => l.phase);
      assert.equal(new Set(phases).size, phases.length, "相位应错开");
      // 相邻相位差均匀：period / n
      for (let i = 1; i < phases.length; i++) {
        assert.ok(Math.abs((phases[i] - phases[i - 1]) - ROCK_PERIOD[li] / phases.length) < 1e-9);
      }
    }
  }
});

test("rockAt：前兆 ROCK_TELEGRAPH 秒内 falling=false 且不落；之后匀速下落；周期末落地消失进入下一块", () => {
  const room = buildRoom({ layoutId: "rock_a", type: "rock", wake: null, index: 0 },
    { levelIndex: 0, rng: makeRng(4), save: defaultSave() });
  const period = ROCK_PERIOD[0];
  const lane = room.rockLanes[0];
  const top = 1;
  const bottom = room.h - 2;
  const phase = lane.phase;

  // 前兆期：只出现前兆，不落
  for (const dt of [0, ROCK_TELEGRAPH * 0.5, ROCK_TELEGRAPH - 1e-4]) {
    const rocks = rockAt(room, phase + dt);
    const r = rocks.find((x) => x.laneIndex === 0);
    assert.ok(r, "前兆期应出现");
    assert.equal(r.falling, false);
    assert.equal(r.tx, lane.tx);
    assert.equal(r.ty, top);
  }
  // 前兆结束瞬间开始下落
  const start = rockAt(room, phase + ROCK_TELEGRAPH + 1e-6).find((x) => x.laneIndex === 0);
  assert.equal(start.falling, true);
  assert.ok(start.ty >= top && start.ty < top + 0.01);
  // 匀速：中点 ty 为 1 与 h-2 的中点；两段相等时间下落距离相等
  const fallTime = period - ROCK_TELEGRAPH;
  const mid = rockAt(room, phase + ROCK_TELEGRAPH + fallTime / 2).find((x) => x.laneIndex === 0);
  assert.ok(Math.abs(mid.ty - (top + bottom) / 2) < 1e-6, "中点应在半高，实际 " + mid.ty);
  const q1 = rockAt(room, phase + ROCK_TELEGRAPH + fallTime * 0.25).find((x) => x.laneIndex === 0);
  const q3 = rockAt(room, phase + ROCK_TELEGRAPH + fallTime * 0.75).find((x) => x.laneIndex === 0);
  assert.ok(Math.abs((q3.ty - mid.ty) - (mid.ty - q1.ty)) < 1e-6, "应匀速下落");
  // 周期末：接近底部并即将消失
  const nearEnd = rockAt(room, phase + period - 1e-6).find((x) => x.laneIndex === 0);
  assert.ok(nearEnd.falling && nearEnd.ty > bottom - 1e-3 && nearEnd.ty <= bottom);
  // 下一周期开始：新 id，回到前兆
  const next = rockAt(room, phase + period).find((x) => x.laneIndex === 0);
  assert.equal(next.falling, false);
  assert.equal(next.ty, top);
  assert.notEqual(next.id, start.id, "不同周期的石头 id 应不同");
  // 每条道在整个周期内都有石头（前兆或下落），且互不相撞的相位
  assert.equal(rockAt(room, phase + 1.2).length, room.rockLanes.length);
  // 非落石房始终为空
  const relicRoom = buildRoom({ layoutId: "relic_a", type: "relic", wake: null, index: 0 },
    { levelIndex: 0, rng: makeRng(4), save: defaultSave() });
  assert.deepEqual(rockAt(relicRoom, 3.3), []);
});

test("hazardAt 落石：前兆不命中；下落中相交返回 rock；同一块石头只命中一次；下一块可再次命中", () => {
  const room = buildRoom({ layoutId: "rock_a", type: "rock", wake: null, index: 0 },
    { levelIndex: 0, rng: makeRng(4), save: defaultSave() });
  const period = ROCK_PERIOD[0];
  const lane = room.rockLanes[0];
  const tx = lane.tx;
  const phase = lane.phase;

  // 前兆期：即便玩家站在顶行也不命中
  room.elapsed = phase + 0.1;
  const topPlayer = { x: tx * TILE, y: 1 * TILE, w: PLAYER_W, h: PLAYER_H };
  assert.equal(hazardAt(room, topPlayer), null);

  // 下落中：把玩家放在石头当前所在格
  room.elapsed = phase + ROCK_TELEGRAPH + 0.5;
  const rocks = rockAt(room, room.elapsed).filter((r) => r.laneIndex === 0 && r.falling);
  assert.equal(rocks.length, 1);
  const rock = rocks[0];
  const player = { x: rock.tx * TILE + 2, y: rock.ty * TILE - 4, w: PLAYER_W, h: PLAYER_H };
  assert.equal(hazardAt(room, player), "rock", "下落中的石头与玩家相交应命中");
  assert.equal(hazardAt(room, player), null, "同一块石头只砸一次");

  // 不在石头所在列的玩家不命中
  room.elapsed = phase + ROCK_TELEGRAPH + 0.5;
  const farPlayer = { x: (tx + 3) * TILE, y: rock.ty * TILE, w: PLAYER_W, h: PLAYER_H };
  assert.equal(hazardAt(room, farPlayer), null);

  // 下一周期同一道的新石头可以再次命中
  room.elapsed = phase + period + ROCK_TELEGRAPH + 0.5;
  const nextRock = rockAt(room, room.elapsed).filter((r) => r.laneIndex === 0 && r.falling)[0];
  assert.ok(nextRock);
  const player2 = { x: nextRock.tx * TILE + 2, y: nextRock.ty * TILE - 4, w: PLAYER_W, h: PLAYER_H };
  assert.equal(hazardAt(room, player2), "rock");
  assert.equal(hazardAt(room, player2), null);
});

// ———————————————————————————————————————————————
// 5. 水位系统
// ———————————————————————————————————————————————

function bottomPlayerDrownedRow(room) {
  // 站在房间最底下一格地板上的玩家中心行
  return (room.h - 1) - (PLAYER_H / 2) / TILE;
}

test("updateRoom 推进 elapsed；负/零 dt 不倒退", () => {
  const room = buildRoom({ layoutId: "relic_a", type: "relic", wake: null, index: 0 },
    { levelIndex: 0, rng: makeRng(1), save: defaultSave() });
  updateRoom(room, 0.5);
  updateRoom(room, 0.25);
  assert.ok(Math.abs(room.elapsed - 0.75) < 1e-9);
  updateRoom(room, 0);
  updateRoom(room, -3);
  assert.ok(Math.abs(room.elapsed - 0.75) < 1e-9);
});

test("水屋：进入即涨，WATER_CLOSE[level] 秒从 startRow 匀速升到 endRow", () => {
  const room = buildRoom({ layoutId: "water_a", type: "water", wake: null, index: 1 },
    { levelIndex: 1, rng: makeRng(2), save: defaultSave() });
  assert.equal(room.type, "water");
  assert.equal(room.awake, true);
  const w = room.water;
  assert.ok(w);
  assert.equal(w.level, w.startRow);
  assert.equal(w.duration, WATER_CLOSE[1]);
  updateRoom(room, w.duration / 2);
  const mid = (w.startRow + w.endRow) / 2;
  assert.ok(Math.abs(w.level - mid) < 1e-6, "半程应在中点，实际 " + w.level);
  updateRoom(room, w.duration / 4);
  const threeQuarter = w.startRow + (w.endRow - w.startRow) * 0.75;
  assert.ok(Math.abs(w.level - threeQuarter) < 1e-6);
  updateRoom(room, w.duration);
  assert.equal(w.level, w.endRow, "到 time 上限后停在水位终点，不再上涨");
  updateRoom(room, 100);
  assert.equal(w.level, w.endRow);
});

test("灯芯房醒水：awake 之前水位不涨；awake 之后按 WICK_WAKE_CLOSE_RATIO 的时间涨", () => {
  const room = buildRoom({ layoutId: "wick_b", type: "wick", wake: "water", index: 2 },
    { levelIndex: 1, rng: makeRng(6), save: defaultSave() });
  const w = room.water;
  assert.ok(w);
  assert.equal(room.awake, false);
  assert.equal(w.duration, WATER_CLOSE[1] * WICK_WAKE_CLOSE_RATIO);
  const expectedDur = 40 * 0.6;
  assert.equal(w.duration, expectedDur);

  // awake 之前：经过任意时间水位都不涨
  updateRoom(room, 5);
  updateRoom(room, 30);
  assert.equal(w.level, w.startRow, "awake 之前不涨");
  assert.equal(room.elapsed, 35);

  // 醒后（拿灯芯把 awake 置 true）：从醒的那一刻起计时，之前等待的 35 秒不算
  room.awake = true;
  updateRoom(room, w.duration / 2);
  const mid = (w.startRow + w.endRow) / 2;
  assert.ok(Math.abs(w.level - mid) < 1e-6, "醒后半个合拢时间应到中位，实际 " + w.level);
  updateRoom(room, w.duration / 2);
  assert.ok(Math.abs(w.level - w.endRow) < 1e-6, "醒后一个合拢时间到终点");
  // 逐帧推进（1/60 秒）结果一致
  const room2 = buildRoom({ layoutId: "wick_a", type: "wick", wake: "water", index: 2 },
    { levelIndex: 0, rng: makeRng(6), save: defaultSave() });
  room2.awake = true;
  const frames = Math.round((room2.water.duration / 2) * 60);
  for (let i = 0; i < frames; i++) updateRoom(room2, 1 / 60);
  const expect2 = room2.water.startRow + (room2.water.endRow - room2.water.startRow) * ((frames / 60) / room2.water.duration);
  assert.ok(Math.abs(room2.water.level - expect2) < 1e-6);
});

test("hazardAt 水：未醒不淹；水位越过玩家中心行才淹；高处不被淹", () => {
  const room = buildRoom({ layoutId: "wick_b", type: "wick", wake: "water", index: 2 },
    { levelIndex: 1, rng: makeRng(6), save: defaultSave() });
  const w = room.water;
  const bottomRow = bottomPlayerDrownedRow(room);
  const bottomY = (room.h - 1) * TILE - PLAYER_H;
  const groundPlayer = { x: 4 * TILE, y: bottomY, w: PLAYER_W, h: PLAYER_H };
  const highPlayer = { x: 4 * TILE, y: 5 * TILE, w: PLAYER_W, h: PLAYER_H };

  // 未醒：不淹
  updateRoom(room, 20);
  assert.equal(hazardAt(room, groundPlayer), null, "未醒时不应被淹");

  // 醒后水位还低于中心行：不淹
  room.awake = true;
  const drownFrac = (w.startRow - bottomRow) / (w.startRow - w.endRow); // 中心行被越过时的进度
  updateRoom(room, w.duration * drownFrac * 0.5);
  assert.ok(w.level > bottomRow, "此时水位线应仍低于玩家中心行");
  assert.equal(hazardAt(room, groundPlayer), null);
  assert.equal(hazardAt(room, highPlayer), null);

  // 醒后半个合拢时间：水位升到 7 行，底层玩家被淹，高层玩家尚未没顶
  // （醒之前干等的 20 秒不计入合拢时间，所以只补足醒后到半程的差值）
  updateRoom(room, w.duration * (0.5 - drownFrac * 0.5));
  assert.ok(Math.abs(w.level - 7) < 1e-6, "半程水位应为 7，实际 " + w.level);
  assert.equal(hazardAt(room, groundPlayer), "water");
  assert.equal(hazardAt(room, highPlayer), null, "站得更高时水位尚未没顶");

  // 完全合拢：整间房被淹
  updateRoom(room, w.duration);
  assert.ok(w.level < bottomRow);
  assert.equal(hazardAt(room, groundPlayer), "water");
  assert.equal(hazardAt(room, highPlayer), "water");

  // 普通水屋同样生效
  const wRoom = buildRoom({ layoutId: "water_a", type: "water", wake: null, index: 1 },
    { levelIndex: 1, rng: makeRng(2), save: defaultSave() });
  const wp = { x: 2 * TILE, y: (wRoom.h - 1) * TILE - PLAYER_H, w: PLAYER_W, h: PLAYER_H };
  assert.equal(hazardAt(wRoom, wp), null, "水刚起时站在底层未淹没");
  updateRoom(wRoom, wRoom.water.duration);
  assert.equal(hazardAt(wRoom, wp), "water");
});

// ———————————————————————————————————————————————
// 6. 暗处物品可见性
// ———————————————————————————————————————————————

test("isPickupVisible：暗处物品只有大光圈（灯油 4–5）可见；普通物品始终可见；已拿走的不可见", () => {
  const hidden = { item: { id: "saucer" }, tx: 1, ty: 1, hidden: true, taken: false };
  const normal = { item: { id: "cup_half" }, tx: 1, ty: 1, hidden: false, taken: false };
  assert.equal(isPickupVisible(hidden, 5), true);
  assert.equal(isPickupVisible(hidden, 4), true);
  assert.equal(isPickupVisible(hidden, 3), false);
  assert.equal(isPickupVisible(hidden, 2), false);
  assert.equal(isPickupVisible(hidden, 1), false);
  assert.equal(isPickupVisible(hidden, 0), false);
  for (const oil of [0, 1, 2, 3, 4, 5]) {
    assert.equal(isPickupVisible(normal, oil), true);
  }
  assert.equal(isPickupVisible(null, 5), false);
  assert.equal(isPickupVisible({ ...hidden, taken: true }, 5), false);
  assert.equal(isPickupVisible({ ...normal, taken: true }, 5), false);
});
