// C 组测试：灯灵预设台词、首趟引导、井台逻辑（契约第 4、8 节；设计文档 12.2、18.4）。
import test from "node:test";
import assert from "node:assert/strict";

import { LINES, pickLine, createPresetVoice, EVENT_KEYS } from "../src/core/spirit.js";
import { TUTORIAL_STEPS, tutorialFor, nextTutorial } from "../src/core/tutorial.js";
import { platformView, scoutFacts, nextMemory, scoutPreview } from "../src/core/platform.js";
import { ITEMS, KIND, makeItem } from "../src/core/items.js";
import { MEMORY_IDS } from "../src/core/constants.js";
import { makeRng } from "../src/core/rng.js";

// —— 契约第 8 节的 24 个事件 key（独立抄一份，避免用实现校验实现）——
const CONTRACT_KEYS = [
  "depart", "enter_room", "room_exit", "pick_up", "tool_found", "box_open", "box_swap",
  "rock_seen", "rock_hit", "shadow_touch", "dark_hint", "wick_taken", "platform", "choose",
  "scout", "descend", "oil_low", "oil_out", "fail", "return_hub", "wick_delivered", "memory",
  "shelf_add", "group_done"
];
const PLATFORM_KEYS = ["platform_margin", "platform_premonition", "platform_memory", "platform_choose", "scout_rejected"];

const HAN = /[\u4e00-\u9fff]/g;
function hanCount(s) {
  const m = String(s).match(HAN);
  return m ? m.length : 0;
}

// —— 测试夹具 ——
function pickup(item, over = {}) {
  return { item, tx: 0, ty: 0, hidden: false, taken: false, ...over };
}
function room(type, wake = null, pickups = []) {
  return { type, wake, levelIndex: 0, index: 0, layoutId: "test", w: 40, h: 22, tiles: [], spawn: { tx: 1, ty: 1 }, exit: { tx: 2, ty: 2 }, pickups, wick: null, drops: [], rockLanes: [], water: null, awake: false, elapsed: 0 };
}
function makeTrip(over = {}) {
  return {
    seed: 7, phase: "platform", levelIndex: 0, roomIndex: 2, oil: 4, pack: [], selected: 0,
    box: null, streak: 0, wicksThisTrip: 0, room: null, scouted: false, lostItems: [], result: null, log: [],
    ...over
  };
}
function makeSave(over = {}) {
  const { memories, settings, stats, ...rest } = over;
  return {
    version: 1, spiritName: "阿灯", spiritMood: "calm",
    memories: { m1: false, m2: false, m3: false, ...(memories || {}) },
    shelf: {}, wickDelivered: [false, false, false], box: null, keybinds: {},
    settings: { spiritFreq: "normal", tutorial: true, muted: false, ...(settings || {}) },
    stats: { trips: 0, failures: 0, lastFailReason: null, ...(stats || {}) },
    ...rest
  };
}
// 浅井的下一层：暗河（旧物屋 + 水屋 + 灯芯房·醒水）
function planDark(over = {}) {
  return {
    levelIndex: 1, hasWick: true,
    rooms: [
      room("relic", null, [pickup(makeItem("spool")), pickup(makeItem("oil_pot"))]),
      room("water", null, []),
      room("wick", "water", [])
    ],
    ...over
  };
}
// 暗河的下一层：井底占位（1 间旧物屋，无灯芯）
function planBottom(over = {}) {
  return { levelIndex: 2, hasWick: false, rooms: [room("relic", null, [pickup(makeItem("tray_wood"))])], ...over };
}

// ============ spirit.js ============

test("EVENT_KEYS 覆盖契约第 8 节全部 24 个事件 key 与 5 个井台专用 key，且无重复", () => {
  for (const k of CONTRACT_KEYS) assert.ok(EVENT_KEYS.includes(k), "EVENT_KEYS 缺 " + k);
  for (const k of PLATFORM_KEYS) assert.ok(EVENT_KEYS.includes(k), "EVENT_KEYS 缺 " + k);
  assert.equal(new Set(EVENT_KEYS).size, EVENT_KEYS.length);
  assert.equal(EVENT_KEYS.length, CONTRACT_KEYS.length + PLATFORM_KEYS.length);
});

test("LINES 为每个契约事件 key 和井台专用 key 提供非空台词数组", () => {
  for (const k of EVENT_KEYS) {
    assert.ok(Array.isArray(LINES[k]), "LINES 缺 key: " + k);
    assert.ok(LINES[k].length >= 1, "LINES[" + k + "] 为空");
    for (const line of LINES[k]) {
      assert.equal(typeof line, "string");
      assert.ok(line.trim().length > 0, "LINES[" + k + "] 有空句");
    }
  }
});

test("LINES 每句台词不超过 24 个汉字（含所有子 key）", () => {
  let total = 0;
  for (const [key, arr] of Object.entries(LINES)) {
    assert.ok(Array.isArray(arr) && arr.length > 0, "LINES[" + key + "] 应为非空数组");
    for (const line of arr) {
      total++;
      assert.ok(hanCount(line) <= 24, "超过 24 字: " + key + " -> " + line + " (" + hanCount(line) + ")");
      assert.ok(line.length <= 26, "总长度异常: " + key + " -> " + line);
    }
  }
  assert.ok(total > 60, "台词总数过少: " + total);
});

test("五种醒法各有一句预感句，且井台醒法 key 与设计文档一致", () => {
  for (const wake of ["rock", "water", "wind", "shadow", "root"]) {
    assert.ok(Array.isArray(LINES["wake_" + wake]) && LINES["wake_" + wake].length >= 1, "缺 wake_" + wake);
    const line = pickLine("platform_premonition", { wake });
    assert.equal(line, LINES["wake_" + wake][0]);
  }
  assert.equal(pickLine("platform_premonition", { hasWick: false }), "下面的灯芯已经拿走了，那间房不会再醒。");
  assert.equal(pickLine("platform_premonition", { wake: "unknown" }), LINES.platform_premonition[0]);
});

test("12 件旧物各有一句拾到台词，并带 items.js 的中文名", () => {
  const relicIds = Object.values(ITEMS).filter((d) => d.kind === KIND.RELIC).map((d) => d.id);
  assert.equal(relicIds.length, 12);
  for (const id of relicIds) {
    const key = "relic_pick_" + id;
    assert.ok(Array.isArray(LINES[key]) && LINES[key].length === 1, "缺 " + key);
    assert.ok(LINES[key][0].includes(ITEMS[id].name), key + " 未包含中文名 " + ITEMS[id].name);
    assert.equal(pickLine("pick_up", { item: makeItem(id) }), LINES[key][0]);
  }
  // 用具走 tool_found，未知物品回落到 pick_up
  assert.equal(pickLine("pick_up", { item: makeItem("oil_pot") }), LINES.tool_found[0]);
  assert.equal(pickLine("pick_up", { item: { id: "x", kind: "wick", name: "x", size: 2 } }), LINES.pick_up[0]);
});

test("pickLine：未知 key / 非法参数返回 null，无 rng 时取第一句，有 rng 时落在表内", () => {
  assert.equal(pickLine("no_such_key", {}, makeRng(1)), null);
  assert.equal(pickLine(null), null);
  assert.equal(pickLine("depart"), LINES.depart[0]);
  const rng = makeRng(123);
  for (let i = 0; i < 20; i++) {
    assert.ok(LINES.depart.includes(pickLine("depart", {}, rng)));
  }
  // 余量句按 margin 符号选档
  assert.equal(pickLine("platform_margin", { margin: 2 }), LINES.platform_margin[0]);
  assert.equal(pickLine("platform_margin", { margin: 0 }), LINES.platform_margin[1]);
  assert.equal(pickLine("platform_margin", { margin: -1 }), LINES.platform_margin[2]);
  assert.equal(pickLine("platform_margin", { bottom: true }), "到井底了，这趟只能回井。");
  // 记忆提示：有记忆出句，无记忆空字符串
  assert.equal(pickLine("platform_memory", { memory: "m1" }), LINES.platform_memory[0]);
  assert.equal(pickLine("platform_memory", { memory: null }), "");
  // 失败原因 / 记忆 id / 组 子 key
  for (const reason of ["oil_out", "water", "rock_out", "wind"]) {
    assert.equal(pickLine("fail", { reason }), LINES["fail_" + reason][0]);
  }
  assert.equal(pickLine("fail", { reason: "unknown" }), LINES.fail[0]);
  for (const id of MEMORY_IDS) assert.equal(pickLine("memory", { id }), LINES["memory_" + id][0]);
  for (const g of ["tea", "sewing", "toy"]) assert.equal(pickLine("group_done", { group: g }), LINES["group_done_" + g][0]);
  assert.equal(pickLine("group_done", {}), LINES.group_done[0]);
  // 看前路被拒
  assert.equal(pickLine("scout_rejected"), "火不够亮，看不清下面。");
  assert.equal(pickLine("scout", { rejected: true }), "火不够亮，看不清下面。");
  assert.equal(pickLine("scout", { rejected: false }), LINES.scout[0]);
  // 井影拿走的固定台词（18.5）
  assert.ok(LINES.shadow_touch.includes("它拿走了……井会替你收着的。"));
});

test("createPresetVoice：永远返回预设台词，三档频率只影响闲聊间隔，不影响大变动", () => {
  const voice = createPresetVoice(makeRng(42));
  assert.equal(typeof voice.say, "function");
  // 字符串与对象两种摘要形式
  assert.ok(LINES.depart.includes(voice.say("depart")));
  assert.ok(LINES.wick_taken.includes(voice.say({ event: "wick_taken" })));
  assert.equal(voice.say({ event: "platform_margin", ctx: { margin: 0 } }), LINES.platform_margin[1]);
  assert.equal(voice.say({ event: "platform_memory", ctx: { memory: null } }), "");
  assert.equal(voice.say({ event: "no_such_key" }), null);
  assert.equal(voice.say(null), null);

  // 大变动：quiet 档、刚说过话也照说
  for (const freq of ["quiet", "normal", "chatty"]) {
    const line = voice.say({ event: "wick_taken", freq, sinceLastChat: 0 });
    assert.ok(LINES.wick_taken.includes(line));
  }

  // 闲聊：安静 25 秒 / 正常 20 秒 / 话痨 15 秒
  assert.equal(voice.say({ event: "chat", freq: "quiet", sinceLastChat: 24 }), null);
  assert.ok(LINES.chat.includes(voice.say({ event: "chat", freq: "quiet", sinceLastChat: 25 })));
  assert.equal(voice.say({ event: "chat", freq: "normal", sinceLastChat: 19 }), null);
  assert.ok(LINES.chat.includes(voice.say({ event: "chat", freq: "normal", sinceLastChat: 20 })));
  assert.equal(voice.say({ event: "chat", freq: "chatty", sinceLastChat: 14 }), null);
  assert.ok(LINES.chat.includes(voice.say({ event: "chat", freq: "chatty", sinceLastChat: 15 })));
  // 未知频率按 normal 处理
  assert.equal(voice.say({ event: "chat", freq: "weird", sinceLastChat: 19 }), null);
  // 不带 sinceLastChat 时直接出闲聊
  assert.ok(LINES.chat.includes(voice.say({ event: "chat" })));

  // 不传 rng 也能工作（内部固定种子）
  const plain = createPresetVoice();
  assert.ok(LINES.chat.includes(plain.say({ event: "chat" })));
});

// ============ tutorial.js ============

test("TUTORIAL_STEPS：12 条齐全，字段完整，trigger 合法且按 12.2 表覆盖首趟流程", () => {
  assert.equal(TUTORIAL_STEPS.length, 12);
  assert.equal(new Set(TUTORIAL_STEPS.map((s) => s.id)).size, 12);
  for (const step of TUTORIAL_STEPS) {
    assert.equal(typeof step.id, "string");
    assert.ok(EVENT_KEYS.includes(step.trigger), "非法 trigger: " + step.trigger);
    assert.equal(typeof step.line, "string");
    assert.ok(step.line.trim().length > 0, step.id + " 台词为空");
    assert.equal(typeof step.hudHighlight, "string");
    assert.ok(step.hudHighlight.trim().length > 0, step.id + " 缺 HUD 高亮");
    assert.equal(step.once, true, step.id + " 必须 once: true");
  }
  const triggers = TUTORIAL_STEPS.map((s) => s.trigger);
  assert.deepEqual(triggers, [
    "depart", "pick_up", "tool_found", "box_open", "room_exit", "rock_seen",
    "dark_hint", "wick_taken", "platform", "choose", "descend", "fail"
  ]);
  // 台词照设计文档 12.2 表（选首条、末条与含 2 句的条目校对）
  assert.equal(TUTORIAL_STEPS[0].line, "灯油五格。每进一间房，耗一格。");
  assert.equal(TUTORIAL_STEPS[0].hudHighlight, "oil");
  assert.equal(TUTORIAL_STEPS[3].line, "灯匣只装得下小件，跨趟不丢。灯芯太大，我记不住。");
  assert.equal(TUTORIAL_STEPS[5].line, "被砸到，灯油少一格，背篓最上面那件会掉。灯匣里的碰不到。");
  assert.equal(TUTORIAL_STEPS[11].line, "井忘了这一趟。灯匣里的东西，我带回来了。");
});

test("tutorialFor：返回匹配触发器的步骤数组，无匹配返回空数组", () => {
  const dep = tutorialFor("depart");
  assert.equal(dep.length, 1);
  assert.equal(dep[0].id, "t01");
  assert.deepEqual(tutorialFor("no_such_trigger"), []);
});

test("nextTutorial：设置关闭 / 非首趟 / 已说过 / 无此触发器时返回 null，首趟每条只出一次", () => {
  const offSave = makeSave({ settings: { tutorial: false } });
  assert.equal(nextTutorial(makeTrip(), offSave, "depart"), null);

  const save = makeSave();
  const trip = makeTrip({ phase: "room" });
  const first = nextTutorial(trip, save, "depart");
  assert.equal(first.id, "t01");
  // 同一条再触发 → null
  assert.equal(nextTutorial(trip, save, "depart"), null);
  // 其他触发仍可出
  const pickupStep = nextTutorial(trip, save, "pick_up");
  assert.equal(pickupStep.id, "t02");
  // 没有引导的触发器 → null
  assert.equal(nextTutorial(trip, save, "enter_room"), null);
  // 新的一趟（未回井成功，trips 仍为 0）可重新获得该步骤
  const trip2 = makeTrip({ phase: "room" });
  assert.equal(nextTutorial(trip2, save, "depart").id, "t01");
  // 已成功回井过一趟（trips > 0）→ 不再出引导
  const afterTripSave = makeSave({ stats: { trips: 1 } });
  assert.equal(nextTutorial(makeTrip(), afterTripSave, "depart"), null);
  // 关键边界：12 条全部走一遍后，重复触发全部返回 null
  const trip3 = makeTrip({ phase: "room" });
  for (const step of TUTORIAL_STEPS) assert.equal(nextTutorial(trip3, save, step.trigger).id, step.id);
  for (const step of TUTORIAL_STEPS) assert.equal(nextTutorial(trip3, save, step.trigger), null);
});

// ============ platform.js ============

test("platformView：有余量（浅井井台，下一层暗河 3 间，油 4）", () => {
  const trip = makeTrip({ levelIndex: 0, oil: 4 });
  const save = makeSave();
  const view = platformView(trip, save, planDark());

  assert.equal(view.levelName, "浅井");
  assert.equal(view.oil, 4);
  assert.equal(view.need, 3);
  assert.equal(view.have, 4);
  assert.equal(view.margin, 1);

  // 三句话固定顺序：margin / premonition / memory
  assert.deepEqual(view.lines.map((l) => l.key), ["margin", "premonition", "memory"]);
  assert.equal(view.lines[0].text, LINES.platform_margin[0]);
  assert.equal(view.lines[1].text, LINES.wake_water[0]);
  assert.equal(view.lines[2].text, LINES.platform_memory[0]);

  // 记忆图标：只有 m1 下一层可达成
  assert.deepEqual(view.memoryIcons, [
    { id: "m1", recalled: false, availableNext: true },
    { id: "m2", recalled: false, availableNext: false },
    { id: "m3", recalled: false, availableNext: false }
  ]);

  // 三选一正常
  assert.deepEqual(view.options.map((o) => o.id), ["return", "descend", "scout"]);
  assert.deepEqual(view.options[0], { id: "return", label: "回井", sub: "带走全部，本趟结束", enabled: true });
  assert.deepEqual(view.options[1], { id: "descend", label: "继续下潜（摸黑）", sub: "灯油不动，带现在的背篓下去", enabled: true });
  assert.deepEqual(view.options[2], { id: "scout", label: "看前路再下潜", sub: "−1 油，看完就下，回不了头", enabled: true });
  // 未看前路时 scoutFacts 为 null
  assert.equal(view.scoutFacts, null);
});

test("platformView：余量为 0 且无油壶 → 继续可选但副标题换掉，看前路置灰", () => {
  const trip = makeTrip({ levelIndex: 0, oil: 3 });
  const view = platformView(trip, makeSave(), planDark());

  assert.equal(view.need, 3);
  assert.equal(view.have, 3);
  assert.equal(view.margin, 0);
  assert.equal(view.lines[0].text, LINES.platform_margin[1]);
  assert.equal(view.options[1].sub, "油只够走到第三间");
  assert.equal(view.options[1].enabled, true, "余量为 0 时继续下潜仍可选");
  assert.equal(view.options[2].enabled, false);
  assert.equal(view.options[2].sub, "火不够亮，看不清下面。");
});

test("platformView：余量为 0 但背篓里有油壶 → 看前路可用", () => {
  const trip = makeTrip({ levelIndex: 0, oil: 3, pack: [makeItem("cup_half"), makeItem("oil_pot")] });
  const view = platformView(trip, makeSave(), planDark());
  assert.equal(view.margin, 0);
  assert.equal(view.options[2].enabled, true);
  assert.equal(view.options[2].sub, "−1 油，看完就下，回不了头");
});

test("platformView：余量为负 → 余量句取不够档，继续仍可选，看前路不可用", () => {
  const trip = makeTrip({ levelIndex: 0, oil: 1 });
  const view = platformView(trip, makeSave(), planDark());
  assert.equal(view.need, 3);
  assert.equal(view.margin, -2);
  assert.equal(view.lines[0].text, LINES.platform_margin[2]);
  assert.equal(view.options[1].enabled, true);
  assert.equal(view.options[1].sub, "灯油不动，带现在的背篓下去");
  assert.equal(view.options[2].enabled, false);
  assert.equal(view.options[2].sub, "火不够亮，看不清下面。");
});

test("platformView：下一层只有 1 间（井底占位）→ 余量为 0 时副标题换成「那一间」", () => {
  // 暗河井台，油 1，带着两枚灯芯；下一层井底 1 间、无灯芯
  const trip = makeTrip({ levelIndex: 1, oil: 1, wicksThisTrip: 2 });
  const save = makeSave({ memories: { m1: true, m2: false, m3: true } });
  const view = platformView(trip, save, planBottom());

  assert.equal(view.levelName, "暗河");
  assert.equal(view.need, 1);
  assert.equal(view.have, 1);
  assert.equal(view.margin, 0);
  assert.equal(view.lines[0].text, LINES.platform_margin[1]);
  assert.equal(view.lines[1].text, "下面的灯芯已经拿走了，那间房不会再醒。");
  // 下一层是井底 → 记忆二是唯一可达成（m3 已想起）
  assert.equal(view.lines[2].text, LINES.platform_memory[0]);
  assert.deepEqual(view.memoryIcons.map((m) => m.availableNext), [false, true, false]);
  assert.equal(view.options[1].sub, "油只够走到那一间");
  assert.equal(view.options[2].enabled, false);
  assert.equal(view.options[2].sub, "火不够亮，看不清下面。");

  // 同一情形油 2 → 余 1，看前路后剩 1 格刚好够 1 间 → 可用
  const view2 = platformView(makeTrip({ levelIndex: 1, oil: 2, wicksThisTrip: 2 }), save, planBottom());
  assert.equal(view2.margin, 1);
  assert.equal(view2.options[1].sub, "灯油不动，带现在的背篓下去");
  assert.equal(view2.options[2].enabled, true);
  assert.equal(view2.options[2].sub, "−1 油，看完就下，回不了头");
});

test("platformView：nextPlan === null（井底井台）→ need 0、只留回井、专属余量句、scoutFacts 为 null", () => {
  const trip = makeTrip({ levelIndex: 2, oil: 2, scouted: true });
  const save = makeSave({ memories: { m1: true, m2: false, m3: true } });
  const view = platformView(trip, save, null);

  assert.equal(view.levelName, "井底");
  assert.equal(view.oil, 2);
  assert.equal(view.need, 0);
  assert.equal(view.have, 2);
  assert.equal(view.margin, 2);
  assert.deepEqual(view.lines.map((l) => l.key), ["margin", "premonition", "memory"]);
  assert.equal(view.lines[0].text, "到井底了，这趟只能回井。");
  assert.equal(view.lines[1].text, "");
  assert.equal(view.lines[2].text, "");
  assert.equal(view.options.length, 1);
  assert.deepEqual(view.options[0], { id: "return", label: "回井", sub: "带走全部，本趟结束", enabled: true });
  assert.equal(view.scoutFacts, null);
  assert.equal(view.memoryIcons.length, 3);
  for (const icon of view.memoryIcons) {
    assert.equal(icon.availableNext, false);
  }
  // 已想起的图标仍如实反映 recalled
  assert.equal(view.memoryIcons.find((m) => m.id === "m1").recalled, true);
  assert.equal(view.memoryIcons.find((m) => m.id === "m2").recalled, false);
});

test("scoutFacts：正确数出用具与旧物，房间类型与醒法原样带出", () => {
  const plan = {
    levelIndex: 1, hasWick: true,
    rooms: [
      room("relic", null, [pickup(makeItem("spool")), pickup(makeItem("cup_half")), pickup(makeItem("oil_pot"))]),
      room("water", null, []),
      room("wick", "water", [pickup(makeItem("saucer"))])
    ]
  };
  const facts = scoutFacts(plan);
  assert.deepEqual(facts, {
    rooms: [
      { type: "relic", wake: null, hasTool: true, relicCount: 2 },
      { type: "water", wake: null, hasTool: false, relicCount: 0 },
      { type: "wick", wake: "water", hasTool: false, relicCount: 1 }
    ]
  });
  assert.equal(scoutFacts(null), null);
  // 空 pickups / 缺字段不崩
  const odd = { rooms: [{ type: "rock", wake: null }, { type: "relic", pickups: [{ item: makeItem("oil_pot") }, { item: null }] }] };
  assert.deepEqual(scoutFacts(odd).rooms, [
    { type: "rock", wake: null, hasTool: false, relicCount: 0 },
    { type: "relic", wake: null, hasTool: true, relicCount: 0 }
  ]);
});

test("platformView：已看前路（trip.scouted）→ scoutFacts 有事实，看前路不可重复", () => {
  const plan = planDark();
  const trip = makeTrip({ levelIndex: 0, oil: 4, scouted: true });
  const view = platformView(trip, makeSave(), plan);
  assert.deepEqual(view.scoutFacts, scoutFacts(plan));
  assert.deepEqual(view.scoutFacts.rooms[0], { type: "relic", wake: null, hasTool: true, relicCount: 1 });
  assert.equal(view.options.length, 3);
  assert.equal(view.options[2].enabled, false, "看过一次后不能再看");
});

test("nextMemory：四种情形（m1 / m2 / m3 / 已想起或井底返回 null）", () => {
  // 1) 浅井井台、未想起 m1 → m1
  assert.equal(nextMemory(makeTrip({ levelIndex: 0, wicksThisTrip: 0 }), makeSave()), "m1");
  // m1 已想起，浅井井台 → null
  assert.equal(nextMemory(makeTrip({ levelIndex: 0, wicksThisTrip: 0 }), makeSave({ memories: { m1: true } })), null);
  // 2) 暗河井台、m2 未想起 → m2
  assert.equal(nextMemory(makeTrip({ levelIndex: 1, wicksThisTrip: 1 }), makeSave({ memories: { m1: true } })), "m2");
  // 3) 暗河井台、m2 已想起、带着两枚灯芯、m3 未想起 → m3
  assert.equal(
    nextMemory(makeTrip({ levelIndex: 1, wicksThisTrip: 2 }), makeSave({ memories: { m1: true, m2: true } })),
    "m3"
  );
  // m3 已想起 → null
  assert.equal(
    nextMemory(makeTrip({ levelIndex: 1, wicksThisTrip: 2 }), makeSave({ memories: { m1: true, m2: true, m3: true } })),
    null
  );
  // 只有一枚灯芯时不会给 m3
  assert.equal(
    nextMemory(makeTrip({ levelIndex: 1, wicksThisTrip: 1 }), makeSave({ memories: { m1: true, m2: true } })),
    null
  );
  // 4) 井底井台（无下一层）→ null
  assert.equal(nextMemory(makeTrip({ levelIndex: 2, wicksThisTrip: 2 }), makeSave()), null);
});

test("platformView 记忆图标与 nextMemory 一致：m3 可达成时给 m3 亮框", () => {
  const save = makeSave({ memories: { m1: true, m2: true, m3: false } });
  const trip = makeTrip({ levelIndex: 1, oil: 3, wicksThisTrip: 2 });
  // 暗河下一层井底：m2 已想起 → nextMemory 落回 m3
  const view = platformView(trip, save, planBottom());
  assert.equal(view.lines[2].text, LINES.platform_memory[0]);
  assert.deepEqual(view.memoryIcons.map((m) => m.availableNext), [false, false, true]);
  // 没有可想起的事时记忆句为空字符串
  const saveAll = makeSave({ memories: { m1: true, m2: true, m3: true } });
  const view2 = platformView(trip, saveAll, planBottom());
  assert.equal(view2.lines[2].text, "");
  assert.deepEqual(view2.memoryIcons.map((m) => m.availableNext), [false, false, false]);
  assert.deepEqual(view2.memoryIcons.map((m) => m.recalled), [true, true, true]);
});

test("scoutPreview：前后油量与余量预览（两段式确认用）", () => {
  assert.deepEqual(scoutPreview(makeTrip({ oil: 4 }), planDark()), { oilAfter: 3, need: 3, marginAfter: 0 });
  assert.deepEqual(scoutPreview(makeTrip({ oil: 5 }), planDark()), { oilAfter: 4, need: 3, marginAfter: 1 });
  assert.deepEqual(scoutPreview(makeTrip({ oil: 3 }), planDark()), { oilAfter: 2, need: 3, marginAfter: -1 });
  // 油为 0 时不出现负数
  assert.deepEqual(scoutPreview(makeTrip({ oil: 0 }), planDark()), { oilAfter: 0, need: 3, marginAfter: -3 });
  // 1 间房的下一层
  assert.deepEqual(scoutPreview(makeTrip({ oil: 1 }), planBottom()), { oilAfter: 0, need: 1, marginAfter: -1 });
  // nextPlan 为 null
  assert.deepEqual(scoutPreview(makeTrip({ oil: 2 }), null), { oilAfter: 1, need: 0, marginAfter: 1 });
});
