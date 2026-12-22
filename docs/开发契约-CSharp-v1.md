# 《井灯》首版切片 · C# 开发契约 v1

本文件是 C# 版各子代理共同遵守的接口约定。**设计依据只有一个**：`03-井灯玩法设计-v0.3.md`（现行版本，第 18 节是 v0.3 新增的结论，务必先读）。

> 规则层用 C# **重写**（用户决定）。工作区里已有的 JS 版（`src/core/`、`tests/*.test.js`）是**跑通过 108 项测试的对照实现**，
> 规则细节拿不准时以它为准，但不要把 JS 的结构硬搬过来——按 C# 的习惯写。
> JS 契约 `docs/开发契约-v1.md` 仍然有用（数据形状、事件 key 表、验收思路），本文件是它的 C# 版本。

## 0. 硬约束

- Unity 6000.3.30f1（Unity 6.3 LTS），工程在 `JingDeng/`。
- **规则层不依赖 UnityEngine**：`Assets/Scripts/Core/` 下的代码只用 `System` 命名空间，不引用 `UnityEngine` / `UnityEditor`，
  这样它既能在 Unity 里跑，也能在 Unity 之外用 `dotnet` 编译和测试。
- 命名空间统一 `JingDeng.Core`；测试命名空间 `JingDeng.Core.Tests`。
- **语言版本是 C# 9**（Unity 6 的 Roslyn）。不要用文件级命名空间（`namespace X;` 是 C# 10）、`global using`、`record struct`、
  参数空检查等 C# 10+ 语法；一律用块级命名空间 `namespace JingDeng.Core { ... }`。
  主持已在 Unity 之外用 `dotnet` 按 `netstandard2.1` + `LangVersion 9.0` 编译规则层，越界的语法会当场报错。
- 时间单位**秒**，规则函数接收 `dt`，不读时钟。
- 随机数只用 `Rng`（可复现），**禁止 `System.Random` / `UnityEngine.Random`**。
- 数值集中在 `Tuning.cs`，对应设计第 10、14 节。**不要改这个文件**，需要新数值在汇报里写「建议 Tuning 增加 X」。
- `Tuning.cs`、`Items.cs`、`Rng.cs`、`Types.cs` 由主持写好，**只读不改**。
  `Types.cs` 放**全部共用数据形状**（契约第 1 节的类型 + 各组接口用到的辅助类型），已经声明为 `partial`；
  需要新增字段时在**自己的文件**里写 `public sealed partial class Xxx { ... }` 扩展，不要改 `Types.cs`。
- 每组有独立的 dotnet 验证工程：`tools/scratch-<A|B|C>/`（`Core/` 编译地基 + Types + 本组文件，`Tests/` 跑本组测试）。这三个是开发期各子代理的临时验证工程（可删），未随本仓库收录；仓库保留的通用验证工程是 `tools/CoreLib/` 与 `tools/CoreTests/`。
  在自己那组的 `Tests/` 目录下跑 `dotnet test` 即可验证；**不要动** `tools/CoreLib`、`tools/CoreTests` 和别人的 scratch 目录。
- 中文注释；不写 emoji；不写 TODO 冒充完成。
- **不要启动 Unity**（不要跑 `Unity.exe`、不要用 `unity` CLI 的 open / create）。编译与测试由主持统一做。
- 不得越界写别人的文件（所有权见第 6 节）。

## 1. 数据形状

```csharp
namespace JingDeng.Core
{
    public enum ItemKind { Relic, Tool, Wick }

/// 一件物品的实例。不可变；需要完整定义时查 ItemCatalog。
public sealed class Item
{
    public string Id { get; }
    public string Name { get; }
    public ItemKind Kind { get; }
    public int Size { get; }          // 占格：1 或 2
}

/// 跨趟存档（唯一持久化的东西）。标记 [System.Serializable]。
public sealed class SaveData
{
    public string SpiritName;
    public string SpiritMood;                     // "calm" | "wary" | "glad"
    public bool M1, M2, M3;                       // 已想起的三段记忆
    public List<string> Shelf;                    // 失物架已入架的旧物 id
    public bool[] WickDelivered;                  // 三层灯芯是否已带回
    public Item Box;                              // 灯匣里跨趟保留的那一件（可空）
    public Dictionary<string, string> Keybinds;   // 改键
    public string SpiritFreq;                     // "quiet" | "normal" | "chatty"
    public bool TutorialOn;
    public int Trips, Failures;
    public string LastFailReason;                 // 可空
}

/// 一趟的运行时状态（不存档）。
public sealed class TripState
{
    public int Seed;
    public string Phase;              // "room" | "platform" | "settled"
    public int LevelIndex;            // 0 浅井 / 1 暗河 / 2 井底
    public int RoomIndex;
    public int Oil;                   // 0..5
    public List<Item> Pack;           // 背篓栈：**末尾是顶件**
    public int Selected;              // 选中格（Pack 下标）
    public Item Box;                  // 灯匣
    public int Streak;                // 连燃
    public int WicksThisTrip;
    public RoomInstance Room;
    public bool Scouted;
    public List<Item> LostItems;      // 本趟被井影 / 根须拿走的
    public TripResult Result;
    public List<LogEntry> Log;
}

public sealed class LogEntry { public int T; public string Event; public string Detail; }

public sealed class TripResult
{
    public string Kind;               // "return" | "fail"
    public string Reason;             // oil_out / water / rock_out / wind
    public List<string> ShelfAdded;
    public List<int> WickDelivered;
    public Item BoxKept;
    public List<Item> Lost;
}

/// 房间实例（运行时，可变）。
public sealed class RoomInstance
{
    public string Type;               // "relic" | "rock" | "water" | "wick"
    public string Wake;               // 灯芯房醒法；普通房为 null
    public int LevelIndex, Index;
    public string LayoutId;
    public int W, H;
    public string[] Tiles;            // ASCII 行（只读）
    public GridPos Spawn, Exit;
    public List<Pickup> Pickups;
    public WickSlot Wick;             // 可空
    public List<Drop> Drops;          // 落石掉落 / 主动丢弃，可捡回
    public List<RockLane> RockLanes;
    public WaterState Water;          // 可空
    public bool Awake;
    public float Elapsed;
}

public struct GridPos { public int Tx, Ty; }
public sealed class Pickup { public Item Item; public int Tx, Ty; public bool Hidden; public bool Taken; }
public sealed class WickSlot { public Item Item; public int Tx, Ty; public bool Taken; }
public sealed class Drop { public Item Item; public int Tx, Ty; }
public sealed class RockLane { public int Tx; public float Period, Phase; }
public sealed class WaterState { public int StartRow, EndRow; public float Duration, Level; }
```

**三条「去向」规则在实现上是同一件事**（18.5）：旧物回池 = 不进 `SaveData.Shelf`；灯芯回原位 = 不进 `WickDelivered`；
用具消失 = 用具从不进存档，只有灯匣里那一件例外。所以**不需要额外的「物品池」对象**，但必须有测试证明这三条成立。

## 2. A 组：规则核心（`Backpack.cs` `Oil.cs` `Trip.cs` `Save.cs`）

### Backpack.cs（18.2：背篓是栈，不能换位）
```csharp
public static class Backpack
{
    public static int UsedSlots(IReadOnlyList<Item> pack);
    public static bool CanAdd(IReadOnlyList<Item> pack, Item item);
    public static List<Item> Push(IReadOnlyList<Item> pack, Item item);      // 压到顶；放不下返回 null
    public static Item Top(IReadOnlyList<Item> pack);                        // 顶件，空包返回 null
    public static (List<Item> pack, Item item) RemoveAt(IReadOnlyList<Item> pack, int index);  // 上面的自然下落
    public static (List<Item> pack, Item item) TakeTop(IReadOnlyList<Item> pack);              // 危险拿走顶件
    public static (List<Item> pack, Item box, Item put, Item took) SwapWithBox(IReadOnlyList<Item> pack, int index, Item box);
        // 灯匣为空 = 放入；非空 = 互换，灯匣原来的件压到背篓顶；放不进灯匣时返回 null
    public static int ReindexSelection(IReadOnlyList<Item> pack, int selected);  // 内容变化后回到顶件
}
```
**没有排序、没有两格交换、没有「把某件提到顶上」的接口**——这是设计结论。

### Oil.cs（5.1）
```csharp
public static class Oil
{
    public static void Spend(TripState trip, int amount, string reason);   // 减到 0 为止；到 0 记 oil_out，降到 1 记 oil_low
    public static void Add(TripState trip, int amount, string reason);     // 不超过 Tuning.OilMax
    public static string LightTier(int oil);                               // "large" | "mid" | "small"
    public static float LightRadius(int oil, bool wind, bool veiled);      // 格；风屋降一档；掩灯 1.5
}
```

### Trip.cs（4.1–4.3、18.2–18.5）
全部是静态函数：接收 `TripState` / `SaveData`，就地修改，返回一个小结果对象；**不引用 Levels / Rooms / PlatformView**。

```csharp
public static class Trip
{
    public static TripState Start(SaveData save, int seed);
    public static void EnterRoom(TripState trip, RoomInstance room);        // 灯油 -1；绑定房间
    public static OpResult PickUp(TripState trip, int pickupIndex);         // 放不下返回 Ok=false
    public static OpResult PickUpDrop(TripState trip, int dropIndex);
    public static OpResult TakeWick(TripState trip);                        // 拿到后 room.Awake = true
    public static OpResult HitByRock(TripState trip, GridPos? at);          // 灯油 -1；顶件掉在原地
    public static OpResult TouchedByShadow(TripState trip);                 // 顶件被拿走；空包则灯油 -1
    public static OpResult UseSelected(TripState trip);                     // 用选中格的用具（油壶 +2 油）
    public static OpResult DiscardSelected(TripState trip, GridPos? at);
    public static OpResult BoxSwapSelected(TripState trip);
    public static OpResult ReachPlatform(TripState trip, SaveData save);    // 灯油 +2；记忆判定
    public static (int need, int have, int margin) Margin(TripState trip, int nextRoomCount);
    public static bool CanScout(TripState trip, int nextRoomCount);         // 看完仍够走完，或包里有油壶
    public static OpResult Scout(TripState trip, int nextRoomCount);        // 扣 1 油
    public static void Descend(TripState trip);                             // LevelIndex++、RoomIndex = 0
    public static void ReturnToHub(TripState trip, SaveData save);          // 回井结算
    public static void Fail(TripState trip, SaveData save, string reason);  // 失败结算
}
public sealed class OpResult { public bool Ok; public string Reason; public Item Item; public int Oil; }
```

**记忆判定**在 `ReachPlatform` 里：M1 = 暗河井台（LevelIndex == 1）、M2 = 井底井台（LevelIndex == 2）、M3 = 踏上井台时 `WicksThisTrip >= 2`；
达成即写进 `SaveData`（之后失败也不丢）。`Streak` 在 `ReachPlatform` 时 +1。

**回井结算**：背篓旧物 → `Shelf`；背篓灯芯 → `WickDelivered[level] = true`；背篓用具 → 消失；
灯匣里的旧物 → 入架；灯匣里的用具 → 写回 `SaveData.Box`；`Trips++`。
**失败结算**：背篓里的东西**一律不进存档**；灯匣里那件带出（旧物入架、用具写回 `Box`）；`Failures++`、`LastFailReason`。
每次状态变化往 `trip.Log` 记一条，事件名用第 8 节的 key。

### Save.cs
```csharp
public static class Save
{
    public static SaveData CreateDefault();
    public static string ToText(SaveData save);       // key=value 文本，不依赖任何 JSON 库
    public static SaveData FromText(string text);     // 坏数据返回 CreateDefault()
}
```

## 3. B 组：世界（`Rooms.cs` `Levels.cs` `Physics.cs`）

### Rooms.cs
- 房间用 **ASCII 网格**写死布局。图例：`#` 岩壁（实心） `.` 空 `=` 单向平台 `H` 梯子 `P` 出生点 `E` 出口门
  `o` 物品位 `D` 暗处物品位（只有大光圈照得出来） `T` 用具位 `W` 灯芯 `R` 落石落点。
- 尺寸：普通房 28–40 × 16–22 格；灯芯房 24–30 × 12–14 格；四周封闭。
- **灯芯必经（18.3）**：灯芯房里的 `W` 必须在从 `P` 到 `E` 的必经处——把 `W` 当墙后 `P` 不可达 `E`，要有测试证明。
- **三套房间系统**：`relic` 无危险；`rock` 落石（3–4 条落点、周期 `Tuning.RockPeriod[level]`、相位错开、前兆 `Tuning.RockTelegraph`，
  前兆期只提示、之后匀速下落、落地消失，同一块石头只砸一次）；`water` 水屋（进入后水位从 `StartRow` 匀速升到 `EndRow`，
  用 `Tuning.WaterClose[level]` 秒；灯芯房醒成水时乘 `Tuning.WickWakeCloseRatio`；`Awake == false` 时不涨；玩家被淹 = 失败）。
- **物品放置**：每层每趟最多 `Tuning.RelicsPerLevelMax` 件未入架旧物（候选来自 `ItemCatalog.SliceRelicsByLevel`），分布在不同房间（旧物屋最多 2 件）；
  普通房按 `Tuning.ToolSpawnChance` 刷一只油壶；**灯芯房不刷用具**；已带回灯芯的层，灯芯房按普通旧物屋处理
  （`Type = "relic"`、`Wake = null`、`Wick = null`，用具位照常）。用具和旧物都进 `Pickups`，灯芯单独进 `Wick`。

```csharp
public static class Rooms
{
    public static IReadOnlyList<Layout> Layouts { get; }
    public static RoomInstance Build(RoomSpec spec, RoomContext ctx);
    public static void Update(RoomInstance room, float dt);                 // 推进 Elapsed 与水位，不碰玩家
    public static IReadOnlyList<FallingRock> RocksAt(RoomInstance room, float t);
    public static string HazardAt(RoomInstance room, PlayerBody player);     // "rock" | "water" | null
    public static bool IsPickupVisible(Pickup pickup, int oil);              // 暗处物品只有大光圈可见
}
public sealed class Layout { public string Id, Kind, Name; public int W, H; public string[] Tiles; }
public sealed class RoomSpec { public string LayoutId, Type, Wake; public int Index; public List<string> RelicIds; public bool? Tool; public bool FixedSlots; }
public sealed class RoomContext { public int LevelIndex; public Rng Rng; public SaveData Save; }
public sealed class FallingRock { public int Tx; public float Ty; public int LaneIndex; public int Id; public bool Falling; }
```

### Levels.cs
```csharp
public static class Levels
{
    public static IReadOnlyList<LevelDef> All { get; }   // 浅井 / 暗河 / 井底占位
    public static LevelPlan PlanLevel(SaveData save, Rng rng, int levelIndex, bool firstTrip);
        // 返回 { LevelIndex, HasWick, Rooms }，Rooms 是已经 Build 好的 RoomInstance（看前路要报事实）
    public static TripPlan PlanTrip(SaveData save, int seed, bool firstTrip);   // { Seed, Levels[3] }
    public static int RoomCount(int levelIndex);                                 // 井底占位是 1
}
```
切片固定顺序：浅井 = 旧物屋 → 落石廊 → 灯芯房（醒水）；暗河 = 旧物屋（另一套布局）→ 水屋 → 灯芯房（醒水或落石）；
井底 = 1 间旧物屋。`firstTrip` 时浅井旧物屋固定 2 件小旧物 + 1 只油壶，落石廊和灯芯房不刷别的（12.2）。
布局数：旧物屋 ×2、落石廊 ×1、水屋 ×1、灯芯房 ×2、井底占位 ×1。

### Physics.cs（10）
纯 C# 的 AABB 平台跳跃，1 格 = `Tuning.Tile` px。

```csharp
public sealed class PlayerBody
{
    public float X, Y, Vx, Vy;      // 碰撞盒左上角（px）
    public float W, H;              // Tuning.PlayerW / PlayerH
    public bool OnGround, OnLadder, Veiled;
    public int Facing;              // -1 / 1
    public float Coyote, JumpBuffer;
}
public struct PlayerInput { public bool Left, Right, Up, Down, Jump; }
public static class Physics
{
    public static PlayerBody CreatePlayer(GridPos spawn);
    public static void Step(PlayerBody p, RoomInstance room, PlayerInput input, float dt, int heavy);
    public static GridPos PlayerGrid(PlayerBody p);
}
```

## 4. C 组：灯灵、引导、井台逻辑（`Spirit.cs` `Tutorial.cs` `PlatformView.cs`）

### Spirit.cs（8.2：只用预设台词，不接 AI）
```csharp
public static class Spirit
{
    public static IReadOnlyDictionary<string, string[]> Lines { get; }   // 事件 key → 台词数组（占位，每句 ≤24 字）
    public static IReadOnlyList<string> EventKeys { get; }               // 契约第 8 节全部 key + 井台专用 key
    public static string PickLine(string eventKey, LineContext ctx, Rng rng);   // 没有对应 key 返回 null
    public static string Say(string eventKey, LineContext ctx, Rng rng, string freq, float sinceLastChat);
        // ISpiritVoice 的形状：切片不接 AI，永远返回预设台词；只有 "chat" 受 freq / sinceLastChat 影响
}
public sealed class LineContext { public int? Margin; public bool Bottom; public string Wake; public bool HasWick; public string Memory; public string ItemId; public string Reason; public string Group; public bool Rejected; }
```

### Tutorial.cs（12.2）
```csharp
public sealed class TutorialStep { public string Id, Trigger, Line, HudHighlight; public bool Once; }
public static class Tutorial
{
    public static IReadOnlyList<TutorialStep> Steps { get; }        // 12 条，Trigger 用事件 key
    public static IReadOnlyList<TutorialStep> For(string trigger);
    public static TutorialStep Next(TripState trip, SaveData save, string trigger);   // 关掉引导 / 非首趟 / 已说过 → null
}
```

### PlatformView.cs（18.4 的逻辑部分，不含绘制）
```csharp
public static class PlatformView
{
    public static PlatformData Build(TripState trip, SaveData save, LevelPlan nextPlan);   // nextPlan 为 null = 井底井台
    public static ScoutFacts Facts(LevelPlan nextPlan);
    public static string NextMemory(TripState trip, SaveData save);       // "m1" | "m2" | "m3" | null
    public static ScoutPreview Preview(TripState trip, LevelPlan nextPlan); // { OilAfter, Need, MarginAfter }
}
```
`PlatformData` 含：`LevelName, Oil, Need, Have, Margin, Lines[3], MemoryIcons[3], Options[3], ScoutFacts`。
规则：`Need = nextPlan.Rooms.Count`；余量 = Have − Need；余量为 0 时 `descend` 的副标题换成「油只够走到第三间」
（下一层只有 1 间时换成「油只够走到那一间」）；看前路不可用时 `scout.enabled = false` 且副标题换成「火不够亮，看不清下面。」；
`nextPlan == null` 时 `Need = 0`、`Options` 只剩 `return`、余量句换成「到井底了，这趟只能回井。」。
**不要引用 `Trip.cs` / `Levels.cs` / `Rooms.cs`**（并行开发），余量自己按规则算。

## 5. 表现层（第二波，`Assets/Scripts/Game/`）

渲染用 URP 2D + Canvas；HUD、井台界面（18.4 三段布局）、灯匣面板、井口小屋、改键（Input System）。
规则层文件一律不改。第二波的详细约定等规则层落地后再补。

## 6. 文件所有权

| 组 | 拥有的文件 | 测试 |
|---|---|---|
| 主持 | `Tuning.cs` `Items.cs` `Rng.cs` `*.asmdef` `docs/` `tools/` | — |
| A 规则核心 | `Assets/Scripts/Core/{Backpack,Oil,Trip,Save}.cs` | `Assets/Tests/EditMode/CoreTests.cs` |
| B 世界 | `Assets/Scripts/Core/{Rooms,Levels,Physics}.cs` | `Assets/Tests/EditMode/WorldTests.cs` |
| C 灯灵与井台 | `Assets/Scripts/Core/{Spirit,Tutorial,PlatformView}.cs` | `Assets/Tests/EditMode/SpiritTests.cs` |
| 主持（整合） | `Assets/Tests/EditMode/IntegrationTests.cs`、`tools/` 下的 dotnet 验证工程 | — |

## 7. 验收标准

1. 测试用 NUnit（`[Test]`），能同时被 Unity Test Framework 和 `dotnet test` 跑；**不要启动 Unity 验证**，由主持统一跑。
2. 覆盖正常路径 **和** 边界（放不下、灯油到 0、空背篓、灯匣装不下灯芯、已入架的层、失败三去向、灯匣跨趟）。
3. 自查：规则层文件里不应出现 `using UnityEngine` / `UnityEditor` / `System.Random` / `UnityEngine.Random`。
4. 导出的类型名、函数名、参数、返回形状与本契约完全一致；有偏离必须在汇报里逐条写明。
5. 汇报格式（不超过 40 行）：做了什么、导出了什么、测试覆盖了什么、与契约的偏离、没做完的、建议 Tuning 增加的数值。

## 8. 事件 key 统一表（A 组写进 `trip.Log`，C 组的台词表和引导表按这些 key 消费）

depart、enter_room、room_exit、pick_up、tool_found、box_open、box_swap、rock_seen、rock_hit、shadow_touch、
dark_hint、wick_taken、platform、choose、scout、descend、oil_low、oil_out、fail、return_hub、wick_delivered、
memory、shelf_add、group_done；另加 A 组自用的 tool_used、discard；
井台专用 key：platform_margin、platform_premonition、platform_memory、platform_choose、scout_rejected。
