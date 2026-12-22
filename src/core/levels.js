// 层级与一趟的房间编排（契约第 3 节；设计 3、7、12.1、12.2、14、18.3）。
// 切片固定顺序：
//   浅井 = 旧物屋 relic_a → 落石廊 rock_a → 灯芯房 wick_a（醒水）
//   暗河 = 旧物屋 relic_b → 水屋 water_a → 灯芯房 wick_b（醒水或落石）
//   井底（占位）= 1 间旧物屋 relic_bottom（放一件大旧物）
import {
  LEVEL_COUNT, LEVEL_SPEED, ROOMS_PER_LEVEL, BOTTOM_PLACEHOLDER_ROOMS,
  RELICS_PER_LEVEL_MAX
} from "./constants.js";
import { SLICE_RELICS_BY_LEVEL } from "./items.js";
import { makeRng, pick, shuffle } from "./rng.js";
import { LAYOUTS, buildRoom } from "./rooms.js";

export const LEVELS = [
  { id: "shallow", name: "浅井", pool: ["relic", "rock"], wake: ["rock", "water"], speed: LEVEL_SPEED[0] },
  { id: "dark", name: "暗河", pool: ["relic", "water"], wake: ["water", "rock"], speed: LEVEL_SPEED[1] },
  { id: "bottom", name: "井底", pool: ["relic"], wake: [], speed: LEVEL_SPEED[2] }
];

const BOTTOM_INDEX = LEVEL_COUNT - 1;

/** 该层房间数（下一层要用几格油）；井底占位是 1；越界返回 0。 */
export function roomCount(levelIndex) {
  if (levelIndex === BOTTOM_INDEX) return BOTTOM_PLACEHOLDER_ROOMS;
  if (levelIndex >= 0 && levelIndex < BOTTOM_INDEX) return ROOMS_PER_LEVEL;
  return 0;
}

function clampLevel(levelIndex) {
  const n = Number.isInteger(levelIndex) ? levelIndex : 0;
  return Math.min(LEVEL_COUNT - 1, Math.max(0, n));
}

function layoutOf(layoutId) {
  return LAYOUTS.find((l) => l.id === layoutId) || null;
}

/** 布局里可放旧物的格数（o + D）。 */
function relicSlotCount(layout) {
  let n = 0;
  if (!layout) return 0;
  for (const row of layout.tiles) {
    for (const ch of row) {
      if (ch === "o" || ch === "D") n++;
    }
  }
  return n;
}

/**
 * 切片固定房间顺序与布局。
 * delivered = 该层灯芯已带回：灯芯房保留原布局，但改成普通旧物屋（type relic、wake null、wick null）。
 */
function sliceRoomSpecs(levelIndex, rng, delivered) {
  if (levelIndex === 0) {
    return [
      { layoutId: "relic_a", type: "relic", wake: null },
      { layoutId: "rock_a", type: "rock", wake: null },
      delivered
        ? { layoutId: "wick_a", type: "relic", wake: null }
        : { layoutId: "wick_a", type: "wick", wake: "water" } // 切片固定：浅井灯芯房醒水
    ];
  }
  if (levelIndex === 1) {
    return [
      { layoutId: "relic_b", type: "relic", wake: null },
      { layoutId: "water_a", type: "water", wake: null },
      delivered
        ? { layoutId: "wick_b", type: "relic", wake: null }
        : { layoutId: "wick_b", type: "wick", wake: pick(rng, LEVELS[1].wake) || "water" }
    ];
  }
  return [{ layoutId: "relic_bottom", type: "relic", wake: null }];
}

/**
 * 把该层未入架的旧物分到各房间：
 * 优先保证分布在不同房间（先每个房间 1 件），旧物屋（type relic）最多 2 件，其余房最多 1 件。
 */
function allocateRelics(rng, relicIds, specs) {
  const alloc = specs.map(() => []);
  if (!relicIds.length) return alloc;
  const caps = specs.map((sp) => {
    const slots = relicSlotCount(layoutOf(sp.layoutId));
    const roomCap = sp.type === "relic" ? 2 : 1; // 旧物屋最多 2 件
    return Math.min(roomCap, slots);
  });
  const order = shuffle(rng, specs.map((_, i) => i)).filter((i) => caps[i] > 0);
  for (const rid of relicIds) {
    const open = order.filter((i) => alloc[i].length < caps[i]);
    if (open.length === 0) break;
    const minCount = Math.min(...open.map((i) => alloc[i].length));
    const pool = open.filter((i) => alloc[i].length === minCount);
    const chosen = pick(rng, pool);
    alloc[chosen].push(rid);
  }
  return alloc;
}

/**
 * 排一层：返回 { levelIndex, hasWick, rooms }，rooms 已 buildRoom 好（物品已放好）。
 * save = SaveData；rng = () => [0,1)；opts = { firstTrip?: boolean }
 */
export function planLevel(save, rng, levelIndex, opts) {
  const li = clampLevel(levelIndex);
  const r = typeof rng === "function" ? rng : makeRng(1);
  const o = opts && typeof opts === "object" ? opts : {};
  const firstTrip = o.firstTrip === true;
  const sv = save && typeof save === "object" ? save : {};

  const delivered = Array.isArray(sv.wickDelivered)
    ? sv.wickDelivered[li] === true
    : !!(sv.wickDelivered && sv.wickDelivered[li] === true);

  const specs = sliceRoomSpecs(li, r, delivered);

  // 该层本趟可出现的未入架旧物（最多 RELICS_PER_LEVEL_MAX 件）
  const shelf = sv.shelf && typeof sv.shelf === "object" ? sv.shelf : {};
  const relics = (SLICE_RELICS_BY_LEVEL[li] || [])
    .filter((id) => shelf[id] !== true)
    .slice(0, RELICS_PER_LEVEL_MAX);

  let allocation;
  let toolFlags;
  let fixedRoom = -1;
  if (firstTrip && li === 0) {
    // 12.2 第一趟固定：浅井旧物屋 2 件小旧物 + 1 只油壶，落石廊与灯芯房不刷别的
    allocation = specs.map(() => []);
    allocation[0] = relics.slice(0, 2);
    toolFlags = specs.map((_, i) => i === 0);
    fixedRoom = 0;
  } else {
    allocation = allocateRelics(r, relics, specs);
    // 灯芯房（type === "wick"）不刷用具；已入架层按旧物屋处理，用具位照常（设计 18.3）；其余按概率抽
    toolFlags = specs.map((sp) => (sp.type === "wick" ? false : undefined));
  }

  const rooms = specs.map((sp, i) => buildRoom({
    layoutId: sp.layoutId,
    type: sp.type,
    wake: sp.wake,
    index: i,
    relicIds: allocation[i],
    tool: toolFlags[i],
    fixedSlots: i === fixedRoom
  }, { levelIndex: li, index: i, rng: r, save: sv }));

  const hasWick = rooms.some((room) => room.wick !== null);
  return { levelIndex: li, hasWick, rooms };
}

/**
 * 排一整趟：返回 { seed, levels: [LevelPlan × 3] }，一趟开始时一次排好三层。
 * 同一种子与同一份存档两次调用结果一致。
 */
export function planTrip(save, seed, opts) {
  const baseSeed = (Number.isFinite(seed) ? seed : 0) >>> 0;
  const levels = [];
  for (let li = 0; li < LEVEL_COUNT; li++) {
    // 每层用派生种子单独建随机流，层与层之间互不牵连
    const levelSeed = (baseSeed + Math.imul(li + 1, 0x9e3779b1)) >>> 0;
    levels.push(planLevel(save || {}, makeRng(levelSeed), li, opts || {}));
  }
  return { seed: baseSeed, levels };
}
