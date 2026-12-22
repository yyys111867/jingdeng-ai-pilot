// 第一趟引导（契约第 4 节；设计文档 12.2 的 12 条提示点）。
// 每个点是「一个触发 + 一句灯灵的话 + 一处 HUD 高亮」，本地固定、只触发一次，可在设置里关掉。
// 触发名统一用契约第 8 节的事件 key（见 spirit.js 的 EVENT_KEYS）。

/**
 * 12 条首趟引导。line 照抄设计文档 12.2 表（占位，定稿归入第 15 节）。
 * hudHighlight 是表现层的高亮目标名，由渲染层解释。
 */
export const TUTORIAL_STEPS = [
  { id: "t01", trigger: "depart",    line: "灯油五格。每进一间房，耗一格。",                               hudHighlight: "oil",        once: true },
  { id: "t02", trigger: "pick_up",   line: "背篓四格。放进去就占一格。",                                   hudHighlight: "pack",       once: true },
  { id: "t03", trigger: "tool_found",line: "油壶用了就没了。放在灯匣里，下一趟还在。",                     hudHighlight: "box",        once: true },
  { id: "t04", trigger: "box_open",  line: "灯匣只装得下小件，跨趟不丢。灯芯太大，我记不住。",             hudHighlight: "box",        once: true },
  { id: "t05", trigger: "room_exit", line: "过了这扇门就回不去了。没拿的东西不会跟来。",                   hudHighlight: "room_exit",  once: true },
  { id: "t06", trigger: "rock_seen", line: "被砸到，灯油少一格，背篓最上面那件会掉。灯匣里的碰不到。",     hudHighlight: "pack_top",   once: true },
  { id: "t07", trigger: "dark_hint", line: "这屋暗处好像还有东西。灯再亮点就看得见。",                     hudHighlight: "light",      once: true },
  { id: "t08", trigger: "wick_taken",line: "拿到灯芯，这间房就醒了。",                                     hudHighlight: "exit_door",  once: true },
  { id: "t09", trigger: "platform",  line: "井台补两格。下一层三间房，要三格。",                           hudHighlight: "oil_margin", once: true },
  { id: "t10", trigger: "choose",    line: "回井，带走全部。继续，带着现在的背篓再下一层。",               hudHighlight: "options",    once: true },
  { id: "t11", trigger: "descend",   line: "看前路花一格油。看完就下，回不了头。",                         hudHighlight: "scout",      once: true },
  { id: "t12", trigger: "fail",      line: "井忘了这一趟。灯匣里的东西，我带回来了。",                     hudHighlight: "box",        once: true }
];

/**
 * 返回匹配该触发的引导步骤（可能为空数组）。
 * @param {string} trigger 事件 key
 * @returns {Array<object>}
 */
export function tutorialFor(trigger) {
  return TUTORIAL_STEPS.filter((step) => step.trigger === trigger);
}

/**
 * 按存档设置与「只触发一次」返回该说的步骤，或 null。
 * 规则：
 * - save.settings.tutorial 必须为 true（设置里可关掉引导）；
 * - 只在第一趟（save.stats.trips === 0，即还没成功回井过一次）出引导；
 * - 每条引导在一趟内只出一次：说过的 id 记在 trip.tutorialShown（运行时数组）；
 * - 返回步骤的同时把它记为已说。
 * @param {object} trip TripState
 * @param {object} save SaveData
 * @param {string} trigger 事件 key
 * @returns {object|null}
 */
export function nextTutorial(trip, save, trigger) {
  if (!save || !save.settings || save.settings.tutorial !== true) return null;
  const trips = save.stats && typeof save.stats.trips === "number" ? save.stats.trips : 0;
  if (trips > 0) return null;
  if (!trip || typeof trip !== "object") return null;
  const steps = tutorialFor(trigger);
  if (steps.length === 0) return null;
  if (!Array.isArray(trip.tutorialShown)) trip.tutorialShown = [];
  for (const step of steps) {
    if (step.once && trip.tutorialShown.includes(step.id)) continue;
    if (step.once) trip.tutorialShown.push(step.id);
    return step;
  }
  return null;
}
