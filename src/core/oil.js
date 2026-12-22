// 灯油与光圈（设计 5.1）。只改传入的 trip，不读时钟、不碰任何外部状态。
import { OIL_MAX, LIGHT_RADIUS } from "./constants.js";

// 往 trip.log 推一条事件；t 取已记录条数，作为确定性的逻辑序号。
function record(trip, event, detail) {
  if (!Array.isArray(trip.log)) trip.log = [];
  const entry = { t: trip.log.length, event };
  if (detail !== undefined) entry.detail = detail;
  trip.log.push(entry);
  return entry;
}

/**
 * 减灯油：减到 0 为止（不会为负）。
 * 降到 1 时记 oil_low，降到 0 时记 oil_out。reason 由调用方传入，用于语义标注。
 * 返回剩余灯油。
 */
export function spendOil(trip, n, reason) { // eslint-disable-line no-unused-vars
  const before = typeof trip.oil === "number" ? trip.oil : 0;
  const amount = Number.isFinite(n) && n > 0 ? n : 0;
  const after = Math.max(0, before - amount);
  trip.oil = after;
  if (after === 0 && before > 0) {
    record(trip, "oil_out");
  } else if (after === 1 && before > 1) {
    record(trip, "oil_low", { oil: after });
  }
  return trip.oil;
}

/** 加灯油：不超过 OIL_MAX。返回加完后的灯油。 */
export function addOil(trip, n, reason) { // eslint-disable-line no-unused-vars
  const before = typeof trip.oil === "number" ? trip.oil : 0;
  const amount = Number.isFinite(n) && n > 0 ? n : 0;
  trip.oil = Math.min(OIL_MAX, before + amount);
  return trip.oil;
}

/**
 * 光圈档位：5–4 大 / 3–2 中 / 1 小（0 时灯灭，仍归入 small 档）。
 * 门槛由 OIL_MAX 推出：大档 >= OIL_MAX-1，中档 >= OIL_MAX-3。
 */
export function lightTier(oil) {
  const v = typeof oil === "number" ? oil : 0;
  if (v >= OIL_MAX - 1) return "large";
  if (v >= OIL_MAX - 3) return "mid";
  return "small";
}

/**
 * 光圈半径（格）。风屋降一档；掩灯固定 1.5 格（掩灯时不再受风屋影响）。
 */
export function lightRadius(oil, opts = {}) {
  const { wind = false, veiled = false } = opts || {};
  if (veiled) return LIGHT_RADIUS.veiled;
  let tier = lightTier(oil);
  if (wind) {
    if (tier === "large") tier = "mid";
    else if (tier === "mid") tier = "small";
  }
  return LIGHT_RADIUS[tier];
}
