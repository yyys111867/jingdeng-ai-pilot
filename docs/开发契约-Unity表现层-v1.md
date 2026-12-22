# 《井灯》Unity 表现层契约 v1

第二波（表现层）的接口与验收约定。规则层见 `docs/开发契约-CSharp-v1.md`，设计依据见 `03-井灯玩法设计-v0.3.md`。

## 0. 范围与硬约束

- 只在 `JingDeng/Assets/Scripts/Game/` 写代码；**规则层（`Assets/Scripts/Core/`）一律不改**，缺东西就在汇报里写「需要规则层补 X」。
- 引擎：Unity 6000.3.30f1 + URP 2D（工程已是 2D URP 模板）；输入用 **Input System 1.20.1**；中文文本用 **TextMeshPro**（ugui 2.0 内含），字体必须是**动态中文字体**（第 17 节）。
- 像素风：1 格 = 16 px = **1 个 Unity 单位**；视口 20×11 格 → 正交相机 `orthographicSize = 5.5`；用 URP 2D 的 Pixel Perfect Camera，参考分辨率 320×180。
- 不内嵌任何 API Key；切片不接 AI（灯灵只用 `Spirit` 的预设台词）。
- **不写美术资源**：先用纯色方块 / 简单程序化图形占位，把玩法跑通；美术与音效随切片同步做，但不阻塞规则验证。
- **不要改动 `Assets/Scripts/Core/`、`tools/`、`docs/`**。
- 验证方式：在编辑器里跑（用户会开着编辑器），并保证 `Assets/Tests/EditMode` 的测试仍然全绿。

## 1. 文件

```
Assets/Scripts/Game/
  —— 以下四个由主持写好（已通过编译），表现层只读不改 ——
  GameBootstrap.cs      场景入口：确保 GameController 存在
  GameController.cs     屏幕状态机 + 固定步长推进规则层（1/60 秒）
  InputBindings.cs      动作表与改键（18.1）
  SaveStore.cs          存档读写（PlayerPrefs，用 Save.ToText / FromText）
  —— 以下由 D1（世界表现）写 ——
  RoomView.cs           RoomInstance → 场景（瓦片、物品、灯芯、掉落物、落石、水位）
  PlayerView.cs         PlayerBody 驱动角色显示
  LightMask.cs          光圈：Light2D + 暗角遮罩（10 节）
  —— 以下由 D2（界面）写 ——
  UiFactory.cs          运行时创建 Canvas / TMP 文本 / 中文字体
  HudView.cs            灯油 / 背篓 / 灯匣 / 情境提示条 / 灯灵气泡
  PlatformUI.cs         井台三段布局（18.4）
  BoxPanelUI.cs         灯匣面板（18.1）
  HubUI.cs              井口小屋（失物架 / 旧灯 / 出发口）+ 结算画面
```

场景：把 `Assets/Scenes/SampleScene.unity` 改造成主场景（或新建 `Main.unity` 并设为启动场景），运行时代码生成房间内容。

## 2. 屏幕状态机

`hub`（井口小屋）→ 出发 → `room`（房间内）→ 走到出口门 → 下一间 / `platform`（井台）→ 三选一 → `room` 或 `result` → `hub`。

- 房间出口**单向**：过了门不能回头（4.1）；井台之后同样单向。
- `result` 展示回井或失败的结算（入架了什么、丢了什么、灯匣保住了什么、想起的记忆），按交互键回 `hub`。
- 一趟开始时：`SaveData save = 存档`；`TripPlan plan = Levels.PlanTrip(save, seed, firstTrip)`；`TripState trip = Trip.Start(save, seed)`。
  `firstTrip` = `save.Trips == 0 && save.Failures == 0`。

## 3. 房间内

- 渲染：`room.Tiles`（ASCII）→ 瓦片；`room.Pickups`（含用具）、`room.Wick`、`room.Drops` 画成可拾取物；
  `Rooms.RocksAt(room, room.Elapsed)` 给出的石头（`Falling == false` 是前兆期，只画灰尘提示）；`room.Water.Level` 画水面。
- 交互：站到物品上按 `interact` → `Trip.PickUp(trip, index)`（放不下时灯灵提示）；站到掉落物上 → `Trip.PickUpDrop`；
  站到灯芯上 → `Trip.TakeWick`；站到出口门按 `interact` → 下一间或井台。
- 推进：每帧 `Rooms.Update(room, dt)`；`PlayerBody` 用 `Physics.Step(p, room, input, dt, heavy)`，`heavy = ItemCatalog.HeavyCount(trip.Pack)`。
- 危险：`Rooms.HazardAt(room, player)` 返回 `"rock"` → `Trip.HitByRock(trip, playerGrid)`；返回 `"water"` → `Trip.Fail(trip, save, "water")`。
  `trip.Oil <= 0` → `Trip.Fail(trip, save, "oil_out")`。
- 灯芯房拿到灯芯后 `room.Awake = true` 开始醒（规则层已处理，表现层只负责把前兆和危险画出来）。
- 暗处物品：`Rooms.IsPickupVisible(pickup, trip.Oil)` 为 false 时不显示；灯油 ≤3 且房间里有暗处物品时，灯灵说「这屋暗处好像还有东西」。

## 4. 光圈（10）

- 半径 = `Oil.LightRadius(trip.Oil, wind: false, veiled: player.Veiled)`（格）。
- 做法：URP 2D 的 `Light2D`（点光源）加一个屏幕空间暗角遮罩；玩家始终有 1 格自发光轮廓；危险物被照到之前靠前兆提示。
- 掩灯：按住 `veil` → `player.Veiled = true`，松开 `Tuning.VeilRecover` 秒后恢复。

## 5. HUD

- 灯油 5 格（当前油量高亮；≤1 时闪烁）。
- 背篓 4 格：**顶件带「顶」角标**（危险前兆时闪烁），选中格带高亮框；大件显示占 2 格。
- 灯匣 1 格：非空时常亮。
- 左下角情境提示条：只显示此刻可用的操作 + 键位图标（18.1）。
- 灯灵气泡：消费 `trip.Log` 的新事件 → `Spirit.PickLine(event, ctx, rng)`；引导用 `Tutorial.Next(trip, save, event)`，触发时高亮 `HudHighlight` 指定的部件。

## 6. 井台界面（18.4）

严格按三段布局：顶部状态条（层名、灯油 5 格 + 余量标注、背篓、灯匣）、中部灯灵区（气泡三句 + 记忆图标行）、底部选项条。
数据全部来自 `PlatformView.Build(trip, save, nextPlan)`，绘制层**不自己算余量**。

- 灯油格上直接标「下一层用 N / 你有 N / 余 N−N」；余 0 变红闪烁，余为负显示「差 N」。
- 看前路**两段式**：选中 `scout` → 预览（`PlatformView.Preview` 的 `OilAfter` 闪烁）→ 确认才调 `Trip.Scout(trip, need)`；确认后选项只剩 `descend`。
- `nextPlan` = `plan.Levels[trip.LevelIndex + 1]`，井底井台时为 null。

## 7. 灯匣面板（18.1）

Tab 打开 / 关闭；面板内 ←/→ 选背篓格，E 放入 / 取出 → `Trip.BoxSwapSelected(trip)`；灯芯和大件放不进时灯灵说「这个我记不住。它太亮了。」

## 8. 井口小屋与结算

- 失物架：12 格（3 组 × 4），已入架的点亮并显示名字（`ItemCatalog.ShelfGroups` + `save.Shelf`）。
- 旧灯：显示灯芯进度（`save.WickDelivered`）；三枚齐了提示「旧灯可以点亮了」（切片不做结局）。
- 出发口：按 `interact` 出发。
- 可与灯灵说话（`interact`），显示预设台词。
- 结算画面：回井 / 失败各一套，展示 `trip.Result`（`ShelfAdded`、`WickDelivered`、`BoxKept`、`Lost`）与本次想起的记忆。

## 9. 输入（18.1）

动作名固定：`move_left` `move_right` `climb_up` `climb_down` `jump` `interact` `select_slot` `use_item` `toggle_box` `veil` `discard` `pause` `confirm` `cancel` `menu_left` `menu_right`。
默认键位按 18.1 的表；`save.Keybinds` 存改键结果；设置界面可改键并「恢复默认」；手柄用 Gamepad。

## 10. 存档

`SaveStore` 用 `Save.ToText / FromText` + `PlayerPrefs`（或 `Application.persistentDataPath` 下的文本文件），键名 `Tuning.SaveKey`。
每次回井 / 失败结算后存一次。

## 11. 调试与验收

- 调试：URL 参数不可用，改为启动参数或 `GameController` 上的 `debugSeed` / `showColliders` 开关。
- 验收：在编辑器里能完整走一趟（出发 → 三间房 → 井台三选一 → 继续或回井 → 结算 → 井口失物架更新）；
  `Assets/Tests/EditMode` 的测试仍然全绿；`tools/CoreTests` 的 dotnet 测试仍然全绿。
- 汇报格式（不超过 40 行）：做了什么、场景怎么搭、怎么运行、验证了什么、与契约的偏离、没做完的。

## 12. GameController 公共接口（D1 / D2 只依赖这些，不要改它）

胶水层由主持写好并已通过编译：`GameBootstrap.cs`、`GameController.cs`、`InputBindings.cs`、`SaveStore.cs`。
表现层只读状态、订阅事件、调用方法，**不直接调用规则层**（除了 `Rooms.RocksAt` / `Rooms.IsPickupVisible` 这类纯查询）。

```csharp
namespace JingDeng.Game;

public sealed class GameController : MonoBehaviour
{
    public static GameController Instance { get; }

    public SaveData Save { get; }
    public TripState Trip { get; }            // 一趟的运行时状态（hub 时为 null）
    public TripPlan Plan { get; }
    public PlayerBody Player { get; }         // 玩家碰撞盒（X / Y 为左上角，px；1 格 = Tuning.Tile px）
    public Rng Rng { get; }

    public string Screen { get; }             // "hub" | "room" | "platform" | "result"
    public bool Veiled { get; }               // 是否按着掩灯
    public bool BoxOpen { get; }              // 灯匣面板是否打开
    public bool ScoutPreviewOn { get; }       // 井台「看前路」是否处于预览（等确认）
    public RoomInstance CurrentRoom { get; }
    public int Oil { get; }
    public bool IsFirstTrip { get; }
    public float LightRadius { get; }         // 当前光圈半径（格）

    public event Action RoomChanged;          // 进入了新房间 → RoomView 重建
    public event Action StateChanged;         // 灯油 / 背篓 / 灯匣 / 选中格 / 面板开关变了 → HUD 刷新
    public event Action<LogEntry> LogAdded;   // 规则层记了新日志 → 灯灵气泡、引导
    public event Action ScreenChanged;        // 屏幕切换
    public event Action<string> Hint;         // 灯灵直接说一句话（背篓满了等）

    // 井口
    public void StartTrip();                  // 出发
    public void BackToHub();                  // 结算画面回井口

    // 房间内（GameController 自己处理键盘交互；表现层不需要调这些，除非做鼠标 / 触屏）
    public void PickUp(int pickupIndex);
    public void PickUpDrop(int dropIndex);
    public void TakeWick();
    public void SelectSlot(int index);
    public void CycleSlot();
    public void UseSelected();
    public void DiscardSelected();
    public void BoxSwap();
    public void ToggleBox();
    public void LeaveRoom();

    // 井台
    public PlatformData GetPlatformData();    // 绘制层不自己算余量
    public ScoutPreview GetScoutPreview();
    public int NextRoomCount();
    public LevelPlan NextLevelPlan();         // 井底井台返回 null
    public void Choose(string option);        // "return" | "descend" | "scout"；scout 只进预览
    public void ConfirmScout();               // 两段式确认：真正扣 1 格油
    public void CancelScout();
}

```

**输入**：`InputBindings.Instance`（已写好）：`Pressed(action)` / `Held(action)` / `AxisX()` / `AxisY()` / `PressedSlotDigit()`，动作名见第 9 节。
界面自己轮询输入即可；房间内的移动、交互、选格、使用、丢弃、掩灯、灯匣开关**已由 GameController 处理**，表现层不要重复处理。

## 13. 组件挂载、字体与验证

- **挂载**：`GameBootstrap` 在场景加载后创建 `GameController`；`GameController` 在整合阶段会把各表现层 MonoBehaviour `AddComponent` 到同一个物体上。
  所以每个表现层组件都要能**自己找到 `GameController.Instance` 并订阅事件**，不要依赖编辑器里搭的场景或预制体。
- **UI 全部用代码在运行时创建**（Canvas + TextMeshPro + Image），不要依赖编辑器里搭的 UI。
- **中文字体**：用 `Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 16)` + `TMP_FontAsset.CreateFontAsset(font)` 生成动态字体资源，
  并设为新建文本的默认字体（设计第 17 节要求动态中文字体）。找不到该字体时退回 `SimHei` / `Microsoft YaHei UI`。
- **像素对齐**：1 格 = 1 Unity 单位；相机用正交，`orthographicSize = 5.5`（视口 20×11 格）；`Tuning.Tile = 16` 换算像素用。
- **验证**：写完后运行一次
  `& 'unity.exe' recompile './JingDeng'`
  把输出里的 error 行修掉（没有 error 行即通过）。如果命令报编辑器忙，等 30 秒重试，最多 3 次。
  **不要**运行 `unity test` / `unity projects open` / 启动新的 Unity 进程。
- 规则层文件、胶水层文件、别的组的文件一律不改；缺方法就在汇报里写「需要 GameController 补 X」。
