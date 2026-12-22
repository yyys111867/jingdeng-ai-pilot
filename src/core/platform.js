// 井台逻辑（契约第 4 节；设计文档 4.2、18.4 的逻辑部分，不含绘制）。
// 只 import 地基与同组文件；余量、能否看前路、记忆判定都在这里按规则自算，不依赖 trip.js。
// 文案集中在 spirit.js 的 LINES；选项标题与副标题按契约写死。

import { OIL_SCOUT, MEMORY_IDS } from "./constants.js";
import { ITEMS } from "./items.js";
import { pickLine } from "./spirit.js";

/** 层名局部表（按 trip.levelIndex 取）。 */
const LEVEL_NAMES = ["浅井", "暗河", "井底"];

/** 井底占位是最后一层（levelIndex 2）。 */
const BOTTOM_LEVEL = LEVEL_NAMES.length - 1;

/** 余量为 0 时「继续下潜」的副标题（契约 4 节 / 18.4）。 */
const DESCEND_SUB_DEFAULT = "灯油不动，带现在的背篓下去";
const DESCEND_SUB_TIGHT = "油只够走到第三间";
const DESCEND_SUB_TIGHT_ONE = "油只够走到那一间";

const SCOUT_SUB_OK = "−1 油，看完就下，回不了头";

function roomsOf(nextPlan) {
  return nextPlan && Array.isArray(nextPlan.rooms) ? nextPlan.rooms : null;
}

/** 背篓里有没有油壶（唯一能在油不够时撑起「看前路」的用具）。 */
function hasOilPot(trip) {
  const pack = trip && Array.isArray(trip.pack) ? trip.pack : [];
  return pack.some((it) => it && it.id === ITEMS.oil_pot.id);
}

/** 能否看前路：看完（−1 油）后仍够走完下一层，或背篓里有油壶；已看过、或无下一层时不可看。 */
function canScout(trip, nextPlan) {
  const rooms = roomsOf(nextPlan);
  if (!rooms) return false;
  if (trip.scouted === true) return false;
  const preview = scoutPreview(trip, nextPlan);
  return preview.marginAfter >= 0 || hasOilPot(trip);
}

/** 下一层灯芯房的醒法；没有可醒的灯芯房时返回 null。 */
function wakeOf(nextPlan) {
  const rooms = roomsOf(nextPlan);
  if (!rooms) return null;
  const wickRoom = rooms.find((room) => room && room.type === "wick" && typeof room.wake === "string" && room.wake.length > 0);
  return wickRoom ? wickRoom.wake : null;
}

/**
 * 看前路的事实（纯数据，游戏生成，不靠 AI）。
 * 用具和旧物都在 room.pickups 里：hasTool 数用具，relicCount 数旧物。
 * @param {object|null} nextPlan 下一层的 { levelIndex, hasWick, rooms }
 * @returns {null | { rooms: Array<{ type, wake, hasTool: boolean, relicCount: number }> }}
 */
export function scoutFacts(nextPlan) {
  const rooms = roomsOf(nextPlan);
  if (!rooms) return null;
  return {
    rooms: rooms.map((room) => {
      const pickups = room && Array.isArray(room.pickups) ? room.pickups : [];
      const items = pickups
        .map((p) => (p && p.item ? p.item : null))
        .filter((it) => it !== null);
      return {
        type: room.type,
        wake: room.wake === undefined ? null : room.wake,
        hasTool: items.some((it) => it.kind === "tool"),
        relicCount: items.filter((it) => it.kind === "relic").length
      };
    })
  };
}

/**
 * 下一层能达成的记忆 id，或 null。
 * m1 = 下一层是暗河；m2 = 下一层是井底；m3 = 踏上井台时本趟已带过两枚灯芯。
 * 已想起的、或没有下一层时返回 null。
 * @param {object} trip TripState
 * @param {object} save SaveData
 * @returns {"m1"|"m2"|"m3"|null}
 */
export function nextMemory(trip, save) {
  if (!trip) return null;
  const levelIndex = typeof trip.levelIndex === "number" ? trip.levelIndex : 0;
  const nextLevel = levelIndex + 1;
  if (nextLevel > BOTTOM_LEVEL) return null;
  const recalled = save && save.memories ? save.memories : {};
  if (nextLevel === 1 && !recalled.m1) return "m1";
  if (nextLevel === 2 && !recalled.m2) return "m2";
  const wicksThisTrip = typeof trip.wicksThisTrip === "number" ? trip.wicksThisTrip : 0;
  if (wicksThisTrip >= 2 && !recalled.m3) return "m3";
  return null;
}

/**
 * 看前路前后的油量预览，供两段式确认用。
 * @param {object} trip TripState
 * @param {object|null} nextPlan
 * @returns {{ oilAfter: number, need: number, marginAfter: number }}
 */
export function scoutPreview(trip, nextPlan) {
  const rooms = roomsOf(nextPlan);
  const need = rooms ? rooms.length : 0;
  const oil = trip && typeof trip.oil === "number" ? trip.oil : 0;
  const oilAfter = Math.max(0, oil + OIL_SCOUT);
  return { oilAfter, need, marginAfter: oilAfter - need };
}

/**
 * 井台界面数据（18.4 的逻辑部分）。
 * @param {object} trip TripState
 * @param {object} save SaveData
 * @param {object|null} nextPlan 下一层的 { levelIndex, hasWick, rooms }；井底井台传 null
 * @returns {{
 *   levelName: string,
 *   oil: number, need: number, have: number, margin: number,
 *   lines: Array<{ key: string, text: string }>,
 *   memoryIcons: Array<{ id: string, recalled: boolean, availableNext: boolean }>,
 *   options: Array<{ id: string, label: string, sub: string, enabled: boolean }>,
 *   scoutFacts: null | { rooms: Array<{ type, wake, hasTool, relicCount }> }
 * }}
 */
export function platformView(trip, save, nextPlan) {
  const levelIndex = trip && typeof trip.levelIndex === "number" ? trip.levelIndex : 0;
  const levelName = LEVEL_NAMES[levelIndex] || LEVEL_NAMES[0];
  const oil = trip && typeof trip.oil === "number" ? trip.oil : 0;
  const memories = save && save.memories ? save.memories : {};
  const memoryIcons = MEMORY_IDS.map((id) => ({ id, recalled: !!memories[id], availableNext: false }));

  const rooms = roomsOf(nextPlan);

  // —— 井底井台：没有下一层（nextPlan === null）——
  if (!rooms) {
    return {
      levelName,
      oil,
      need: 0,
      have: oil,
      margin: oil,
      lines: [
        { key: "margin", text: pickLine("platform_margin", { bottom: true }) },
        { key: "premonition", text: "" },
        { key: "memory", text: "" }
      ],
      memoryIcons,
      options: [
        { id: "return", label: "回井", sub: "带走全部，本趟结束", enabled: true }
      ],
      scoutFacts: null
    };
  }

  // —— 有下一层 ——
  const need = rooms.length;
  const have = oil;
  const margin = have - need;

  // ① 余量句
  const marginText = pickLine("platform_margin", { margin });

  // ② 预感句：下一层灯芯房会醒成什么
  const hasWick = nextPlan.hasWick !== false;
  let premonitionText;
  if (!hasWick) {
    premonitionText = pickLine("platform_premonition", { hasWick: false });
  } else {
    const wake = wakeOf(nextPlan);
    premonitionText = pickLine("platform_premonition", wake ? { wake } : {});
  }

  // ③ 记忆提示句：下一层有没有它想记起的事
  const nextMem = nextMemory(trip, save);
  const memoryText = nextMem ? pickLine("platform_memory", { memory: nextMem }) : "";
  for (const icon of memoryIcons) {
    icon.availableNext = !!nextMem && icon.id === nextMem && !icon.recalled;
  }

  // 选项
  const scoutOk = canScout(trip, nextPlan);
  let descendSub = DESCEND_SUB_DEFAULT;
  if (margin === 0) descendSub = need === 1 ? DESCEND_SUB_TIGHT_ONE : DESCEND_SUB_TIGHT;
  const scoutSub = scoutOk ? SCOUT_SUB_OK : pickLine("scout_rejected");

  return {
    levelName,
    oil,
    need,
    have,
    margin,
    lines: [
      { key: "margin", text: marginText },
      { key: "premonition", text: premonitionText },
      { key: "memory", text: memoryText }
    ],
    memoryIcons,
    options: [
      { id: "return", label: "回井", sub: "带走全部，本趟结束", enabled: true },
      { id: "descend", label: "继续下潜（摸黑）", sub: descendSub, enabled: true },
      { id: "scout", label: "看前路再下潜", sub: scoutSub, enabled: scoutOk }
    ],
    scoutFacts: trip.scouted === true ? scoutFacts(nextPlan) : null
  };
}
