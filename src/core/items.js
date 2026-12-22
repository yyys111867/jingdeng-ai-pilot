// 《井灯》物品表。切片只用 4 件旧物 + 油壶 + 2 枚灯芯（设计文档 12.1），
// 但这里把 12 件旧物都列出来（名字是占位，见第 9、15 节），以后补内容不用改结构。

export const KIND = { RELIC: "relic", TOOL: "tool", WICK: "wick" };

/**
 * @typedef {Object} ItemDef
 * @property {string} id
 * @property {string} name
 * @property {"relic"|"tool"|"wick"} kind
 * @property {number} size      占格：1 或 2
 * @property {string} [group]   旧物分组：tea / sewing / toy
 * @property {number} [level]   所属层：0 浅井 / 1 暗河 / 2 井底
 * @property {number} [oil]     用具：使用后灯油变化
 * @property {boolean} inSlice  首版切片是否出现
 */

/** @type {Record<string, ItemDef>} */
export const ITEMS = {
  // —— 茶具组 ——
  cup_half:   { id: "cup_half",   name: "半只杯子", kind: KIND.RELIC, size: 1, group: "tea", level: 0, inSlice: true },
  saucer:     { id: "saucer",     name: "茶碟",     kind: KIND.RELIC, size: 1, group: "tea", level: 0, inSlice: true },
  tea_tin:    { id: "tea_tin",    name: "锡茶壶",   kind: KIND.RELIC, size: 2, group: "tea", level: 1, inSlice: false },
  tray_wood:  { id: "tray_wood",  name: "木托盘",   kind: KIND.RELIC, size: 2, group: "tea", level: 2, inSlice: true },
  // —— 针线组 ——
  spool:      { id: "spool",      name: "线轴",     kind: KIND.RELIC, size: 1, group: "sewing", level: 0, inSlice: true },
  thimble:    { id: "thimble",    name: "顶针",     kind: KIND.RELIC, size: 1, group: "sewing", level: 0, inSlice: false },
  scissors:   { id: "scissors",   name: "裁缝剪",   kind: KIND.RELIC, size: 1, group: "sewing", level: 1, inSlice: false },
  sewing_box: { id: "sewing_box", name: "针线盒",   kind: KIND.RELIC, size: 1, group: "sewing", level: 2, inSlice: false },
  // —— 玩物组 ——
  rattle:     { id: "rattle",     name: "拨浪鼓",   kind: KIND.RELIC, size: 1, group: "toy", level: 1, inSlice: false },
  whistle:    { id: "whistle",    name: "竹哨",     kind: KIND.RELIC, size: 1, group: "toy", level: 1, inSlice: false },
  kite:       { id: "kite",       name: "纸鸢",     kind: KIND.RELIC, size: 1, group: "toy", level: 2, inSlice: false },
  horse:      { id: "horse",      name: "小木马",   kind: KIND.RELIC, size: 2, group: "toy", level: 2, inSlice: false },
  // —— 用具（切片只做油壶）——
  oil_pot:    { id: "oil_pot",    name: "油壶",     kind: KIND.TOOL,  size: 1, oil: 2, inSlice: true },
  // —— 灯芯（每层 1 枚，占 2 格，装不进灯匣）——
  wick_0:     { id: "wick_0",     name: "浅井灯芯", kind: KIND.WICK,  size: 2, level: 0, inSlice: true },
  wick_1:     { id: "wick_1",     name: "暗河灯芯", kind: KIND.WICK,  size: 2, level: 1, inSlice: true },
  wick_2:     { id: "wick_2",     name: "井底灯芯", kind: KIND.WICK,  size: 2, level: 2, inSlice: false }
};

/** 失物架分组（12 件，3 组）。 */
export const SHELF_GROUPS = {
  tea: ["cup_half", "saucer", "tea_tin", "tray_wood"],
  sewing: ["spool", "thimble", "scissors", "sewing_box"],
  toy: ["rattle", "whistle", "kite", "horse"]
};

/** 切片里每层会出现的旧物（未入架的才会刷）。 */
export const SLICE_RELICS_BY_LEVEL = [
  ["cup_half", "saucer"],
  ["spool"],
  ["tray_wood"]
];

/** 切片里每层的灯芯 id；井底占位没有灯芯。 */
export const SLICE_WICK_BY_LEVEL = ["wick_0", "wick_1", null];

/**
 * 生成一件物品实例。实例是普通对象，可序列化。
 * @param {string} id
 * @returns {{id:string,name:string,kind:string,size:number,group?:string,level?:number,oil?:number}}
 */
export function makeItem(id) {
  const def = ITEMS[id];
  if (!def) throw new Error("未知物品 id: " + id);
  return { id: def.id, name: def.name, kind: def.kind, size: def.size };
}

export function isRelic(item) { return !!item && item.kind === KIND.RELIC; }
export function isTool(item) { return !!item && item.kind === KIND.TOOL; }
export function isWick(item) { return !!item && item.kind === KIND.WICK; }
export function isHeavy(item) { return !!item && item.size >= 2; }

/** 背篓里的大件数量（每件 -10% 移动与爬梯）。 */
export function heavyCount(pack) {
  let n = 0;
  for (const it of pack) if (isHeavy(it)) n++;
  return n;
}

/** 灯匣只装小件：灯芯和大旧物装不进去。 */
export function fitsInBox(item) {
  return !!item && item.size === 1 && item.kind !== KIND.WICK;
}
