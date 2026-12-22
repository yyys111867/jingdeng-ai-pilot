// 房间布局与三套房间系统（设计 7、7.1、14、18.3；契约第 1、3 节）。
// 只依赖 constants / items / rng / oil，不读时钟、不碰任何外部状态。
import {
  TILE, ROCK_PERIOD, ROCK_TELEGRAPH, ROCK_LANES_MIN, ROCK_LANES_MAX,
  WATER_CLOSE, WICK_WAKE_CLOSE_RATIO, RELICS_PER_LEVEL_MAX, TOOL_SPAWN_CHANCE,
  LEVEL_COUNT
} from "./constants.js";
import { SLICE_RELICS_BY_LEVEL, SLICE_WICK_BY_LEVEL, makeItem } from "./items.js";
import { makeRng, randInt, shuffle } from "./rng.js";
import { lightTier } from "./oil.js";

// —— 切片布局（7 个）——
// 图例：# 岩壁  . 空  = 单向平台  H 梯子  P 出生点  E 出口门
//       o 物品位  D 暗处物品位  T 用具位  W 灯芯  R 落石落点
// 说明：P / E / o / D / T / W / R 都是可通行标记格，碰撞层按空气处理。
// 灯芯房的 W 放在上下两层之间唯一的 1 格宽梯井口（必经处），拿取可选。

const RELIC_A = [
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
];

const RELIC_B = [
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
];

const RELIC_BOTTOM = [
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
];

const ROCK_A = [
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
];

const WATER_A = [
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
];

// 灯芯房 A：下层出发，唯一的 1 格宽梯井在左侧；W 在井口（下层必经门道），
// 爬梯穿过上层地板到达上层，出口 E 在上层右侧。
const WICK_A = [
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
  "##H#.......................#",
  "##HW.P......T.......o......#",
  "############################",
  "############################"
];

// 灯芯房 B：与 A 相反，梯井在右侧，出口 E 在上层左侧。
const WICK_B = [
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
  "#........................#H###",
  "#..P....T.......o........WH###",
  "##############################",
  "##############################"
];

export const LAYOUTS = [
  { id: "relic_a", kind: "relic", name: "浅井旧物屋", w: 32, h: 18, tiles: RELIC_A },
  { id: "relic_b", kind: "relic", name: "暗河旧物屋", w: 36, h: 18, tiles: RELIC_B },
  { id: "relic_bottom", kind: "relic", name: "井底旧物屋", w: 30, h: 16, tiles: RELIC_BOTTOM },
  { id: "rock_a", kind: "rock", name: "落石廊", w: 32, h: 18, tiles: ROCK_A },
  { id: "water_a", kind: "water", name: "水屋", w: 30, h: 18, tiles: WATER_A },
  { id: "wick_a", kind: "wick", name: "灯芯房甲", w: 28, h: 14, tiles: WICK_A },
  { id: "wick_b", kind: "wick", name: "灯芯房乙", w: 30, h: 14, tiles: WICK_B }
];

// —— 内部工具 ——

function clampLevel(levelIndex) {
  const n = Number.isInteger(levelIndex) ? levelIndex : 0;
  return Math.min(LEVEL_COUNT - 1, Math.max(0, n));
}

/** 找出布局里全部某字符的格子（按行优先顺序）。 */
function findAll(tiles, ch) {
  const out = [];
  for (let ty = 0; ty < tiles.length; ty++) {
    const row = tiles[ty];
    for (let tx = 0; tx < row.length; tx++) {
      if (row[tx] === ch) out.push({ tx, ty });
    }
  }
  return out;
}

/** 把一个布局里 R 标记所在的列去重后返回（按列号升序）。 */
function rockColumns(tiles) {
  const cols = new Set();
  for (const p of findAll(tiles, "R")) cols.add(p.tx);
  return Array.from(cols).sort((a, b) => a - b);
}

/** 非枚举的运行期内部状态（不进入 RoomInstance 的可见字段）。 */
function attachInternals(room) {
  Object.defineProperties(room, {
    _hitRockIds: { value: [], writable: true, configurable: true, enumerable: false },
    _waterStart: { value: null, writable: true, configurable: true, enumerable: false }
  });
  return room;
}

/** 该房间允许放几件旧物：旧物屋（含按旧物屋处理的灯芯房）最多 2 件，其余房最多 1 件。 */
function relicCapacity(type) {
  return type === "relic" ? 2 : 1;
}

/**
 * 构建一间房（契约第 1 节的 RoomInstance）。
 * spec = { layoutId, type, wake, index, relicIds?, tool?, fixedSlots? }
 *   relicIds：本房要放的旧物 id 列表（省略时按 save.shelf 与规则自行推算）
 *   tool：true 必刷油壶 / false 不刷 / 省略按 TOOL_SPAWN_CHANCE 抽
 *   fixedSlots：true 时旧物位固定（第一件放第一个普通位，第二件放暗处位）
 * ctx = { levelIndex, index, rng, save }
 */
export function buildRoom(spec, ctx) {
  const sp = spec || {};
  const c = ctx || {};
  const layout = LAYOUTS.find((l) => l.id === sp.layoutId);
  if (!layout) throw new Error("未知布局 id: " + sp.layoutId);

  const levelIndex = clampLevel(c.levelIndex);
  const index = Number.isInteger(sp.index) ? sp.index : (Number.isInteger(c.index) ? c.index : 0);
  const rng = typeof c.rng === "function" ? c.rng : makeRng(1);
  const save = c.save && typeof c.save === "object" ? c.save : {};
  const tiles = layout.tiles.slice();

  const type = sp.type === "relic" || sp.type === "rock" || sp.type === "water" || sp.type === "wick"
    ? sp.type
    : layout.kind;
  const wake = type === "wick" && (sp.wake === "rock" || sp.wake === "water") ? sp.wake : null;

  // 出生点 / 出口 / 灯芯位
  const spawnPos = findAll(tiles, "P")[0] || { tx: 1, ty: 1 };
  const exitPos = findAll(tiles, "E")[0] || { tx: layout.w - 2, ty: 1 };
  const wPos = findAll(tiles, "W")[0] || null;
  const oSlots = findAll(tiles, "o");
  const dSlots = findAll(tiles, "D");
  const tSlots = findAll(tiles, "T");

  const pickups = [];

  // —— 旧物 ——
  let relicIds;
  if (Array.isArray(sp.relicIds)) {
    relicIds = sp.relicIds.slice();
  } else {
    // 直接调用 buildRoom 时自行推算：未入架候选，受每层上限与本房容量限制
    const shelf = save.shelf && typeof save.shelf === "object" ? save.shelf : {};
    const cands = (SLICE_RELICS_BY_LEVEL[levelIndex] || []).filter((id) => shelf[id] !== true);
    relicIds = cands.slice(0, Math.min(RELICS_PER_LEVEL_MAX, relicCapacity(type)));
  }
  const normalSlots = oSlots.map((p) => ({ tx: p.tx, ty: p.ty, hidden: false }));
  const darkSlots = dSlots.map((p) => ({ tx: p.tx, ty: p.ty, hidden: true }));
  const allSlots = normalSlots.concat(darkSlots);
  const maxRelics = Math.min(relicIds.length, allSlots.length);
  let chosenSlots;
  if (sp.fixedSlots) {
    // 固定物品位：第一件放第一个普通位，第二件放暗处位，其余顺延普通位
    const order = [];
    if (normalSlots[0]) order.push(normalSlots[0]);
    if (darkSlots[0]) order.push(darkSlots[0]);
    for (let k = 1; k < normalSlots.length; k++) order.push(normalSlots[k]);
    for (let k = 1; k < darkSlots.length; k++) order.push(darkSlots[k]);
    chosenSlots = order.slice(0, maxRelics);
  } else {
    chosenSlots = shuffle(rng, allSlots).slice(0, maxRelics);
  }
  for (let k = 0; k < maxRelics; k++) {
    const slot = chosenSlots[k];
    pickups.push({
      item: makeItem(relicIds[k]),
      tx: slot.tx, ty: slot.ty,
      hidden: slot.hidden === true,
      taken: false
    });
  }

  // —— 用具（油壶）：灯芯房（type === "wick"）不刷；其余按 TOOL_SPAWN_CHANCE ——
  // 已带回灯芯的层把灯芯房按普通旧物屋处理（type === "relic"），此时用具位照常（设计 18.3）。
  let wantTool;
  if (type === "wick") {
    wantTool = false;
  } else if (typeof sp.tool === "boolean") {
    wantTool = sp.tool;
  } else {
    wantTool = rng() < TOOL_SPAWN_CHANCE;
  }
  if (wantTool && tSlots.length > 0) {
    const slot = tSlots[0];
    pickups.push({ item: makeItem("oil_pot"), tx: slot.tx, ty: slot.ty, hidden: false, taken: false });
  }

  // —— 灯芯：仅 type === "wick" 时放；已入架的层由调用方把 type 改成 relic ——
  let wick = null;
  if (type === "wick") {
    const wickId = SLICE_WICK_BY_LEVEL[levelIndex];
    if (wickId && wPos) {
      wick = { item: makeItem(wickId), tx: wPos.tx, ty: wPos.ty, taken: false };
    }
  }

  // —— 落石廊 / 灯芯房醒成落石：从 R 标记列抽 3–4 条错开相位的落石道 ——
  const rockLanes = [];
  const isRock = type === "rock" || (type === "wick" && wake === "rock");
  if (isRock) {
    const cols = rockColumns(tiles);
    const maxN = Math.min(cols.length, ROCK_LANES_MAX);
    const minN = Math.min(ROCK_LANES_MIN, maxN);
    const n = maxN > 0 ? randInt(rng, minN, maxN) : 0;
    const picked = shuffle(rng, cols).slice(0, n).sort((a, b) => a - b);
    const period = ROCK_PERIOD[levelIndex];
    for (let i = 0; i < picked.length; i++) {
      rockLanes.push({ tx: picked[i], period, phase: (period * i) / picked.length });
    }
  }

  // —— 水屋 / 灯芯房醒成水：水位从 startRow 匀速升到 endRow ——
  let water = null;
  const isWater = type === "water" || (type === "wick" && wake === "water");
  if (isWater) {
    const startRow = layout.h - 1;
    const endRow = 1;
    const base = WATER_CLOSE[levelIndex];
    const duration = type === "wick" ? base * WICK_WAKE_CLOSE_RATIO : base;
    water = { startRow, endRow, duration, level: startRow };
  }

  // 灯芯房拿灯芯前不醒；其余房间进入即处于开始状态
  const awake = type !== "wick";

  const room = {
    type,
    wake,
    levelIndex,
    index,
    layoutId: layout.id,
    w: layout.w,
    h: layout.h,
    tiles,
    spawn: { tx: spawnPos.tx, ty: spawnPos.ty },
    exit: { tx: exitPos.tx, ty: exitPos.ty },
    pickups,
    wick,
    drops: [],
    rockLanes,
    water,
    awake,
    elapsed: 0
  };
  return attachInternals(room);
}

/**
 * 推进房间状态（只推进 room.elapsed 与水位，不碰玩家）。
 * 水位规则：room.awake === false 时不涨；awake 后从该时刻起匀速上升，duration 秒到 endRow。
 */
export function updateRoom(room, dt) {
  if (!room) return room;
  const step = Number.isFinite(dt) && dt > 0 ? dt : 0;
  room.elapsed = (room.elapsed || 0) + step;
  const w = room.water;
  if (w) {
    if (!room.awake) {
      w.level = w.startRow;
    } else {
      if (room._waterStart == null) {
        // 第一次在 awake 状态下推进：水从这一帧之前开始涨
        room._waterStart = room.elapsed - step;
      }
      const dur = w.duration > 0 ? w.duration : 1;
      const p = Math.min(1, Math.max(0, (room.elapsed - room._waterStart) / dur));
      w.level = w.startRow + (w.endRow - w.startRow) * p;
    }
  }
  return room;
}

function mod(a, n) {
  return ((a % n) + n) % n;
}

/**
 * 当前时刻各落石道上的石头（渲染提示与危险判定共用）。
 * 每块石头：周期内前 ROCK_TELEGRAPH 秒为前兆（falling: false，位于顶行 ty = 1），
 * 之后匀速从顶行落到倒数第二行（ty 可为小数），到周期末落地消失、下一块进入前兆。
 * 返回 [{ tx, ty, laneIndex, id, falling }]
 */
export function rockAt(room, t) {
  const lanes = room && Array.isArray(room.rockLanes) ? room.rockLanes : [];
  if (lanes.length === 0) return [];
  const time = Number.isFinite(t) ? t : (Number.isFinite(room.elapsed) ? room.elapsed : 0);
  const top = 1;
  const bottom = room.h - 2;
  const out = [];
  for (let i = 0; i < lanes.length; i++) {
    const lane = lanes[i];
    const period = lane.period;
    if (!(period > 0)) continue;
    const phase = Number.isFinite(lane.phase) ? lane.phase : 0;
    const rel = time - phase;
    const cycle = Math.floor(rel / period);
    const u = rel - cycle * period; // 周期内相位 [0, period)
    const id = i + "_" + cycle;
    if (u < ROCK_TELEGRAPH) {
      out.push({ tx: lane.tx, ty: top, laneIndex: i, id, falling: false });
    } else {
      const fallTime = period - ROCK_TELEGRAPH;
      if (fallTime <= 0) continue;
      const p = (u - ROCK_TELEGRAPH) / fallTime;
      if (p >= 1) continue; // 落地消失
      const ty = top + (bottom - top) * p;
      out.push({ tx: lane.tx, ty, laneIndex: i, id, falling: true });
    }
  }
  return out;
}

function hasRockHit(room, id) {
  const ids = room._hitRockIds;
  return Array.isArray(ids) && ids.indexOf(id) !== -1;
}

function markRockHit(room, id) {
  if (!Array.isArray(room._hitRockIds)) {
    Object.defineProperty(room, "_hitRockIds", { value: [], writable: true, configurable: true, enumerable: false });
  }
  room._hitRockIds.push(id);
}

/**
 * 玩家与房间危险相交判定：返回 "rock" | "water" | null。
 * player = { x, y, w, h }，像素 AABB（左上角 + 宽高）。
 * 落石：只有下落中（falling === true）且与玩家 AABB 相交才命中，同一块石头只命中一次。
 * 水：房间已醒且玩家中心所在行低于水位线（行号更大 = 更靠下）即被淹。
 */
export function hazardAt(room, player) {
  if (!room || !player) return null;
  const rocks = rockAt(room, room.elapsed);
  for (let i = 0; i < rocks.length; i++) {
    const r = rocks[i];
    if (!r.falling) continue;
    const rx = r.tx * TILE;
    const ry = r.ty * TILE;
    if (player.x < rx + TILE && player.x + player.w > rx &&
        player.y < ry + TILE && player.y + player.h > ry) {
      if (!hasRockHit(room, r.id)) {
        markRockHit(room, r.id);
        return "rock";
      }
    }
  }
  const w = room.water;
  if (w && room.awake) {
    const centerRow = (player.y + player.h / 2) / TILE;
    if (centerRow > w.level) return "water";
  }
  return null;
}

/**
 * 暗处物品（hidden）只有大光圈（灯油 4–5）可见；已拿走的不可见。
 */
export function isPickupVisible(pickup, oil) {
  if (!pickup) return false;
  if (pickup.taken === true) return false;
  if (pickup.hidden !== true) return true;
  return lightTier(oil) === "large";
}
