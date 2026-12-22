// 灯灵预设台词表与预设声音（契约第 4 节；设计文档第 8、15、18.5 节）。
// 切片不接 AI：所有台词都是本地占位句，每句不超过 24 个汉字，只说事实，不替玩家拿主意。
// key 与契约第 8 节的事件表一致；另外补充井台专用 key、五种醒法的预感句、12 件旧物的拾到句。

import { pick, makeRng } from "./rng.js";

/**
 * 预设台词表：{ [key: string]: string[] }。
 * - 契约第 8 节的 24 个事件 key 全部有台词。
 * - 井台专用 key：platform_margin（余量句）、platform_premonition（预感句）、
 *   platform_memory（记忆提示句）、platform_choose（三选一）、scout_rejected（看前路被拒）。
 * - 分类子 key：fail_<reason>、memory_<id>、group_done_<group>、relic_pick_<itemId>、wake_<醒法>。
 * - platform_margin 三档顺序固定：[0] 余量 > 0、[1] 余量 = 0、[2] 余量 < 0。
 */
export const LINES = {
  // —— 一趟的主流程 ——
  depart: [
    "灯燃着了。往下走，我跟着你。",
    "出发了。灯油五格，我替你数着。"
  ],
  enter_room: [
    "又进了一间。灯油少一格。",
    "这间屋子凉。灯还亮着。"
  ],
  room_exit: [
    "过了这扇门，就回不去了。",
    "门在身后合上了。没拿的带不走。"
  ],
  pick_up: [
    "拿上了。它进了背篓。",
    "放进了背篓。最上面那件是它。"
  ],
  tool_found: [
    "油壶能补两格油。用了就没了。",
    "一只油壶。补两格灯油，用完就空。"
  ],
  box_open: [
    "灯匣只装小件。灯芯太大，我记不住。",
    "打开灯匣了。它只收小件。"
  ],
  box_swap: [
    "灯匣里的东西，井拿不走。",
    "放进灯匣的那件，下一趟还在。",
    "换出来了。灯匣里原来那件压到背篓顶。"
  ],
  rock_seen: [
    "上面有灰落下来。",
    "灰先落了。石头跟着就来。"
  ],
  rock_hit: [
    "砸着了。灯油少一格，最上面那件掉了。",
    "被砸中。灯油一格，顶件落在原地。"
  ],
  shadow_touch: [
    "它拿走了……井会替你收着的。",
    "井影拿走了最上面那件。本趟拿不回来了。"
  ],
  dark_hint: [
    "这屋暗处好像还有东西。灯再亮点就看得见。",
    "暗处还有东西。光圈再大些才照得出来。"
  ],
  wick_taken: [
    "拿到灯芯，这间房就醒了。",
    "灯芯到手了。屋里的东西醒了。"
  ],
  platform: [
    "到井台了。灯油补两格。",
    "井台。灯油回来两格。"
  ],
  choose: [
    "回井，继续，还是看前路？你定。",
    "三条路摆在这儿，我等你选。"
  ],
  scout: [
    "看清了。下面就是这些。",
    "前路摆出来了。看完了就下。"
  ],
  descend: [
    "下去了。这一层回不去了。",
    "往下走。灯还亮着。"
  ],
  oil_low: [
    "灯油只剩一格了。火变小了。",
    "灯快见底了。我有点冷。"
  ],
  oil_out: [
    "灯灭了。这一趟井会忘掉。",
    "油尽了。灯熄了。"
  ],
  fail: [
    "井忘了这一趟。灯匣里的，我带回来了。",
    "井忘了这一趟。灯还在，灯匣里的也还在。"
  ],
  fail_oil_out: [
    "油尽了，灯熄了。井忘了这一趟。",
    "灯自己灭了。井忘了这一趟。"
  ],
  fail_water: [
    "水漫上来了。井忘了这一趟。",
    "被水淹了。这一趟井忘了。"
  ],
  fail_rock_out: [
    "落石把路埋了。井忘了这一趟。"
  ],
  fail_wind: [
    "被风吹出去了。井忘了这一趟。"
  ],
  return_hub: [
    "回井了。背篓里这些，都带回来了。",
    "回到井口了。灯还亮着。"
  ],
  wick_delivered: [
    "灯芯带回来了。旧灯又亮了一点。",
    "灯芯放上架了。井口多了一点光。"
  ],
  memory: [
    "我想起来了一点。就一点。",
    "刚才那一下，我好像记起了什么。"
  ],
  memory_m1: [
    "暗河的水声，我很久以前听过。"
  ],
  memory_m2: [
    "井底。我到过这里，不是今天。"
  ],
  memory_m3: [
    "两枚灯芯一起亮着。以前也有过。"
  ],
  shelf_add: [
    "它回架上了。又多了一件。",
    "这件旧物回架了。它原来的位置空太久了。"
  ],
  group_done: [
    "这一组，齐了。",
    "架子上又满了一格。"
  ],
  group_done_tea: [
    "茶具齐了。像谁把一桌茶收好了。",
    "一套茶具，这回全了。"
  ],
  group_done_sewing: [
    "针线齐了。这一盒，从前是有人用的。"
  ],
  group_done_toy: [
    "玩物齐了。孩子的动静，我记得一点。"
  ],

  // —— 井台专用 ——
  // 余量句三档：[0] 有余、[1] 刚好、[2] 不够。
  platform_margin: [
    "下一层要的油够了，还有余。",
    "油只够走到第三间。要么回井，要么赌半路有油壶。",
    "下一层要的油不够，走不到头。"
  ],
  platform_margin_bottom: [
    "到井底了，这趟只能回井。"
  ],
  platform_premonition: [
    "下面灯芯房会醒成什么，我说不好。",
    "下一层的灯芯房，我预感不清。"
  ],
  wake_rock: [
    "下一层的灯芯房，醒了会落石。"
  ],
  wake_water: [
    "下一层的灯芯房，醒了会涨水。"
  ],
  wake_wind: [
    "下一层的灯芯房，醒了会起风。"
  ],
  wake_shadow: [
    "下一层的灯芯房，醒了会聚来井影。"
  ],
  wake_root: [
    "下一层的灯芯房，醒了会生根须。"
  ],
  wake_none: [
    "下面的灯芯已经拿走了，那间房不会再醒。"
  ],
  platform_memory: [
    "再往下，我好像能想起点什么。",
    "下一层，我好像有件旧事要想起来。"
  ],
  platform_choose: [
    "回井，继续，还是看前路？选吧。",
    "三选一。选哪个，我都跟着。"
  ],
  scout_rejected: [
    "火不够亮，看不清下面。"
  ],

  // —— 12 件旧物的拾到句（名字用 items.js 的中文名）——
  relic_pick_cup_half: [
    "半只杯子。缺的那半，不知道在哪。"
  ],
  relic_pick_saucer: [
    "茶碟。底下还留着一点茶渍。"
  ],
  relic_pick_tea_tin: [
    "锡茶壶。壶嘴朝着门的方向。"
  ],
  relic_pick_tray_wood: [
    "木托盘。比看上去要沉。"
  ],
  relic_pick_spool: [
    "线轴。线还剩小半卷。"
  ],
  relic_pick_thimble: [
    "顶针。上面有细小的凹点。"
  ],
  relic_pick_scissors: [
    "裁缝剪。合着，刃口还很齐。"
  ],
  relic_pick_sewing_box: [
    "针线盒。扣子是扣好的。"
  ],
  relic_pick_rattle: [
    "拨浪鼓。摇一摇，还有响。"
  ],
  relic_pick_whistle: [
    "竹哨。吹口磨得发亮。"
  ],
  relic_pick_kite: [
    "纸鸢。骨架还完整。"
  ],
  relic_pick_horse: [
    "小木马。轮子还能转。"
  ],

  // —— 安静时的闲聊种子（AI 关闭时轮播，三档频率只影响闲聊间隔）——
  chat: [
    "井口的风，今天也是这个味道。",
    "你走一步，火苗就晃一下。",
    "油烧着，我就想得起一点事。",
    "下面很静。只有你的脚步声。",
    "我记不太清，自己原来是谁了。",
    "失物架上的东西，都有过主人。",
    "水声要是近了，我会先说一声。",
    "我认得这口井。别的不太记得。"
  ]
};

/** 契约第 8 节的 24 个事件 key（顺序同契约表）。 */
const CONTRACT_EVENT_KEYS = [
  "depart", "enter_room", "room_exit", "pick_up", "tool_found", "box_open", "box_swap",
  "rock_seen", "rock_hit", "shadow_touch", "dark_hint", "wick_taken", "platform", "choose",
  "scout", "descend", "oil_low", "oil_out", "fail", "return_hub", "wick_delivered", "memory",
  "shelf_add", "group_done"
];

/** 全部事件 key：契约第 8 节的 24 个 + 井台专用 5 个（引导触发名也用这张表校验）。 */
export const EVENT_KEYS = CONTRACT_EVENT_KEYS.concat([
  "platform_margin", "platform_premonition", "platform_memory", "platform_choose", "scout_rejected"
]);

// 闲聊间隔（秒）：安静 / 正常 / 话痨。设计文档 8.4「安静时每 15–25 秒最多一次」。
// 建议 constants 增加 SPIRIT_CHAT_INTERVAL = { quiet: 25, normal: 20, chatty: 15 }。
const CHAT_INTERVAL_SEC = { quiet: 25, normal: 20, chatty: 15 };

/** 从数组里选一句；没有 rng 时固定取第一句（保证井台等无 rng 场景可复现）。 */
function chooseLine(arr, rng) {
  if (!Array.isArray(arr) || arr.length === 0) return null;
  if (typeof rng === "function") return pick(rng, arr);
  return arr[0];
}

function hasOwn(obj, key) {
  return Object.prototype.hasOwnProperty.call(obj, key);
}

/**
 * 按事件 key 选一句台词。
 * @param {string} eventKey 事件 key（见 EVENT_KEYS，或分类子 key）
 * @param {object} [ctx] 上下文，决定选哪一类子句：
 *   - platform_margin: { margin, bottom }（bottom 为真返回井底句；否则 margin 符号选档）
 *   - platform_premonition: { hasWick, wake }（hasWick === false 用 wake_none）
 *   - platform_memory: { memory }（有 memory 才出话；没有返回空字符串）
 *   - pick_up: { item }（旧物按 id 找 relic_pick_<id>，用具走 tool_found）
 *   - fail: { reason }；memory: { id }；group_done: { group }；scout: { rejected }
 * @param {() => number} [rng] 可复现随机数（rng.js）
 * @returns {string|null} 没有对应 key 时返回 null
 */
export function pickLine(eventKey, ctx, rng) {
  if (typeof eventKey !== "string" || eventKey.length === 0) return null;
  if (!hasOwn(LINES, eventKey)) return null;
  const c = ctx && typeof ctx === "object" ? ctx : {};

  switch (eventKey) {
    case "platform_margin": {
      if (c.bottom) return chooseLine(LINES.platform_margin_bottom, rng);
      const tiers = LINES.platform_margin;
      if (typeof c.margin === "number") {
        if (c.margin > 0) return tiers[0];
        if (c.margin === 0) return tiers[1];
        return tiers[2];
      }
      return chooseLine(tiers, rng);
    }
    case "platform_premonition": {
      if (c.hasWick === false) return chooseLine(LINES.wake_none, rng);
      if (typeof c.wake === "string") {
        const key = "wake_" + c.wake;
        if (hasOwn(LINES, key)) return chooseLine(LINES[key], rng);
      }
      return chooseLine(LINES.platform_premonition, rng);
    }
    case "platform_memory": {
      // 下一层没有可想起的事时不出话，返空字符串（设计文档 18.4）
      if (hasOwn(c, "memory") && !c.memory) return "";
      return chooseLine(LINES.platform_memory, rng);
    }
    case "pick_up": {
      const item = c.item;
      if (item && item.kind === "relic") {
        const key = "relic_pick_" + item.id;
        if (hasOwn(LINES, key)) return chooseLine(LINES[key], rng);
      }
      if (item && item.kind === "tool") return chooseLine(LINES.tool_found, rng);
      return chooseLine(LINES.pick_up, rng);
    }
    case "scout": {
      if (c.rejected) return chooseLine(LINES.scout_rejected, rng);
      return chooseLine(LINES.scout, rng);
    }
    case "fail": {
      if (typeof c.reason === "string") {
        const key = "fail_" + c.reason;
        if (hasOwn(LINES, key)) return chooseLine(LINES[key], rng);
      }
      return chooseLine(LINES.fail, rng);
    }
    case "memory": {
      if (typeof c.id === "string") {
        const key = "memory_" + c.id;
        if (hasOwn(LINES, key)) return chooseLine(LINES[key], rng);
      }
      return chooseLine(LINES.memory, rng);
    }
    case "group_done": {
      if (typeof c.group === "string") {
        const key = "group_done_" + c.group;
        if (hasOwn(LINES, key)) return chooseLine(LINES[key], rng);
      }
      return chooseLine(LINES.group_done, rng);
    }
    default:
      return chooseLine(LINES[eventKey], rng);
  }
}

/**
 * 预设声音：对齐设计文档 8.6 的 ISpiritVoice（say(局势摘要) -> string | null）。
 * 切片不接 AI：除「闲聊间隔未到」与未知事件外，永远返回预设台词。
 * @param {() => number} [rng] 可复现随机数；不传时用 makeRng(固定种子)
 * @returns {{ say: (summary: object|string) => string|null }}
 *   summary = { event: string, ctx?: object, freq?: "quiet"|"normal"|"chatty", sinceLastChat?: number }
 *   只有 event === "chat"（闲聊）受 freq 与 sinceLastChat 影响；大变动一律照说。
 */
export function createPresetVoice(rng) {
  const rand = typeof rng === "function" ? rng : makeRng(20261216);
  return {
    say(summary) {
      if (!summary) return null;
      const event = typeof summary === "string" ? summary : summary.event;
      if (typeof event !== "string" || event.length === 0) return null;
      const isString = typeof summary === "string";
      const ctx = isString ? {} : (summary.ctx && typeof summary.ctx === "object" ? summary.ctx : {});
      if (event === "chat") {
        const freq = !isString && typeof summary.freq === "string" && hasOwn(CHAT_INTERVAL_SEC, summary.freq)
          ? summary.freq
          : "normal";
        const interval = CHAT_INTERVAL_SEC[freq];
        if (!isString && typeof summary.sinceLastChat === "number" && summary.sinceLastChat < interval) return null;
        return pickLine("chat", ctx, rand);
      }
      return pickLine(event, ctx, rand);
    }
  };
}
