# 《井灯》DeepSeek-Flash-1214 执行指导方案 v1

> **适用对象**：`DeepSeek-Flash-1214`（规则层/表现层执行角色）。
> **配套总纲**：`docs/项目蓝图-v2.md`（2026-12-18 拍板版）。
> **使用方式**：**每次会话只派发 1 张工单（T1 → T6 严格串行）**。每张工单做完后，停下来按「交付格式」汇报，由独立审查角色（M4 或干净新会话）验收 PASS 后再派下一张。

---

## 0. 给执行模型的硬性铁律（开工前必读）

1. **只做当前工单**：严禁顺手改其他工单的内容，严禁引入 M4 范围外机制（影屋/风屋/根屋/短绳/铜铃/AI）。
2. **C# 9 铁律**：Unity 6 的脚本编译为 C# 9。**严禁使用**文件级命名空间（`namespace X;`）、`global using`、`record struct`、列表模式匹配等 C# 10+ 语法。
3. **规则层铁律**：`JingDeng/Assets/Scripts/Core/` 下**严禁** `using UnityEngine;`、**严禁** `System.Random`（随机一律走 `Rng`）、**严禁**读 `DateTime`/`Environment.TickCount`。
4. **不要复制源码**：`tools/CoreLib/JingDeng.Core.csproj` 用通配符直接链接 `JingDeng/Assets/Scripts/Core/**/*.cs`，新增 `.cs` 放进 `Core/` 即可被 dotnet 与 Unity 同时编译，不要往 `tools/` 复制副本。
5. **不改设计稿与旧契约**：不要修改 `03-井灯玩法设计-v0.3.md` 和 `docs/开发契约-*.md`；偏差统一记入汇报（或更新 `docs/交接说明-v2.md` 的偏差表）。
6. **验证命令**：
   - 规则层快测（每次改动必跑）：
     ```powershell
     cd "./tools\CoreTests"
     dotnet test --nologo
     ```
   - Unity 编译与 EditMode 测试（触及 `Assets/Scripts/Game/` 且 Unity 编辑器已打开时必跑；**不要用 `unity test`**）：
     ```powershell
     unity recompile "./JingDeng"
     unity cmd test run --mode editor --project-path "./JingDeng"
     ```
7. **防卡死规则**：单张工单如果连续 3 次修不掉同一编译/布局问题，立刻停止并输出当前错误日志与已改文件清单，不要胡乱删测试或硬凑代码。

---

## 1. 当前工程现场诊断（T1 必须先解决的已知断口）

2026-12-18 00:17 有 4 个文件改了一半（`Core/Items.cs`、`Core/Tuning.cs`、`Core/Types.cs`、`Game/GameController.cs`），导致当前 `dotnet test` 无法编译。已定位全部断口如下：

| 位置 | 现状 / 报错 | 处理方式（归入 T1） |
|---|---|---|
| `Core/Items.cs:117` | `Relic("spool", ..., 1)` 与 `RelicsByLevel(0)` 含 `"spool"` 矛盾 | 按设计 9，线轴属浅井（Level 0），改回 `0` 并修正注释 |
| `Core/Levels.cs:29, 155` | 引用已删的 `Tuning.BottomPlaceholderRooms`、`ItemCatalog.SliceRelicsByLevel` | 改为全 3 层 `Tuning.RoomsPerLevel`（3 间）与 `ItemCatalog.RelicsByLevel` |
| `Core/Rooms.cs:309, 383` | 引用已删的 `SliceRelicsByLevel` / `SliceWickByLevel` | 改为 `ItemCatalog.RelicsByLevel` / `ItemCatalog.WickByLevel` |
| `Core/Ending.cs` | 文件尚不存在，但 `GameController.cs:37,489` 已调用 `Ending.CanLight(Save)` | 新建 `Core/Ending.cs` |
| `Core/Save.cs` | `SaveData.LampLit` 尚未进 `ToText` / `FromText` | 补 `lamp_lit` 读写（缺键默认 `false`，兼容旧存档） |
| `Game/HubUI.cs:308, 564, 574` | 引用已删的 `def.InSlice` / `SliceWickByLevel` / `SliceRelicsByLevel`，无结局屏 | 改为 3 灯芯 + 12 旧物全开放，补「点亮旧灯」交互与 `Screen == "ending"` 画面 |
| `Tests/EditMode/FoundationTests.cs` & `WorldTests.cs` | 断言旧的 `Slice*` 接口与井底 1 间房 | 同步改为 3 层全量断言并补 `Ending` 与 `lamp_lit` 测试 |

---

## 2. 原子化工单清单（按顺序执行，每次只派 1 张）

---

### 工单 T1（阻断优先）：补齐 3 层全量 + 结局闭环并恢复全绿

**目标**：修通全部编译错误，跑通 3 层 × 3 间、12 旧物、3 灯芯、点亮旧灯进入结局屏、结局后回井继续收集的完整闭环。

**允许修改的文件**：
- `JingDeng/Assets/Scripts/Core/Items.cs`（仅修正 `spool` 的 `Level` 为 `0`）
- `JingDeng/Assets/Scripts/Core/Ending.cs`（**新建**）
- `JingDeng/Assets/Scripts/Core/Save.cs`
- `JingDeng/Assets/Scripts/Core/Levels.cs`
- `JingDeng/Assets/Scripts/Core/Rooms.cs`
- `JingDeng/Assets/Scripts/Core/Trip.cs`
- `JingDeng/Assets/Scripts/Core/PlatformView.cs`
- `JingDeng/Assets/Scripts/Game/HubUI.cs`
- `JingDeng/Assets/Tests/EditMode/FoundationTests.cs`、`WorldTests.cs`、`CoreTests.cs`、`SpiritTests.cs`、`IntegrationTests.cs`

**严禁修改**：`Core/Tuning.cs`、`Core/Types.cs`、`Core/Physics.cs`、`Game/GameController.cs`（如确实缺口，停下来上报）。

**精确实现规格**：
1. **`Core/Items.cs`**：第 117 行 `Relic("spool", "线轴", 1, "sewing", 0);`（与设计 9 表格和 `RelicsByLevel(0)` 一致）。
2. **新建 `Core/Ending.cs`**（纯 C#，命名空间 `JingDeng.Core`）：
   - `public sealed class EndingData { public int MemoryCount; public int CompletedGroups; public int MissingRelics; public string Title; public string Body; public string Closing; }`
   - `public static bool CanLight(SaveData save)`：返回 `save != null && !save.LampLit && save.WickDelivered != null && save.WickDelivered.Length >= 3 && save.WickDelivered[0] && save.WickDelivered[1] && save.WickDelivered[2]`。
   - `public static int MemoryCount(SaveData save)`：统计 `M1/M2/M3` 为真的个数（0..3）。
   - `public static int CompletedGroupCount(SaveData save)`：按 `ItemCatalog.ShelfGroups` 统计已集齐组数（0..3）。
   - `public static int MissingRelicCount(SaveData save)`：共 12 件旧物减去已入架且合法的旧物数（下限 0）。
   - `public static EndingData Build(SaveData save)`：按设计 9 分档（记忆数 0 / 1 / 2 / 3 各一段标题与正文；失物组数 0 组 / 1–2 组 / 3 组各一句收尾），文案先用克制、符合《井灯》语气的占位定稿（中文，每段 80–160 字）。
3. **`Core/Save.cs`**：
   - `ToText` 增加 `Line(sb, "lamp_lit", s.LampLit ? "true" : "false");`
   - `FromText` 增加 `save.LampLit = ParseBool(map, "lamp_lit", false);`（旧存档无该键时默认 `false`）。
4. **`Core/Levels.cs` & `Core/Rooms.cs`**：
   - `Levels.RoomCount(int levelIndex)`：0/1/2 均返回 `Tuning.RoomsPerLevel`（3），越界返回 0。
   - `Levels.SliceRoomSpecs`（可改名内部方法为 `LevelRoomSpecs`）：
     - Level 0：`relic_a` → `rock_a` → `wick_a`（未交付时醒水）
     - Level 1：`relic_b` → `water_a` → `wick_b`（未交付时醒水或落石）
     - Level 2（井底）：`relic_bottom`（`relic`）→ `water_a`（`water`）→ 随机选 `wick_a` 或 `wick_b`（`type = delivered ? "relic" : "wick"`, `wake = delivered ? null : rng.Pick(new[] { "water", "rock" })`）。
       *理由*：直接复用已经过 2 格身体可达性验证的布局，避免新画 ASCII 图引入卡墙 bug；Level 2 的速度倍率 `1.5×`、水合拢 `42s`、落石周期 `2.0s` 会自动生效。
   - `Levels.PlanLevel` 与 `Rooms.Build` 中的 `SliceRelicsByLevel` / `SliceWickByLevel` 全部替换为 `ItemCatalog.RelicsByLevel` / `ItemCatalog.WickByLevel`。
   - `AllLevels[2]` 的 `Pool` 改为 `new[] { "relic", "water" }`、`Wake` 改为 `new[] { "water", "rock" }`。
5. **`Core/Trip.cs` & `Core/PlatformView.cs`**：
   - `BothWicksDelivered` 改为 `AllWicksDelivered`（判定 `WickDelivered.Length >= 3 && [0] && [1] && [2]`），确保三枚灯芯全部入架后，若玩家此前分趟带回导致 `M3 == false`，仍可在暗河/井底井台补得 M3。
6. **`Game/HubUI.cs`**：
   - 删掉 `SliceWickCount` / `SliceRelicCount` / `def.InSlice` 引用；失物架标题固定为 `失物架（12 格 · 3 组）`，空槽统一显示 `空`；旧灯按 3 枚显示（`灯芯 N/3`）。
   - 当 `_gc.CanLightLamp` 为真时：旧灯卡片边框高亮金色，显示「旧灯可以点亮了」与缺失旧物提示（例如「还差 X 件旧物，也可先点亮」），井口提供明确按键触发 `_gc.LightLamp()`（建议复用 `use_item` 键 `F` / 手柄 `X`，在底部 `HintBar` 显示 `[F] 点亮旧灯`，与 `[E] 出发`、`[Q] 和灯灵说话` 不冲突！）。若 `Save.LampLit == true`，旧灯卡片显示「旧灯已点亮（可继续补全失物架）」。
   - 在 `HubUI` 内新增 `_endingRoot`（当 `_gc.Screen == "ending"` 时激活，隐藏 `_hubRoot` 与 `_resultRoot`）：展示 `Ending.Build(_gc.Save)` 的标题、正文、收尾、记忆数与失物架统计，底部 `HintBar` 显示 `[E] 回到井口（继续探索）`，按 `confirm` 调用 `_gc.BackToHub()`。
   - **布局安全约束**：所有面板在 `320×180` 及编辑器 `369×156` 虚拟画布下不越界、不重叠。
7. **测试同步与新增**：
   - 更新 `FoundationTests.cs` / `WorldTests.cs` 中受 `Slice*` 和井底 3 间影响的断言。
   - 新增测试覆盖：`Ending.CanLight`（缺任意 1 芯 false、3 芯未点 true、已点 false）、`Ending.Build` 记忆与失物分档、`Save` 的 `lamp_lit` 往返与旧档兼容、Level 2 产 3 间且含 `wick_2`、全 12 件旧物分布与 `spool` Level==0 一致性。

**T1 验收标准**：
- `dotnet test --nologo` 100% 全绿（0 Error，0 Failed）。
- Unity `recompile` 0 Error，`unity cmd test run --mode editor` 全绿。
- 实机截 2 张图确认：`t1-hub-can-light.png`（三芯集齐井口）、`t1-ending.png`（点亮旧灯结局屏）。

---

### 工单 T2（规则小增）：井台界面直接使用油壶

**目标**：允许玩家在井台按 `use_item`（`F` / 手柄 `X`）直接使用背篓或灯匣里的油壶补 2 格油（设计 13「有备而来」），并立即刷新余量与看前路门槛。**灯油 0 维持进房即灭，不动 `Oil` 失败逻辑。**

**允许修改的文件**：
- `JingDeng/Assets/Scripts/Core/Trip.cs`
- `JingDeng/Assets/Scripts/Core/PlatformView.cs`
- `JingDeng/Assets/Scripts/Game/GameController.cs`
- `JingDeng/Assets/Scripts/Game/PlatformUI.cs`
- `JingDeng/Assets/Tests/EditMode/CoreTests.cs`、`SpiritTests.cs`

**精确实现规格**：
1. **`Core/Trip.cs`**：
   - `HasOilPot` 抽为 `public static bool HasOilPot(TripState trip)`：同时检查 `trip.Pack` 与 `trip.Box` 是否含 `"oil_pot"`。`CanScout` 改为调用它。
   - 新增 `public static OpResult UseOilPotOnPlatform(TripState trip)`：
     - 前置检查：`trip == null || trip.Phase != "platform"` 返回 `Fail(trip, "not_platform")`；
     - 若 `trip.Oil >= Tuning.OilMax` 返回 `Fail(trip, "oil_full")`；
     - 取用顺序：① 若 `trip.Pack[trip.Selected]` 是 `oil_pot` 则移除它；② 否则从 `trip.Pack` 栈顶向下找第一只 `oil_pot` 移除并重算 `trip.Selected`；③ 否则若 `trip.Box != null && trip.Box.Id == "oil_pot"` 则置 `trip.Box = null`；④ 都无则返回 `Fail(trip, "no_oil_pot")`；
     - `Oil.Add(trip, Tuning.OilPot, "use_tool")`；记日志 `"tool_used"`；返回 `Success(trip, usedItem)`。
2. **`Core/PlatformView.cs`**：
   - 内部 `HasOilPot(TripState trip)` 同步检查 `trip.Pack` 与 `trip.Box`（保证灯匣里有油壶时，余量 0 的副标题与看前路门槛都正确识别）。
3. **`Game/GameController.cs`**：
   - 新增公共方法 `public OpResult UseOilPotOnPlatform()`：仅当 `Screen == "platform" && Trip != null && !ScoutPreviewOn` 时调用 `TripRules.UseOilPotOnPlatform(Trip)`；若 `r.Ok` 播音效 `AudioFx.Play("pickup", 0.65f)`（或合适短音）并触发 `StateChanged?.Invoke()`；若失败且 `r.Reason == "oil_full"` 可 `RaiseHint` 或返回结果给 `PlatformUI` 弹短提示。
4. **`Game/PlatformUI.cs`**：
   - 在 `!_previewOn && !_gc.Paused` 时监听 `InputBindings.Instance.Pressed("use_item")`，调用 `_gc.UseOilPotOnPlatform()`；成功时显示短 notice `"用了油壶，灯油 +2"` 并 `Refresh()`；满油时显示 `"灯油已满"`。
   - `_keyHintBar`：当 `TripRules.HasOilPot(_gc.Trip) && _oilNow < Tuning.OilMax` 时，追加 `[use_item] 用油壶 (+2油)` 键帽提示（签名纳入 `hasPot` 与 `oilFull` 状态，避免漏刷新）。
5. **测试**：在 `CoreTests.cs` / `SpiritTests.cs` 补 6+ 测试：背篓选中油壶优先消耗、背篓非选中油壶消耗、灯匣油壶消耗、满油拒绝、无油壶拒绝、非井台阶段拒绝、灯匣油壶解锁 `CanScout` 与余 0 副标题。

**T2 验收标准**：
- `dotnet test --nologo` 与 Unity EditMode 全绿。
- 实机验证：带 1 只油壶在灯匣抵达暗河井台（余 0）→ 键帽条显示用油壶 → 按 `F` 后油量 +2、灯匣变空、余量变正、看前路解锁；截图 `t2-platform-oilpot.png`。

---

### 工单 T3（M2.5 第一棒）：房间 HUD 减法 + 环境视觉引导

**目标**：终结「房间顶部三层叠字挡屏 + 目标与气泡复读 + 小光圈看不到落石前兆」三大体感痛点。

**允许修改的文件**：
- `JingDeng/Assets/Scripts/Game/HudView.cs`
- `JingDeng/Assets/Scripts/Game/RoomView.cs`
- `JingDeng/Assets/Scripts/Game/GameController.cs`（仅如需暴露查询属性，尽量不改）

**严禁修改**：`Core/` 下全部文件（保持 100% 规则测试无须改动）。

**精确实现规格**：
1. **`Game/HudView.cs`（HUD 大减法）**：
   - **移除常驻目标横幅 `_objectiveRoot`**：不再在房间顶部常驻显示 `"现在：搜旧物…"` 或 `"水涨上来了！从右侧梯子…"` 大字条（`BoxOpen` 暂停提示已由 `BoxPanelUI` 右上角承担，不重复显示）。
   - **消除复读与叠字**：房间内顶部中区只保留**一条单行轻量气泡**（放在 `(0, -24)`，高 `16`，半透明暗底 `alpha 0.65`）：
     - 当有首趟引导句（`Tutorial.Next`）时，优先在**同一位置**用金色显示引导句（不额外再叠第二行）；
     - 危险爆发（`wick_taken` 醒水/醒落石、进水屋）时，灯灵只喊一句简短有情绪的提示（如 `"水涨起来了，快往上跑！"`），不再复读路线说明书。
   - **隐藏无效键位提示**：在 `RefreshHint()` 中，**移除常驻的 `按住 Shift 掩灯`**（当前无影屋机制，切片/M2.5 显示该键只会误导玩家）；`选格 / 丢弃` 仅在背篓非空时显示，`使用油壶` 仅在选中格是油壶时显示。
2. **`Game/RoomView.cs`（环境视觉引导，替代文字指路）**：
   - **出口门暖光**：在出口门 `Door` 上叠加一个低亮度暖金径向柔光（`sortingOrder = OrderDoor + 1`，随时间缓慢呼吸 `alpha 0.25..0.45`），且**额外加一层压在 `LightMask` 之上的极微弱穿透光点**（`sortingOrder = LightMask.Order + 2`，半径约 `0.8` 格、`alpha 0.22..0.38`），让玩家在暗处能隐约感知出口方位，不再靠文字写“往左跑”。
   - **灯芯呼吸光晕**：房间内未拿走的 `Wick` 同样自带暖白呼吸柔光 + 轻微穿透暗角微光（`alpha 0.30..0.55`），拿走后立即熄灭。
   - **落石地面落灰预警点（关键体验修复）**：
     - 现有 `UpdateRocks` 仅在顶行 `Ty = 1` 画闪烁灰尘，光圈小时玩家根本看不见。
     - 改造：当某落石处于前兆期（`!r.Falling`）时，沿该列 `r.Tx` 向下找到玩家当前行下方或该列最底部的实心/平台落点行 `floorTy`（或在每一处可站立表面上方 1 格），**在落点地面同步画一簇闪烁碎灰 + 一道极细淡色竖向预警虚线/光丝**（`alpha 0.25..0.55`，`OrderRock`）。这样无论玩家站在房间哪一层、光圈多大，只要落石要砸到附近，脚下/头顶就能直观看见预警！

**T3 验收标准**：
- `dotnet test --nologo` 与 Unity EditMode 全绿。
- 实机截图对比：`t3-room-clean-hud.png`（房间视野开阔、顶部无三层叠字）、`t3-wick-glow.png`（灯芯与门微光）、`t3-rock-ground-warn.png`（落石地面预警可见）。

---

### 工单 T4（M2.5 第二棒）：2D 平台手感 + 相机反馈

**目标**：去掉“生硬匀速方块滑行 + 镜头死锁”的廉价感，建立干净爽快的像素平台手感。

**允许修改的文件**：
- `JingDeng/Assets/Scripts/Core/Tuning.cs`（仅追加手感常量，不删改已有常量）
- `JingDeng/Assets/Scripts/Core/Physics.cs`
- `JingDeng/Assets/Scripts/Game/RoomView.cs`
- `JingDeng/Assets/Scripts/Game/PlayerView.cs`
- `JingDeng/Assets/Tests/EditMode/WorldTests.cs`（补手感边界测试，确保原有 2 格可达性与跳高测试全绿）

**精确实现规格**：
1. **`Core/Tuning.cs` 新增手感常量**：
   - `public const float GroundAccel = 48f;`（格/秒²，约 0.11 秒达满速，响应快不飘）
   - `public const float GroundDecel = 55f;`（格/秒²，松手约 0.10 秒停稳，急停不打滑）
   - `public const float AirAccel = 34f;`（空中微调）
   - `public const float JumpCutMultiplier = 0.48f;`（上升期松开跳跃键时，`Vy *= 0.48f` 实现可控短跳/长跳）
2. **`Core/Physics.cs`**：
   - 水平速度改为向 `targetVx = dirX * walkPx` 按 `GroundAccel/GroundDecel/AirAccel * Tile * dt` 平滑趋近（`MoveTowards` 写法，不引 UnityEngine）。
   - 上升期间（`!p.OnLadder && p.Vy < 0f`）检测到跳跃键从按住变为松开（`!jump && prevJumpHeld`）时，将 `p.Vy *= Tuning.JumpCutMultiplier`。
   - **兼容检查**：按住跳到底仍能精确达到 `JumpHeight = 3.2` 格；现有 `WorldTests` 中的物理测试必须全部通过（若旧测试里单帧测 `Vx` 期望瞬间满速，需核对测试意图并在汇报里显式说明，不要偷偷删断言）。
3. **`Game/RoomView.cs`（相机平滑 + 轻前瞻 + 震屏）**：
   - 替换 `CenterCameraOnPlayer()` 的硬绑定：`OnRoomChanged()` 时瞬间对齐玩家（避免换房甩镜头），之后 `LateUpdate()` 用指数阻尼平滑追踪 `target = playerCenter + (facing * 1.1f, 0.25f)`（`SmoothSpeed = 9f`），并把相机中心轻度钳制在房间边界内（房间宽度大于视口时边缘不露大片纯黑死区）。
   - 新增公开或订阅受击事件触发短震屏：当 `LogAdded` 收到 `"rock_hit"` 时触发 `0.18s`、幅度 `0.18` 格的衰减震屏；涨水房间启动后给极轻的 `0.03` 格低频微抖（不晕屏）。
4. **`Game/PlayerView.cs`**：
   - 订阅 `LogAdded`，收到 `"rock_hit"` 时让角色精灵短促闪红白 `0.22s`（2 次闪烁），增强受击反馈。

**T4 验收标准**：
- `dotnet test --nologo` 与 Unity EditMode 全绿（特别确认 `WorldTests` 全量可达性与跳高通过）。
- 新增单元测试：按住跳跃达满高 vs 提前松手短跳高度更低；地面加速/松手减速单调收敛且不超速。

---

### 工单 T5（M2.5 第三棒）：井下氛围、背景层与灯灵形象

**目标**：去掉“黑屏上浮砖块”与“灯灵是纯黄方块”的原型观感。

**允许修改的文件**：
- `JingDeng/Assets/Scripts/Game/RoomView.cs`
- `JingDeng/Assets/Scripts/Game/LightMask.cs`
- `JingDeng/Assets/Scripts/Game/PlayerView.cs`
- `JingDeng/Assets/Scripts/Game/HubUI.cs`
- `JingDeng/Assets/Scripts/Game/PlatformUI.cs`

**精确实现规格**：
1. **`Game/RoomView.cs`（背景砖墙 + 三层色调）**：
   - 在房间内部区域（`1..W-2, 1..H-2`）铺一层暗色背景墙（`sortingOrder = OrderWall - 5`，复用 `tile_wall` 精灵并乘暗色调色，避免额外美术阻塞）：
     - 浅井（Level 0）：冷灰青 `Color(0.26f, 0.30f, 0.36f, 1f)`
     - 暗河（Level 1）：幽蓝绿 `Color(0.18f, 0.30f, 0.34f, 1f)`
     - 井底（Level 2）：暗赤褐 `Color(0.32f, 0.22f, 0.22f, 1f)`
   - 前景 `tile_wall` 也按层级轻度叠色（浅井原色 / 暗河偏冷青 `0.85, 0.95, 1.0` / 井底偏暗暖 `1.0, 0.88, 0.84`），让玩家一眼分辨自己下到了哪一层。
   - 房间内加 12–18 颗轻量程序化飘尘微粒（复用 1×1 白像素小点，缓慢漂浮 + 柔和 alpha 呼吸，`sortingOrder = OrderItem - 1`，自然受 `LightMask` 遮罩，只在灯光照到时显现）。
2. **`Game/LightMask.cs`（灯火呼吸波动）**：
   - 在计算目标半径时叠加极轻的复合正弦微抖（幅度 `±0.12` 格，频率 ~2.3Hz + 5.7Hz；`Oil == 1` 低油时略加快并微增幅度至 `±0.18` 格表现火苗将熄），避免每帧全贴图重绘卡顿：可将 `Bake` 改为固定一张标准单位径向渐变贴图，**运行时直接改 `_maskGo.transform.localScale` 来缩放光圈**（性能提升一个数量级，且波动完全丝滑！）。
   - *注意*：若改用单张贴图 + `localScale`，确保外围有单独 4 块黑边遮挡板覆盖屏幕四角，避免光圈缩小时遮罩边缘穿帮！
3. **灯灵视觉形象（替换纯黄方块）**：
   - **`PlayerView.cs`**：在角色肩后方（水平落后 `facing * -0.55f`、高 `0.45f`）加一个延迟平滑跟随的小像素灯火 `SpiritWisp`（程序化生成的 8×10 像素暖金小火苗贴图 + 外层微光晕，上下轻盈漂浮；低油 `Oil <= 1` 时缩小偏橙红；掩灯时收暗）。
   - **`HubUI.cs` & `PlatformUI.cs`**：把 `Portrait` 处的纯黄方块替换为同一套程序化像素灯灵头像（16×16 像素灯火带一对小黑点眼睛，或优先从 `ArtLibrary.Get("spirit_portrait")` 加载，缺图时用程序化像素火苗图，不再用纯色矩形）。

**T5 验收标准**：
- `dotnet test --nologo` 与 Unity EditMode 全绿。
- 实机截图目检：`t5-shallow-bg.png`、`t5-dark-bg.png`、`t5-bottom-bg.png`（三层色调 + 背景砖墙 + 飘尘 + 跟随小灯火）、`t5-hub-spirit.png` & `t5-platform-spirit.png`（灯灵像素头像替代黄方块）。

---

### 工单 T6：打包新 Windows x64 独立试玩版与交接归档

**目标**：把 T1–T5 全部成果打成干净的 Windows x64 分发包，准备进入 M3 真人试玩。

**步骤**：
1. 跑 `tools/agent-scripts/reset-save.cs` 清空编辑器脏存档；确认 `dotnet test` 与 Unity EditMode 全绿。
2. 关闭 Unity 编辑器（释放工程锁），按 `交接说明-v2.md` 的纯 ASCII 临时目录流程执行 `unity build --target StandaloneWindows64`。
3. 拷回 `Builds/Windows/`，重新打 `Builds/JingDeng-Windows-x64.zip` 与 `Builds/JingDeng-Source.zip`。
4. 启动 `Builds/Windows/JingDeng.exe` 做启动冒烟并检查 `Player.log` 无 Exception。
5. 更新 `docs/交接说明-v2.md`（或新建 `v3`）登记本次全部变更与偏差。

---

## 3. 每张工单的固定派发模板（直接复制给 DeepSeek-Flash-1214）

```text
请先阅读 docs/项目蓝图-v2.md 和 docs/DeepSeek-Flash-1214执行指导方案-v1.md。
本次只执行【工单 T1】（不要做 T2–T6）。

硬性要求：
1. 严格遵守第 0 节铁律（C# 9、Core 不引 UnityEngine、不改设计稿与契约）。
2. 只修改本工单“允许修改的文件”清单中的文件；若必须改动其他文件，先停下来说明原因。
3. 完成后必须实际运行：
   - cd tools/CoreTests && dotnet test --nologo
   - （若编辑器已开）unity recompile 与 unity cmd test run --mode editor
   - 按验收标准截取实机图。
4. 汇报格式固定为：
   - 修改文件清单（每文件 1 句改了什么）
   - 实际运行的命令与原样关键输出
   - 截图路径清单
   - 未验证项 / 遗留风险（没测的必须直说，不要糊弄）
```

## 4. 独立验收提示（每张工单做完交给 M4 / 新会话）

- 每完成一张工单，把执行角色的汇报交给只读审查角色（M4 或干净新会话）对照本指导方案的「精确实现规格」与「验收标准」给 `PASS / PARTIAL / FAIL`。
- 只有拿到 `PASS` 后，才做一次本地 commit 并派发下一张工单。
