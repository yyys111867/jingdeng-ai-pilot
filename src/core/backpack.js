// 背篓与灯匣的格子规则（设计 18.2：背篓是栈，不能换位）。
// 这里只提供栈操作，不提供排序、两格交换或「把某件提到顶上」的接口。
import { PACK_SLOTS } from "./constants.js";
import { fitsInBox } from "./items.js";

/** 背篓已占格数：每件按 size 累加。 */
export function usedSlots(pack) {
  let n = 0;
  if (!Array.isArray(pack)) return 0;
  for (const item of pack) {
    if (item && typeof item.size === "number") n += item.size;
  }
  return n;
}

/** 还能不能放进这件东西。 */
export function canAdd(pack, item) {
  if (!item || typeof item.size !== "number") return false;
  return usedSlots(pack) + item.size <= PACK_SLOTS;
}

/** 压到背篓顶（数组末尾）；放不下返回 null，否则返回新数组，不改原数组。 */
export function pushItem(pack, item) {
  const arr = Array.isArray(pack) ? pack : [];
  if (!canAdd(arr, item)) return null;
  return [...arr, item];
}

/** 顶件（数组末尾），空包返回 null。 */
export function topItem(pack) {
  if (!Array.isArray(pack) || pack.length === 0) return null;
  return pack[pack.length - 1];
}

/** 取出任意一格，上面的件自然下落（数组后续元素前移）；返回 { pack, item }。 */
export function removeAt(pack, index) {
  const arr = Array.isArray(pack) ? pack.slice() : [];
  if (!Number.isInteger(index) || index < 0 || index >= arr.length) {
    return { pack: arr, item: null };
  }
  const item = arr[index];
  arr.splice(index, 1);
  return { pack: arr, item };
}

/** 危险拿走顶件；返回 { pack, item }，空包 item 为 null。 */
export function takeTop(pack) {
  const arr = Array.isArray(pack) ? pack.slice() : [];
  if (arr.length === 0) return { pack: arr, item: null };
  const item = arr.pop();
  return { pack: arr, item };
}

/**
 * 选中格与灯匣互换。
 * - 灯匣为空：选中件放入灯匣，背篓去掉该件。
 * - 灯匣非空：选中件放入灯匣，灯匣原来的件压到背篓顶。
 * - 选中件放不进灯匣（灯芯 / 大件，fitsInBox 为假）或下标无效时返回 null。
 * 返回 { pack, box, put, took }，其中 put 为放入灯匣的件，took 为从灯匣取出的件（空匣为 null）。
 */
export function swapWithBox(pack, index, box) {
  const arr = Array.isArray(pack) ? pack.slice() : [];
  if (!Number.isInteger(index) || index < 0 || index >= arr.length) return null;
  const put = arr[index];
  if (!fitsInBox(put)) return null;
  const took = box || null;
  const next = arr.slice();
  next.splice(index, 1);
  if (took) {
    // 灯匣里原有的件压到背篓顶；防御性检查它仍能装进背篓与灯匣。
    if (!fitsInBox(took)) return null;
    if (usedSlots(next) + took.size > PACK_SLOTS) return null;
    next.push(took);
  }
  return { pack: next, box: put, put, took };
}

/**
 * 背篓内容变化后，选中格回到顶件（下标 clamp 到合法范围：空包为 0，非空为末尾下标）。
 * selected 参数保留契约签名，用于调用方传递旧选中格。
 */
export function reindexSelection(pack, selected) { // eslint-disable-line no-unused-vars
  const len = Array.isArray(pack) ? pack.length : 0;
  if (len === 0) return 0;
  const top = len - 1;
  return Math.min(Math.max(top, 0), Math.max(0, PACK_SLOTS - 1));
}
