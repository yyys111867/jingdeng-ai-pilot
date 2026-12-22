// 《井灯》数值默认值 —— 全部来自设计文档 v0.3 第 10、14 节。
// 规则层只从这里读数值，不写死魔法数字。改数值只改这个文件。

// —— 画面与网格 ——
export const TILE = 16;            // 1 格 = 16 px
export const VIEW_W = 20;          // 视口 20×11 格（320×180 px）
export const VIEW_H = 11;

// —— 灯油（5.1）——
export const OIL_MAX = 5;
export const OIL_START = 5;
export const OIL_ENTER_ROOM = -1;  // 进房间
export const OIL_PLATFORM = 2;     // 井台 +2（不超过 5）
export const OIL_POT = 2;          // 油壶 +2（不超过 5）
export const OIL_SCOUT = -1;       // 看前路
export const OIL_ROCK_HIT = -1;    // 被落石砸
export const OIL_SHADOW_EMPTY = -1;// 井影碰到且背篓为空

// 光圈半径（格）：5–4 大 / 3–2 中 / 1 小；掩灯 1.5；风屋降一档
export const LIGHT_RADIUS = { large: 7, mid: 5, small: 3, veiled: 1.5 };
export const VEIL_RECOVER = 0.3;   // 松开掩灯后恢复时间（秒）

// —— 背篓与灯匣（5.2、18.2）——
export const PACK_SLOTS = 4;
export const BOX_SLOTS = 1;
export const WICK_SIZE = 2;        // 灯芯占 2 格
export const HEAVY_SLOW_PER_ITEM = 0.10; // 每件大件 -10% 移动与爬梯

// —— 手感（10）——
export const WALK_SPEED = 5.5;     // 格/秒
export const JUMP_HEIGHT = 3.2;    // 格
export const COYOTE_TIME = 0.10;   // 秒
export const JUMP_BUFFER = 0.12;   // 秒
export const CLIMB_SPEED = 3.5;    // 格/秒
export const PLAYER_W = 12;        // px
export const PLAYER_H = 22;        // px
// 文档没给重力，实现上取 40 格/秒²：起跳速度 = sqrt(2·g·跳高) ≈ 16 格/秒，恰好跳 3.2 格。
export const GRAVITY = 40;         // 格/秒²
export const MAX_FALL_SPEED = 18;  // 格/秒

// —— 层级（7、14）——
export const LEVEL_COUNT = 3;
export const LEVEL_SPEED = [1.0, 1.25, 1.5];        // 危险速度倍率
export const LEVEL_CLOSE_SCALE = [1.0, 0.8, 0.65];  // 合拢时间倍率
export const ROOMS_PER_LEVEL = 3;                   // 正式版每层 3 间 + 井台
export const BOTTOM_PLACEHOLDER_ROOMS = 1;          // 切片：井底占位只有 1 间

// —— 危险（14）——
export const ROCK_PERIOD = [3.0, 2.4, 2.0];   // 每条落点一块的周期（秒）
export const ROCK_TELEGRAPH = 0.8;            // 前兆（秒）
export const ROCK_LANES_MIN = 3;
export const ROCK_LANES_MAX = 4;
export const WATER_CLOSE = [50, 40, 32.5];    // 水屋合拢时间（秒）
export const WICK_WAKE_CLOSE_RATIO = 0.6;     // 灯芯房醒法合拢时间 = 普通房 60%
export const TELEGRAPH_MIN = 2;               // 大变动前兆 2–4 秒
export const TELEGRAPH_MAX = 4;

// —— 内容密度（7.1、5.3）——
export const RELICS_PER_LEVEL_MAX = 3;   // 每层每趟最多出现的未入架旧物
export const TOOL_SPAWN_CHANCE = 0.30;   // 每间普通房刷一件用具的概率（灯芯房不刷）
export const SHADOW_TOUCH_RADIUS = 0.6;  // 格（影屋，掩灯实验用）

// —— 记忆（6）——
export const MEMORY_IDS = ["m1", "m2", "m3"];
