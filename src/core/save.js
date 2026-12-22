// 跨趟存档：默认值、序列化、以及由外部注入存储适配器的仓库。
// 规则层不直接接触任何浏览器存储，存储介质由 adapter 注入。
import { LEVEL_COUNT, MEMORY_IDS } from "./constants.js";
import { ITEMS, makeItem } from "./items.js";

const STORE_KEY = "jingdeng_save_v1";

/** 全新存档（灯灵名字默认「阿灯」）。 */
export function defaultSave() {
  const memories = {};
  for (const id of MEMORY_IDS) memories[id] = false;
  return {
    version: 1,
    spiritName: "阿灯",
    spiritMood: "calm",
    memories,
    shelf: {},
    wickDelivered: new Array(LEVEL_COUNT).fill(false),
    box: null,
    keybinds: {},
    settings: { spiritFreq: "normal", tutorial: true, muted: false },
    stats: { trips: 0, failures: 0, lastFailReason: null }
  };
}

/** SaveData -> JSON 字符串。 */
export function serialize(save) {
  return JSON.stringify(save);
}

/** JSON 字符串 -> SaveData；坏数据一律返回 defaultSave()。 */
export function deserialize(text) {
  let raw;
  try {
    raw = JSON.parse(text);
  } catch {
    return defaultSave();
  }
  if (!raw || typeof raw !== "object" || Array.isArray(raw)) return defaultSave();
  if (raw.version !== 1) return defaultSave();

  const out = defaultSave();

  if (typeof raw.spiritName === "string" && raw.spiritName.length > 0) {
    out.spiritName = raw.spiritName;
  }
  if (raw.spiritMood === "calm" || raw.spiritMood === "wary" || raw.spiritMood === "glad") {
    out.spiritMood = raw.spiritMood;
  }
  if (raw.memories && typeof raw.memories === "object" && !Array.isArray(raw.memories)) {
    for (const id of MEMORY_IDS) out.memories[id] = raw.memories[id] === true;
  }
  if (raw.shelf && typeof raw.shelf === "object" && !Array.isArray(raw.shelf)) {
    for (const [id, val] of Object.entries(raw.shelf)) {
      if (val === true && ITEMS[id]) out.shelf[id] = true;
    }
  }
  if (Array.isArray(raw.wickDelivered)) {
    for (let i = 0; i < LEVEL_COUNT; i++) {
      out.wickDelivered[i] = raw.wickDelivered[i] === true;
    }
  }
  if (raw.box && typeof raw.box === "object" && typeof raw.box.id === "string" && ITEMS[raw.box.id]) {
    out.box = makeItem(raw.box.id);
  }
  if (raw.keybinds && typeof raw.keybinds === "object" && !Array.isArray(raw.keybinds)) {
    for (const [action, key] of Object.entries(raw.keybinds)) {
      if (typeof key === "string") out.keybinds[action] = key;
    }
  }
  if (raw.settings && typeof raw.settings === "object" && !Array.isArray(raw.settings)) {
    const s = raw.settings;
    if (s.spiritFreq === "quiet" || s.spiritFreq === "normal" || s.spiritFreq === "chatty") {
      out.settings.spiritFreq = s.spiritFreq;
    }
    if (typeof s.tutorial === "boolean") out.settings.tutorial = s.tutorial;
    if (typeof s.muted === "boolean") out.settings.muted = s.muted;
  }
  if (raw.stats && typeof raw.stats === "object" && !Array.isArray(raw.stats)) {
    const st = raw.stats;
    if (Number.isFinite(st.trips)) out.stats.trips = st.trips;
    if (Number.isFinite(st.failures)) out.stats.failures = st.failures;
    if (typeof st.lastFailReason === "string") out.stats.lastFailReason = st.lastFailReason;
  }
  return out;
}

/**
 * 用外部注入的 adapter 创建存档仓库。
 * adapter = { getItem(key), setItem(key, text) }；返回 { load(), save(data) }。
 */
export function createStore(adapter) {
  if (!adapter || typeof adapter.getItem !== "function" || typeof adapter.setItem !== "function") {
    throw new Error("createStore 需要 { getItem, setItem } 适配器");
  }
  return {
    load() {
      let text = null;
      try {
        text = adapter.getItem(STORE_KEY);
      } catch {
        return defaultSave();
      }
      if (text === null || text === undefined || text === "") return defaultSave();
      return deserialize(text);
    },
    save(data) {
      const text = serialize(data);
      adapter.setItem(STORE_KEY, text);
      return data;
    }
  };
}
