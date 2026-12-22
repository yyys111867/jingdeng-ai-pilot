// 《井灯》平台跳跃物理
// 规则层：纯 ES Module，无外部依赖，不读时钟、不碰浏览器 API、不使用随机数。
// 坐标约定：p.x / p.y 是碰撞盒左上角的像素坐标，p.w / p.h 是碰撞盒宽高（px）。
// 单位约定：constants.js 中的速度 / 加速度以「格」为单位，内部乘 TILE 换算为 px。
import {
  TILE, PLAYER_W, PLAYER_H,
  WALK_SPEED, JUMP_HEIGHT, COYOTE_TIME, JUMP_BUFFER, CLIMB_SPEED,
  GRAVITY, MAX_FALL_SPEED, HEAVY_SLOW_PER_ITEM
} from "./constants.js";

// 图例：实心 / 单向平台 / 梯子；其余字符（. P E o D T W R 等）一律视为可穿过。
const SOLID = "#";
const PLATFORM = "=";
const LADDER = "H";

// 浮点比较容差；分步碰撞的最大单步位移（格），用于防止大 dt 时穿墙。
const EPS = 1e-6;
const SUBSTEP_TILES = 0.5;

// 正常起跳速度（px/秒）：v = sqrt(2 * g * h)，解析跳高恰好 JUMP_HEIGHT 格。
const JUMP_VELOCITY = Math.sqrt(2 * GRAVITY * JUMP_HEIGHT) * TILE;

// 梯子上按跳的「小跳」高度（格）。constants.js 暂无此项：
// 建议 constants 增加 LADDER_HOP_HEIGHT，加入后改为从 constants.js 读取。
const LADDER_HOP_HEIGHT = 1;
const LADDER_HOP_VELOCITY = Math.sqrt(2 * GRAVITY * LADDER_HOP_HEIGHT) * TILE;

// 取格字符；越界或行缺失一律视为实心，保证玩家不能离开房间边界。
function tileAt(room, tx, ty) {
  if (tx < 0 || ty < 0 || tx >= room.w || ty >= room.h) return SOLID;
  const row = room.tiles[ty];
  if (row === undefined) return SOLID;
  const ch = row[tx];
  return ch === undefined ? SOLID : ch;
}

// 碰撞盒覆盖的首 / 末列（或行）下标。
function spanStart(px) {
  return Math.floor(px / TILE);
}
function spanEnd(px) {
  return Math.ceil(px / TILE - EPS) - 1;
}

// 水平分轴解算：只被岩壁 "#" 阻挡；碰到就贴边并清零水平速度。
function moveX(p, room, dx) {
  if (dx === 0) return;
  p.x += dx;
  const top = spanStart(p.y);
  const bottom = spanEnd(p.y + p.h);
  const left = spanStart(p.x);
  const right = spanEnd(p.x + p.w);
  if (dx > 0) {
    for (let tx = left; tx <= right; tx++) {
      for (let ty = top; ty <= bottom; ty++) {
        if (tileAt(room, tx, ty) === SOLID) {
          p.x = tx * TILE - p.w;
          p.vx = 0;
          return;
        }
      }
    }
  } else {
    for (let tx = right; tx >= left; tx--) {
      for (let ty = top; ty <= bottom; ty++) {
        if (tileAt(room, tx, ty) === SOLID) {
          p.x = (tx + 1) * TILE;
          p.vx = 0;
          return;
        }
      }
    }
  }
}

// 垂直分轴解算：
// 上升只被 "#" 阻挡（可从下方穿过单向平台）；
// 下落被 "#" 阻挡；"= " 仅当上一帧底边不低于平台顶面时阻挡（从上方站住）。
function moveY(p, room, dy) {
  if (dy === 0) return;
  const prevBottom = p.y + p.h;
  p.y += dy;
  const left = spanStart(p.x);
  const right = spanEnd(p.x + p.w);
  const top = spanStart(p.y);
  const bottom = spanEnd(p.y + p.h);
  if (dy > 0) {
    let floorTop = null;
    for (let ty = top; ty <= bottom; ty++) {
      for (let tx = left; tx <= right; tx++) {
        const ch = tileAt(room, tx, ty);
        const tileTop = ty * TILE;
        const blocks = ch === SOLID || (ch === PLATFORM && prevBottom <= tileTop + EPS);
        if (blocks && (floorTop === null || tileTop < floorTop)) floorTop = tileTop;
      }
    }
    if (floorTop !== null) {
      p.y = floorTop - p.h;
      p.vy = 0;
      p.onGround = true;
    }
  } else {
    let ceilBottom = null;
    for (let ty = top; ty <= bottom; ty++) {
      for (let tx = left; tx <= right; tx++) {
        if (tileAt(room, tx, ty) === SOLID) {
          const tileBottom = (ty + 1) * TILE;
          if (ceilBottom === null || tileBottom > ceilBottom) ceilBottom = tileBottom;
        }
      }
    }
    if (ceilBottom !== null) {
      p.y = ceilBottom;
      p.vy = 0;
    }
  }
}

// 新建玩家：脚底中心对齐 spawn 格底边中点。
export function createPlayer(spawn) {
  const tx = spawn && Number.isFinite(spawn.tx) ? spawn.tx : 0;
  const ty = spawn && Number.isFinite(spawn.ty) ? spawn.ty : 0;
  const w = PLAYER_W;
  const h = PLAYER_H;
  const p = {
    x: tx * TILE + (TILE - w) / 2,
    y: (ty + 1) * TILE - h,
    vx: 0,
    vy: 0,
    w,
    h,
    onGround: false,
    onLadder: false,
    facing: 1,
    coyote: 0,
    jumpBuffer: 0,
    veiled: false
  };
  // 内部边沿检测：记录上一帧是否按着跳；设为不可枚举，不污染契约规定的返回形状。
  Object.defineProperty(p, "_jumpHeld", {
    value: false,
    writable: true,
    enumerable: false,
    configurable: true
  });
  return p;
}

// 推进一帧：就地更新 p 并返回 p。
export function stepPlayer(p, room, input, dt, opts) {
  if (!(dt > 0)) return p;

  const inp = input || {};
  const left = !!inp.left;
  const right = !!inp.right;
  const up = !!inp.up;
  const down = !!inp.down;
  const jump = !!inp.jump;

  // 大件减速：每件 -10%，同时作用于移动与爬梯；按 0 兜底避免负速度。
  const heavy = Math.max(0, Number(opts && opts.heavy) || 0);
  const slow = Math.max(0, 1 - HEAVY_SLOW_PER_ITEM * heavy);
  const walkPx = WALK_SPEED * slow * TILE;
  const climbPx = CLIMB_SPEED * slow * TILE;
  const gravityPx = GRAVITY * TILE;
  const maxFallPx = MAX_FALL_SPEED * TILE;

  if (!Number.isFinite(p.coyote)) p.coyote = 0;
  if (!Number.isFinite(p.jumpBuffer)) p.jumpBuffer = 0;

  // 朝向：按最后一次水平输入。
  if (left && !right) p.facing = -1;
  else if (right && !left) p.facing = 1;

  // 跳跃缓冲：仅在按下的边沿刷新，否则逐帧衰减。
  const jumpPressed = jump && !p._jumpHeld;
  p._jumpHeld = jump;
  if (jumpPressed) p.jumpBuffer = JUMP_BUFFER;
  else p.jumpBuffer = Math.max(0, p.jumpBuffer - dt);

  // 土狼时间：上一帧在地面上就刷新，否则逐帧衰减。
  if (p.onGround) p.coyote = COYOTE_TIME;
  else p.coyote = Math.max(0, p.coyote - dt);

  // 梯子判定：玩家中心所在格是 "H"。
  const centerTx = Math.floor((p.x + p.w / 2) / TILE);
  const centerTy = Math.floor((p.y + p.h / 2) / TILE);
  const centerIsLadder = tileAt(room, centerTx, centerTy) === LADDER;

  // 中心离开梯子格，或站在梯脚（着地）松开上下键时脱离梯子。
  if (p.onLadder && !centerIsLadder) p.onLadder = false;
  if (p.onLadder && p.onGround && !up && !down) p.onLadder = false;

  // 起跳：着地或土狼时间内给正常跳；悬在梯子上（未着地）给一个小跳并脱离。
  let jumped = false;
  const canJump = p.jumpBuffer > 0 && (p.onGround || p.onLadder || p.coyote > 0);
  if (canJump) {
    if (!p.onGround && p.onLadder) {
      p.onLadder = false;
      p.vy = -LADDER_HOP_VELOCITY;
    } else {
      p.onLadder = false;
      p.onGround = false;
      p.vy = -JUMP_VELOCITY;
    }
    p.coyote = 0;
    p.jumpBuffer = 0;
    jumped = true;
  }

  // 进入爬梯：中心在 "H" 上且按了上 / 下；刚起跳或仍在上升时不抓梯，避免抵消跳跃。
  if (!p.onLadder && centerIsLadder && (up || down) && !jumped && p.vy >= 0) {
    p.onLadder = true;
    p.onGround = false;
  }

  // 水平速度。
  const dirX = (right ? 1 : 0) - (left ? 1 : 0);
  p.vx = dirX * walkPx;

  // 垂直速度与本帧位移。
  let dy;
  if (p.onLadder) {
    // 爬梯：不受重力，垂直速度 = CLIMB_SPEED（大件已计入减速）。
    const dirY = (down ? 1 : 0) - (up ? 1 : 0);
    p.vy = dirY * climbPx;
    dy = p.vy * dt;
  } else {
    // 重力 + 下落速度上限；位移用初末平均速度（匀加速精确积分），跳高贴合解析值。
    const vy0 = p.vy;
    p.vy = Math.min(vy0 + gravityPx * dt, maxFallPx);
    dy = (vy0 + p.vy) * 0.5 * dt;
  }
  const dx = p.vx * dt;

  // 分轴、分步解算：每步位移不超过半格，任何 dt 下都不会穿墙。
  const maxDisp = Math.max(Math.abs(dx), Math.abs(dy));
  const steps = Math.max(1, Math.min(512, Math.ceil(maxDisp / (TILE * SUBSTEP_TILES))));
  const stepX = dx / steps;
  const stepY = dy / steps;
  p.onGround = false;
  for (let i = 0; i < steps; i++) {
    moveX(p, room, stepX);
    moveY(p, room, stepY);
  }

  // 兜底：位置必须留在房间边界内。
  const maxX = Math.max(0, room.w * TILE - p.w);
  const maxY = Math.max(0, room.h * TILE - p.h);
  if (p.x < 0) p.x = 0;
  else if (p.x > maxX) p.x = maxX;
  if (p.y < 0) p.y = 0;
  else if (p.y > maxY) p.y = maxY;

  // veiled 由调用方（掩灯键）维护，这里不读写。
  return p;
}

// 玩家中心所在格。
export function playerGrid(p) {
  return {
    tx: Math.floor((p.x + p.w / 2) / TILE),
    ty: Math.floor((p.y + p.h / 2) / TILE)
  };
}
