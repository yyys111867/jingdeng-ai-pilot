// 《井灯》数值默认值 —— 全部来自设计文档 v0.3 第 10、14 节。
// 规则层只从这里读数值，不写死魔法数字。改数值只改这个文件。

namespace JingDeng.Core
{

public static class Tuning
{
    // —— 画面与网格 ——
    public const int Tile = 16;            // 1 格 = 16 px
    public const int ViewW = 20;           // 视口 20×11 格（320×180 px）
    public const int ViewH = 11;

    // —— 灯油（5.1）——
    public const int OilMax = 5;
    public const int OilStart = 5;
    public const int OilEnterRoom = -1;    // 进房间
    public const int OilPlatform = 2;      // 井台 +2（不超过 5）
    public const int OilPot = 2;           // 油壶 +2（不超过 5）
    public const int OilScout = -1;        // 看前路
    public const int OilRockHit = -1;      // 被落石砸
    public const int OilShadowEmpty = -1;  // 井影碰到且背篓为空

    // 光圈半径（格）：5–4 大 / 3–2 中 / 1 小；掩灯 1.5；风屋降一档
    public const float LightLarge = 7f;
    public const float LightMid = 5f;
    public const float LightSmall = 3f;
    public const float LightVeiled = 1.5f;
    public const float VeilRecover = 0.3f; // 松开掩灯后恢复时间（秒）

    // —— 背篓与灯匣（5.2、18.2）——
    public const int PackSlots = 4;
    public const int BoxSlots = 1;
    public const int WickSize = 2;              // 灯芯占 2 格
    public const float HeavySlowPerItem = 0.10f; // 每件大件 -10% 移动与爬梯

    // —— 手感（10）——
    public const float WalkSpeed = 5.5f;   // 格/秒
    public const float GroundAccel = 48f; // 格/秒²
    public const float GroundDecel = 55f; // 格/秒²
    public const float AirAccel = 34f;    // 格/秒²
    public const float JumpHeight = 3.2f;  // 格
    public const float JumpCutMultiplier = 0.48f;
    public const float CoyoteTime = 0.10f; // 秒
    public const float JumpBuffer = 0.12f; // 秒
    public const float ClimbSpeed = 3.5f;  // 格/秒
    public const float PlayerW = 12f;      // px
    public const float PlayerH = 22f;      // px
    // 文档没给重力，实现上取 40 格/秒²：起跳速度 = sqrt(2·g·跳高) ≈ 16 格/秒，恰好跳 3.2 格。
    public const float Gravity = 40f;      // 格/秒²
    public const float MaxFallSpeed = 18f; // 格/秒

    // —— 层级（7、14）——
    public const int LevelCount = 3;
    public static readonly float[] LevelSpeed = { 1.0f, 1.25f, 1.5f };       // 危险速度倍率
    public static readonly float[] LevelCloseScale = { 1.0f, 0.8f, 0.65f };  // 合拢时间倍率
    public const int RoomsPerLevel = 3;            // 每层 3 间 + 井台（三层一致）

    // —— 危险（14）——
    public static readonly float[] RockPeriod = { 3.0f, 2.4f, 2.0f }; // 每条落点一块的周期（秒）
    public const float RockTelegraph = 0.8f;       // 前兆（秒）
    public const int RockLanesMin = 3;
    public const int RockLanesMax = 4;
    // 水屋合拢时间（秒）。2026-12-17 第二轮试玩反馈「涨水时间慢点」：原 50/40/32.5 → 65/52/42。
    public static readonly float[] WaterClose = { 65f, 52f, 42f };
    // 灯芯房醒法合拢时间 = 普通房 85%（原 60%）。2026-12-17 同步调慢：浅井醒水 55.25 秒 / 暗河 44.2 秒。
    public const float WickWakeCloseRatio = 0.85f;
    public const float TelegraphMin = 2f;          // 大变动前兆 2–4 秒
    public const float TelegraphMax = 4f;

    // —— 内容密度（7.1、5.3）——
    public const int RelicsPerLevelMax = 3;   // 每层每趟最多出现的未入架旧物
    public const float ToolSpawnChance = 0.30f; // 每间普通房刷一件用具的概率（灯芯房不刷）
    public const float ShadowTouchRadius = 0.6f; // 格（影屋，掩灯实验用）

    // —— 存档 ——
    public const int SaveVersion = 1;
    public const string SaveKey = "jingdeng_save_v1";
}
}
