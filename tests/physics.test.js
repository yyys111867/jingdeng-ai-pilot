// 《井灯》平台跳跃物理测试：房间全部在测试内用 ASCII 行自建，不依赖 rooms.js。
import test from "node:test";
import assert from "node:assert/strict";
import {
  TILE, PLAYER_W, PLAYER_H, WALK_SPEED, JUMP_HEIGHT, COYOTE_TIME, JUMP_BUFFER,
  CLIMB_SPEED, GRAVITY, MAX_FALL_SPEED, HEAVY_SLOW_PER_ITEM
} from "../src/core/constants.js";
import { createPlayer, stepPlayer, playerGrid } from "../src/core/physics.js";

const DT = 1 / 60;

// 用 ASCII 行拼房间；行宽即 room.w，行数为 room.h。
function makeRoom(lines) {
  const w = lines[0].length;
  for (const line of lines) assert.equal(line.length, w, "房间每行必须等宽");
  return { tiles: lines, w, h: lines.length };
}

function near(actual, expected, eps = 1e-6, msg) {
  assert.ok(Math.abs(actual - expected) <= eps, msg || `期望 ${expected}，实际 ${actual}`);
}

// 连续推进若干帧。
function steps(p, room, input, frames, opts, dt = DT) {
  for (let i = 0; i < frames; i++) stepPlayer(p, room, input, dt, opts);
  return p;
}

// 宽 30、高 16：地板在第 14 行（顶面 y = 224），左右是岩壁。
const WIDE_ROOM = makeRoom([
  "##############################",
  ...Array(13).fill("#............................#"),
  "##############################",
  "##############################"
]);
const FLOOR_Y = 14 * TILE;

// 宽 20、高 20：第 8 行第 2..5 列是悬空平台，右侧是空井可下落。
const LEDGE_ROOM = makeRoom([
  "####################",
  ...Array(7).fill("#..................#"),
  "#." + "####" + ".".repeat(13) + "#",
  ...Array(10).fill("#..................#"),
  "####################"
]);

// 宽 12、高 14：第 3 列第 2..12 行是梯子，第 13 行是地板（顶面 y = 208）。
const LADDER_ROOM = makeRoom([
  "############",
  "#..........#",
  ...Array(11).fill("#..H.......#"),
  "############"
]);

// 宽 12、高 11：第 6 行第 3..6 列是单向平台（顶面 y = 96），第 9 行是地板（顶面 y = 144）。
const PLATFORM_ROOM = makeRoom([
  "############",
  "#..........#",
  "#..........#",
  "#..........#",
  "#..........#",
  "#..........#",
  "#..====....#",
  "#..........#",
  "#..........#",
  "############",
  "############"
]);

// 8x8 全空房间：只靠房间边界挡住玩家。
const EMPTY_ROOM = makeRoom(Array(8).fill("........"));

// 8x8：第 2 行是地板，其余为空，用来测试贴近房间顶部起跳。
const TOP_ROOM = makeRoom([
  "........",
  "........",
  "########",
  "........",
  "........",
  "........",
  "........",
  "........"
]);

// 图例里的 P / E / o / D / T / W / R 都应可穿过。
const LEGEND_ROOM = makeRoom([
  "##########",
  "#........#",
  "#........#",
  "#........#",
  "#PEoDTWR.#",
  "##########"
]);

// ---------- 接口形状与出生位置 ----------

test("createPlayer：返回契约规定的形状与出生位置", () => {
  const p = createPlayer({ tx: 3, ty: 4 });
  assert.deepEqual(Object.keys(p).sort(), [
    "coyote", "facing", "h", "jumpBuffer", "onGround", "onLadder", "veiled", "vx", "vy", "w", "x", "y"
  ].sort());
  assert.equal(p.w, PLAYER_W);
  assert.equal(p.h, PLAYER_H);
  assert.equal(p.x, 3 * TILE + (TILE - PLAYER_W) / 2);
  assert.equal(p.y, (4 + 1) * TILE - PLAYER_H);
  assert.equal(p.vx, 0);
  assert.equal(p.vy, 0);
  assert.equal(p.onGround, false);
  assert.equal(p.onLadder, false);
  assert.equal(p.facing, 1);
  assert.equal(p.coyote, 0);
  assert.equal(p.jumpBuffer, 0);
  assert.equal(p.veiled, false);
  assert.deepEqual(playerGrid(p), { tx: 3, ty: 4 });
});

test("playerGrid：返回玩家中心所在格", () => {
  const p = createPlayer({ tx: 2, ty: 5 });
  assert.equal(p.x, 34);
  assert.equal(p.y, 74);
  assert.deepEqual(playerGrid(p), { tx: 2, ty: 5 });
  p.x = 100;
  p.y = 70; // 中心 (106, 81) -> 第 6 列第 5 行
  assert.deepEqual(playerGrid(p), { tx: 6, ty: 5 });
  p.x = 0;
  p.y = 0; // 中心 (6, 11) -> 第 0 列第 0 行
  assert.deepEqual(playerGrid(p), { tx: 0, ty: 0 });
  p.x = TILE - p.w / 2; // 中心 x 正好在格边界 16 上 -> 归到下一列
  p.y = TILE - p.h / 2; // 中心 y 正好在格边界 16 上 -> 归到下一行
  assert.deepEqual(playerGrid(p), { tx: 1, ty: 1 });
});

// ---------- 落地、行走、撞墙 ----------

test("出生后受重力落地并保持 onGround", () => {
  const p = createPlayer({ tx: 3, ty: 10 });
  assert.equal(p.onGround, false);
  let landed = false;
  for (let i = 0; i < 240; i++) {
    stepPlayer(p, WIDE_ROOM, {}, DT);
    if (p.onGround) {
      landed = true;
      break;
    }
  }
  assert.ok(landed, "出生后应落地");
  assert.equal(p.y + p.h, FLOOR_Y);
  assert.equal(p.vy, 0);
  stepPlayer(p, WIDE_ROOM, {}, DT);
  assert.equal(p.onGround, true);
  assert.equal(p.y + p.h, FLOOR_Y);
});

test("左右行走速度、朝向与撞墙", () => {
  const p = createPlayer({ tx: 3, ty: 13 });
  stepPlayer(p, WIDE_ROOM, {}, DT);
  assert.equal(p.onGround, true);
  const x0 = p.x;
  steps(p, WIDE_ROOM, { right: true }, 15);
  near(p.x - x0, WALK_SPEED * TILE * 0.25);
  assert.equal(p.facing, 1);
  assert.equal(p.onGround, true);
  // 继续向右直到撞上第 29 列的右墙
  steps(p, WIDE_ROOM, { right: true }, 360);
  assert.equal(p.x + p.w, 29 * TILE);
  assert.equal(p.vx, 0);
  const rightX = p.x;
  // 向左走并撞上第 0 列的左墙
  steps(p, WIDE_ROOM, { left: true }, 400);
  assert.equal(p.facing, -1);
  assert.equal(p.x, 1 * TILE);
  assert.equal(p.vx, 0);
  assert.ok(p.x < rightX);
  assert.equal(p.onGround, true);
});

// ---------- 跳跃高度 ----------

test("跳跃高度约等于 JUMP_HEIGHT（允许 ±0.2 格）", () => {
  const p = createPlayer({ tx: 3, ty: 13 });
  stepPlayer(p, WIDE_ROOM, {}, DT);
  const groundY = p.y;
  assert.equal(groundY + p.h, FLOOR_Y);
  stepPlayer(p, WIDE_ROOM, { jump: true }, DT);
  assert.ok(p.vy < 0, "按跳当帧应向上");
  assert.equal(p.onGround, false);
  let minY = p.y;
  let landed = false;
  for (let i = 0; i < 120; i++) {
    stepPlayer(p, WIDE_ROOM, {}, DT);
    minY = Math.min(minY, p.y);
    if (p.onGround) {
      landed = true;
      break;
    }
  }
  assert.ok(landed, "应落回地面");
  const heightTiles = (groundY - minY) / TILE;
  assert.ok(Math.abs(heightTiles - JUMP_HEIGHT) <= 0.2, `跳高 ${heightTiles} 格，应约等于 ${JUMP_HEIGHT} 格`);
  assert.equal(p.y, groundY);
});

// ---------- 土狼时间 ----------

test("土狼时间：离开平台 COYOTE_TIME 内仍可起跳", () => {
  const p = createPlayer({ tx: 4, ty: 7 });
  stepPlayer(p, LEDGE_ROOM, {}, DT);
  assert.equal(p.onGround, true);
  let guard = 0;
  while (p.onGround && guard < 120) {
    stepPlayer(p, LEDGE_ROOM, { right: true }, DT);
    guard++;
  }
  assert.equal(p.onGround, false, "应走出平台边缘");
  steps(p, LEDGE_ROOM, {}, 2);
  assert.ok(p.coyote > 0, "土狼时间应尚未耗尽");
  const vyBefore = p.vy;
  stepPlayer(p, LEDGE_ROOM, { jump: true }, DT);
  assert.ok(p.vy < 0, "土狼时间内按跳应起跳");
  assert.ok(p.vy < vyBefore - 100, "应获得接近完整的向上起跳速度");
  assert.equal(p.onGround, false);
});

test("土狼时间：超过 COYOTE_TIME 后按跳不起跳", () => {
  const p = createPlayer({ tx: 4, ty: 7 });
  stepPlayer(p, LEDGE_ROOM, {}, DT);
  let guard = 0;
  while (p.onGround && guard < 120) {
    stepPlayer(p, LEDGE_ROOM, { right: true }, DT);
    guard++;
  }
  assert.equal(p.onGround, false);
  steps(p, LEDGE_ROOM, {}, Math.ceil(COYOTE_TIME / DT) + 2);
  assert.equal(p.coyote, 0, "土狼时间应已耗尽");
  stepPlayer(p, LEDGE_ROOM, { jump: true }, DT);
  assert.ok(p.vy > 0, "土狼时间外按跳不应起跳，应继续下落");
  assert.equal(p.onGround, false);
});

// ---------- 跳跃缓冲 ----------

test("跳跃缓冲：落地前 JUMP_BUFFER 内按跳，落地后自动起跳", () => {
  const p = createPlayer({ tx: 3, ty: 8 });
  let pressFrame = -1;
  let landFrame = -1;
  for (let i = 0; i < 240; i++) {
    const dist = FLOOR_Y - (p.y + p.h);
    const jump = pressFrame < 0 && !p.onGround && dist <= 10;
    stepPlayer(p, WIDE_ROOM, { jump }, DT);
    if (jump) pressFrame = i;
    if (pressFrame >= 0 && p.onGround) {
      landFrame = i;
      break;
    }
  }
  assert.ok(pressFrame >= 0 && landFrame >= 0, "应在下落中按键并在随后落地");
  const waitFrames = landFrame - pressFrame + 1;
  assert.ok(waitFrames <= Math.floor(JUMP_BUFFER / DT), `按键到落地相隔 ${waitFrames} 帧，应落在缓冲窗口内`);
  assert.ok(p.jumpBuffer > 0, "落地时缓冲应仍有效");
  // 落地后的下一帧，缓冲触发跳跃（此时已松开跳键）
  stepPlayer(p, WIDE_ROOM, {}, DT);
  assert.ok(p.vy < 0, "缓冲应触发跳跃");
  assert.equal(p.onGround, false);
  assert.equal(p.jumpBuffer, 0);
});

test("跳跃缓冲：按得太早，落地后不会起跳", () => {
  const p = createPlayer({ tx: 3, ty: 8 });
  let pressed = false;
  let landed = false;
  for (let i = 0; i < 240; i++) {
    const dist = FLOOR_Y - (p.y + p.h);
    const jump = !pressed && !p.onGround && dist <= 48;
    if (jump) pressed = true;
    stepPlayer(p, WIDE_ROOM, { jump }, DT);
    if (pressed && !jump && p.onGround) {
      landed = true;
      break;
    }
  }
  assert.ok(landed, "应已落地");
  assert.equal(p.jumpBuffer, 0, "缓冲应已过期");
  steps(p, WIDE_ROOM, {}, 3);
  assert.equal(p.onGround, true, "过期缓冲不应触发跳跃");
  assert.equal(p.y + p.h, FLOOR_Y);
});

// ---------- 梯子 ----------

test("爬梯：按上进入梯子并匀速上爬，松手悬停，按下爬回地面", () => {
  const p = createPlayer({ tx: 3, ty: 12 });
  stepPlayer(p, LADDER_ROOM, {}, DT);
  assert.equal(p.onGround, true);
  const floorFootY = p.y + p.h;
  near(floorFootY, 13 * TILE);
  const y0 = p.y;
  steps(p, LADDER_ROOM, { up: true }, 30);
  assert.equal(p.onLadder, true);
  near(y0 - p.y, CLIMB_SPEED * TILE * 0.5);
  assert.equal(p.vy, -CLIMB_SPEED * TILE);
  // 松手悬停：不受重力
  const yHang = p.y;
  steps(p, LADDER_ROOM, {}, 10);
  assert.equal(p.onLadder, true);
  assert.equal(p.vy, 0);
  assert.equal(p.y, yHang);
  // 下爬：被地面挡住，不穿地
  steps(p, LADDER_ROOM, { down: true }, 60);
  assert.equal(p.onLadder, true);
  assert.equal(p.onGround, true);
  assert.equal(p.y + p.h, floorFootY);
  // 松开下键后脱离梯子，恢复普通站立
  stepPlayer(p, LADDER_ROOM, {}, DT);
  assert.equal(p.onLadder, false);
  assert.equal(p.onGround, true);
  assert.equal(p.y + p.h, floorFootY);
});

test("梯子上按跳：脱离梯子并给一个小跳", () => {
  const p = createPlayer({ tx: 3, ty: 12 });
  stepPlayer(p, LADDER_ROOM, {}, DT);
  steps(p, LADDER_ROOM, { up: true }, 20);
  assert.equal(p.onLadder, true);
  assert.equal(p.onGround, false);
  stepPlayer(p, LADDER_ROOM, {}, DT); // 悬停一帧
  const yBefore = p.y;
  stepPlayer(p, LADDER_ROOM, { jump: true }, DT);
  assert.equal(p.onLadder, false, "按跳应脱离梯子");
  assert.ok(p.vy < 0, "按跳应向上小跳");
  const normalJumpVel = Math.sqrt(2 * GRAVITY * JUMP_HEIGHT) * TILE;
  assert.ok(Math.abs(p.vy) < normalJumpVel * 0.8, "小跳速度应明显小于正常起跳");
  // 之后恢复重力并落回地面
  let minY = p.y;
  let landed = false;
  for (let i = 0; i < 180; i++) {
    stepPlayer(p, LADDER_ROOM, {}, DT);
    minY = Math.min(minY, p.y);
    if (p.onGround) {
      landed = true;
      break;
    }
  }
  assert.ok(landed, "小跳后应落回地面");
  assert.ok(minY < yBefore, "小跳应真的向上");
  assert.equal(p.y + p.h, 13 * TILE);
});

// ---------- 单向平台 ----------

test("单向平台：从下方穿过，从上方站住", () => {
  const p = createPlayer({ tx: 4, ty: 8 });
  const platTop = 6 * TILE;
  const floorTop = 9 * TILE;
  stepPlayer(p, PLATFORM_ROOM, {}, DT);
  assert.equal(p.onGround, true);
  assert.equal(p.y + p.h, floorTop);
  // 起跳：脚下平台顶面距地板 3 格，跳高 3.2 格，足以从下方穿过去
  stepPlayer(p, PLATFORM_ROOM, { jump: true }, DT);
  assert.equal(p.onGround, false);
  let minFoot = p.y + p.h;
  let landed = false;
  for (let i = 0; i < 120; i++) {
    stepPlayer(p, PLATFORM_ROOM, {}, DT);
    minFoot = Math.min(minFoot, p.y + p.h);
    if (p.onGround) {
      landed = true;
      break;
    }
  }
  assert.ok(landed, "应落在平台上");
  assert.ok(minFoot < platTop - 1, "上升时应从下方穿过平台顶面");
  assert.equal(p.y + p.h, platTop);
  assert.equal(p.vy, 0);
  // 在平台上站住，不下坠
  steps(p, PLATFORM_ROOM, {}, 30);
  assert.equal(p.onGround, true);
  assert.equal(p.y + p.h, platTop);
});

// ---------- 大件减速 ----------

test("大件减速：每件 -10%，移动与爬梯都生效", () => {
  // 行走：无大件
  const p1 = createPlayer({ tx: 3, ty: 13 });
  stepPlayer(p1, WIDE_ROOM, {}, DT);
  const x1 = p1.x;
  steps(p1, WIDE_ROOM, { right: true }, 30);
  near(p1.x - x1, WALK_SPEED * TILE * 0.5);
  // 行走：2 件大件
  const p2 = createPlayer({ tx: 3, ty: 13 });
  stepPlayer(p2, WIDE_ROOM, {}, DT);
  const x2 = p2.x;
  steps(p2, WIDE_ROOM, { right: true }, 30, { heavy: 2 });
  near(p2.x - x2, WALK_SPEED * TILE * 0.5 * (1 - 2 * HEAVY_SLOW_PER_ITEM));
  near((p2.x - x2) / (p1.x - x1), 1 - 2 * HEAVY_SLOW_PER_ITEM, 1e-9);
  // 爬梯：无大件
  const c1 = createPlayer({ tx: 3, ty: 12 });
  stepPlayer(c1, LADDER_ROOM, {}, DT);
  const cy1 = c1.y;
  steps(c1, LADDER_ROOM, { up: true }, 30);
  near(cy1 - c1.y, CLIMB_SPEED * TILE * 0.5);
  // 爬梯：1 件大件
  const c2 = createPlayer({ tx: 3, ty: 12 });
  stepPlayer(c2, LADDER_ROOM, {}, DT);
  const cy2 = c2.y;
  steps(c2, LADDER_ROOM, { up: true }, 30, { heavy: 1 });
  near(cy2 - c2.y, CLIMB_SPEED * TILE * 0.5 * (1 - HEAVY_SLOW_PER_ITEM));
});

// ---------- 房间边界 ----------

test("房间边界：不会掉出底部、左右或顶部，且下落速度有上限", () => {
  const roomH = EMPTY_ROOM.h * TILE;
  const roomW = EMPTY_ROOM.w * TILE;
  const p = createPlayer({ tx: 3, ty: 1 });
  let maxVy = 0;
  for (let i = 0; i < 180; i++) {
    stepPlayer(p, EMPTY_ROOM, {}, DT);
    assert.ok(p.y >= 0 && p.y + p.h <= roomH + 1e-9, "玩家应留在房间内");
    maxVy = Math.max(maxVy, p.vy);
  }
  assert.equal(p.onGround, true, "无地板时停在房间底边");
  assert.equal(p.y + p.h, roomH);
  assert.equal(p.y, roomH - PLAYER_H);
  assert.ok(maxVy <= MAX_FALL_SPEED * TILE + 1e-9, "下落速度不应超过 MAX_FALL_SPEED");
  // 向右走到底
  for (let i = 0; i < 120; i++) {
    stepPlayer(p, EMPTY_ROOM, { right: true }, DT);
    assert.ok(p.x + p.w <= roomW + 1e-9, "不应越过房间右边界");
  }
  assert.equal(p.x + p.w, roomW);
  // 向左走到底
  for (let i = 0; i < 240; i++) {
    stepPlayer(p, EMPTY_ROOM, { left: true }, DT);
    assert.ok(p.x >= 0, "不应越过房间左边界");
  }
  assert.equal(p.x, 0);
  assert.equal(p.facing, -1);
  // 顶部：站在贴近顶部的第 2 行地板上起跳，也不能离开房间顶部
  const q = createPlayer({ tx: 3, ty: 1 });
  stepPlayer(q, TOP_ROOM, {}, DT);
  assert.equal(q.onGround, true);
  assert.equal(q.y + q.h, 2 * TILE);
  let hitTop = false;
  for (let i = 0; i < 60; i++) {
    stepPlayer(q, TOP_ROOM, { jump: i === 0 }, DT);
    assert.ok(q.y >= 0, "不应越过房间顶部");
    if (q.y === 0) hitTop = true;
  }
  assert.ok(hitTop, "应被房间顶部挡住");
  assert.equal(q.onGround, true);
  assert.equal(q.y + q.h, 2 * TILE);
});

// ---------- 图例与调用约定 ----------

test("图例中 P/E/o/D/T/W/R 按空格处理，可正常走过", () => {
  const p = createPlayer({ tx: 1, ty: 4 });
  stepPlayer(p, LEGEND_ROOM, {}, DT);
  assert.equal(p.onGround, true);
  steps(p, LEGEND_ROOM, { right: true }, 120);
  assert.equal(p.x + p.w, 9 * TILE, "应一路走到右侧岩壁");
  assert.equal(p.y + p.h, 5 * TILE);
  assert.equal(p.onGround, true);
});

test("stepPlayer：原地更新并返回同一对象，不改 veiled，dt<=0 不推进", () => {
  const p = createPlayer({ tx: 3, ty: 13 });
  stepPlayer(p, WIDE_ROOM, {}, DT);
  p.veiled = true;
  const ret = stepPlayer(p, WIDE_ROOM, { right: true }, DT);
  assert.equal(ret, p);
  assert.equal(p.veiled, true);
  const before = { ...p };
  stepPlayer(p, WIDE_ROOM, { right: true, jump: true }, 0);
  assert.deepEqual({ ...p }, before);
  stepPlayer(p, WIDE_ROOM, { right: true, jump: true }, -1);
  assert.deepEqual({ ...p }, before);
});
