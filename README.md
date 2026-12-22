# 《井灯》— 一次“AI 驾驶员”的完整交付记录

> 一个人 + 多个 AI 模型，从一页玩法设定做到 **可玩、可测试、可打包** 的 2D 像素平台游戏。
> 这个仓库不是“AI 一键生成”的展示，而是一份可逐条核对的**驾驶记录**：怎么给模型立规矩、怎么拆原子工单、怎么设验收闸门、怎么处理编译半途崩掉的现场。

![苔井实机](screenshots/six-second.png)
![危局](screenshots/six-danger.png)
![十八芯齐明](screenshots/six-perfect.png)

## 这是什么

《井灯 · 潮回 · 六井篇》：2D 像素、单人、单屏竖井的街机式平台游戏。

- **核心循环**：每口井里找金色灯芯。取第一枚之前潮水静止；取第一枚后潮水开始上涨，拿得越多涨得越快。带着灯芯回到“归”字井口按 E 结算。
- **两张牌**：每口井 6 盏青灯，每趟每盏只能用一次——可以飞到灯的位置，飞行途中还能撞散追人的水鬼；下篇再加“冰印冻结潮水和水鬼 4 秒”“空中风向交替”。
- **成绩**：每关单趟最多带回 3 枚灯芯，六关共 18 枚，全部拿满显示“十八芯齐明”；同分比最快回程。
- **关卡**：上篇 苔井 / 悬桥 / 沉钟，下篇 霜泉 / 风窟 / 月蚀；480×270 逻辑分辨率，整数缩放。

三个实现都在本仓库：

| 实现 | 位置 | 说明 |
|---|---|---|
| Godot 4.6 简易版（六井篇） | `JingDengGodot/` | 3 个 GDScript 共 1402 行 + 6 个无头测试脚本；即上图版本 |
| Unity 6000.3（v0.3 切片） | `JingDeng/Assets/Scripts` `Assets/Tests` | 纯 C# 规则层（零 UnityEngine）+ 表现层 + NUnit 测试 |
| HTML5 / JS 对照版 | `src/` `tests/` | 规则层对照实现，零依赖，`node --test` 直接跑 |

## 分工（项目结束后核对口径）

| 角色 | 谁 |
|---|---|
| 玩法决定与最终拍板 | **我（人类）** |
| Godot 4.6 简易版（六井篇）实现 | GPT（GPT 改版） |
| Unity 版（v0.3 切片）主持与审核 | MiniMax-M4 |
| Unity 版（v0.3 切片）代码实现 | DeepSeek-Flash-1214（4.1） |
| JS 对照版 | 规则层早期规格实现（时间线见 `03-井灯玩法设计-v0.3.md` §17） |
| 美术 / 音乐 | AI 生成（图像经 `tools/pixelize.py` 量化） |

我作为设计者/驾驶员做的事：

- **决定玩法**：核心循环与规则取舍由我定——《井灯》的灯油 5 格、背篓 4 格栈、灯匣 1 格跨趟保留、井台三选一、灯芯与记忆等；以及明确禁止项（不做战斗、武器、等级、商店、永久死亡、联机、无限层，见设计稿 §11）。
- **拍板设计变更**：`docs/项目蓝图-v2.md` §0 记录的三项 v2 变更由我拍板——① 先收拢 3 层完整内容 + 结局的编译闭环（M2.1）；② 井台支持直接用油壶（M2.2）；③ 新增体验与氛围重塑（M2.5），撤房间内三层叠字 HUD；M4 新机制一律延后。
- **自测与节奏控制**：在 Unity 编辑器内自测并反馈（`docs/交接说明-v2.md` 记录“用户已在 Unity 自测，反馈没太大问题”）；M3 的正式 10 人试玩按我的决定暂缓，先产出 Windows 独立试玩包。
- **确认分工与验收**：把实现交给模型执行，由 MiniMax-M4 主持与审核（评审意见、美术方向把关），最终由我确认交付。

## 驾驶机制：模型如何被约束（仓库内可核对）

1. **角色分工与铁律**——`AGENTS.md`、`docs/项目蓝图-v2.md` §4
   - 主持/架构（强模型 + 我）：玩法设计、范围拍板、跨模块接口裁定；**不把未拍板的设计权下放给执行模型**。
   - 执行角色（DeepSeek-Flash-1214）：按工单实现、补测试、跑验证、留截图；**一次只做 1 张工单**，遇到红灯当场修绿或停手上报。
   - 独立验收（MiniMax-M4 或干净新会话）：只读核验代码、测试输出、实机截图，给 PASS / PARTIAL / FAIL；**严禁自产自审**（同一会话既产出又验收等于没验收）。
2. **原子化工单**——`docs/DeepSeek-Flash-1214执行指导方案-v1.md`
   - T1 把编译断口逐处列到文件:行号，并写明“允许修改的文件”“严禁修改的文件”和精确实现规格。
   - 每张工单带完成定义，以及防卡死规则：同一问题连续 3 次修不掉，立刻停止、输出错误日志与已改文件清单，不许删测试硬凑。
3. **可执行闸门**
   - 规则层：纯 C#，`netstandard2.1` / C# 9，**零 UnityEngine、零 System.Random、零 DateTime**；`dotnet test` 必须全绿。
   - 表现层：Unity `recompile` 0 Error + EditMode 测试全绿 + 关键画面截图目检。
   - 不允许“只改代码没跑测试”算完成。
4. **交接与踩坑沉淀**——`docs/交接说明-v2.md`（73KB）
   - Unity 6 `BuildPlayer` 遇到中文工程路径会抛 `ExecutionEngineException: String conversion error: Illegal byte sequence`，并记录纯 ASCII 路径的可行绕法；
   - 编辑器工程锁与 `unity cmd test run` 用法；TextMeshPro 缺 Essentials 文字不显示；AI 生成图量化为像素精灵时逐像素的返工记录（角色红围巾丢失、兜帽偏紫、图标品红残留、根须变棕）与非 16:9 窗口下键帽条遮挡的遗留取舍；均带命令、现象与结论。
5. **踩过的坑写进流程**
   - 曾出现“4 个文件改到一半、编译中断”的现场；后续在蓝图 §7 写明：纯 ASCII 路径 + 本地版本控制 + 完成一张工单验收 PASS 后打一个 commit，避免半途修改无法回滚。

## 我实际跑过的验证（2026-12-22，在本仓库内）

| 验证 | 命令 | 结果 |
|---|---|---|
| JS 规则层 | `node --test "tests/*.test.js"` | **108 / 108 通过**（约 0.6 秒） |
| C# 规则层 | `dotnet test tools/CoreTests/JingDeng.Core.Tests.csproj --nologo` | **159 / 159 通过**（约 0.6 秒） |
| Godot 六井冒烟 | `godot --headless --path JingDengGodot --script res://tests/smoke.gd` | **PASS**：六口井取芯与回井、青灯、潮水、水鬼、冰印、风 |
| Godot 通关路线 | `godot --headless --path JingDengGodot --script res://tests/routes.gd` | **全部通过**：六井 3 芯路线（2.15–3.25 秒/局）+ 六井 1 芯无灯路线（1.00–1.42 秒/局） |

Godot 命令里的 `godot` 换成你的 4.6.3 控制台版可执行文件即可（Windows 文件名形如 `Godot_v4.6.3-stable_win64_console.exe`）。

## 数字

| 项 | 数值 |
|---|---|
| 规则层（Unity C# `Assets/Scripts/Core`） | 3297 行，0 处 UnityEngine 引用 |
| 表现层（Unity C# `Assets/Scripts/Game`） | 6639 行 |
| EditMode 测试（Unity 工程内） | 4680 行源码，`dotnet test` 执行 159 条 |
| JS 对照版 | 规则层 2380 行 + 测试 3125 行（108 条） |
| Godot 简易版 | 3 个脚本 1402 行 + 6 个测试脚本 624 行 |
| 美术 / 音频（Unity 资源） | 47 张像素 PNG + 1 首循环 BGM；Godot 版复用其中 10 张角色帧与 BGM |
| 设计稿迭代 | v0.1（13KB）→ v0.2（35KB）→ v0.3（53KB） |

## 仓库结构

```text
.
├── README.md                    本文件
├── AGENTS.md                    给 AI 代理的项目铁律
├── 03-井灯玩法设计-v0.1/0.2/0.3.md   玩法设计三版迭代（v0.3 为现行设计）
├── docs/
│   ├── 项目蓝图-v1.md / v2.md       工程总纲、范围、里程碑、完成定义
│   ├── 开发契约-CSharp-v1.md        规则层接口 / 文件所有权 / 事件 key
│   ├── 开发契约-Unity表现层-v1.md   表现层接口与验证方式
│   ├── 开发契约-v1.md               早期 JS 版契约（对照实现参考）
│   ├── DeepSeek-Flash-1214执行指导方案-v1.md   T1–T6 原子工单
│   └── 交接说明-v1.md / v2.md       进度、已知坑、验证命令
├── JingDengGodot/               Godot 4.6 简易版（六井篇），含 tests/ 无头测试与 art/
├── JingDeng/Assets/Scripts/     Unity 规则层（Core）与表现层（Game）源码
├── JingDeng/Assets/Tests/       NUnit 测试（与 dotnet test 共用同一套文件）
├── JingDeng/Assets/Resources/   47 张精灵 + BGM
├── JingDeng/Assets/Scenes/ Settings/ TextMesh Pro/   Unity 场景、URP 配置与 TMP Essentials
├── src/ tests/ server.mjs       JS 对照版与 108 项测试
├── tools/
│   ├── CoreLib/ CoreTests/      不依赖 Unity 的 dotnet 验证工程（直接链接 Unity 源码）
│   ├── pixelize.py              AI 大图 → 16px 像素精灵量化脚本
│   ├── art-preview/             各精灵的量化参数与预览拼图
│   └── agent-scripts/           开发期经 Unity CLI 执行的驱动/探针脚本（文档引用的 31 个）
├── art-src/*.json               图像 / BGM 生成请求（原图 40MB 未入库）
└── screenshots/                 15 张实机截图
```

> Unity 工程已收录脚本、测试、美术音频、`Scenes/`、`Settings/`（URP 配置）与 `TextMesh Pro/`（TMP Essentials），用 Unity 6000.3.30f1 打开 `JingDeng/` 即可；不含 `Library/` 缓存与打包产物。规则层可脱离 Unity 用 `dotnet test` 验证（本机未启动 Unity 编辑器做打开实测）。
> Windows 可执行包作为 GitHub **Releases** 附件发布（单文件超 100MB，不入 git 历史）：Godot 六井篇与 Unity 切片版各一个 zip。
> 开发期的 `tools/screenshots/*`（早期 Unity 版实机截图）、`tools/scratch-*`（临时验证工程）与 `Builds/*` 未入库，相关引用在 `docs/交接说明-v2.md` 中有说明；Godot 版 15 张实机截图在 `screenshots/`。

## 已知不足与反思

- **没做过真实玩家试玩**：`docs/交接说明-v2.md` 与设计稿 §16 都写明“规则自洽 ≠ 好玩”。§12.3 的六条验收问题（井台是否犹豫、灯匣有没有用、失败后想不想重来等）目前没有采集数据，设计稿里给出的通过线是自定的、未测过的。
- **简易 Godot 版体量小**：6 关同一套结构，只靠冰印与风向做变奏；1 芯通关线极短（约 1.0–1.4 秒/局），真正的挑战在 3 芯路线与刷时间，靠玩家自卷。
- **AI 参与度高**：玩法由人决定；Unity 版代码由 DeepSeek-Flash-1214（4.1）实现、MiniMax-M4 主持与审核；Godot 简易版由 GPT（改版）实现。模型名只代表当时使用的版本。
- **代码未经完整重构审查**：粗扫（类型 / 方法 / 私有字段引用计数）未发现死代码——零引用的 5 个方法分别被测试、调试探针或 Unity 反射入口使用；未发现注释掉的代码块与 TODO 遗留。但 Unity 表现层 UI 文件偏大（`UiFactory` 781 行、`PlatformUI` 812 行、`HubUI` 640 行、`SettingsUI` 602 行），可读性与拆分仍有优化空间；完整静态分析（编译器级）未做。
- **美术与音乐**：像素素材来自 AI 生成图经 `tools/pixelize.py` 量化，BGM 为 AI 生成；生成内容的版权与可商用性请按所在平台规则自行评估。
- **Unity 试玩包**：本仓库不含二进制；Releases 提供 Windows x64 试玩包——Godot 六井篇（`JingDeng-SixWells-Windows-x64.zip`）与 Unity 首版切片（2026-12-17，`JingDeng-Windows-x64.zip`）。

## 第三方参考与原创性

- **没有引入第三方代码或素材**。本仓库的代码、素材、工作流文档（`AGENTS.md`、蓝图、开发契约、原子化工单模板）均为本项目自写或 AI 生成为本项目产出，未包含外部模板或脚本文件。
- 设计与实现期间**阅读过**开源项目 [Scallop-OpenSource](https://github.com/ASMALLSHELL/Scallop-OpenSource)（MIT，Unity 2D/URP 模块合集）。它在 `03-井灯玩法设计-v0.3.md` §17 被列为“现有模块”评估表，结论是：**这些模块面向 Unity 2022.3 / URP 14.0.0，Unity 6.3 下不采用**；「灯光半径 + 掩灯」无现成方案，在表现层自己做。源码中检索不到该项目的任何类名/符号，未拷贝其代码或资源。
- 同期参考过的其他工程（`heretic`、`local-3d-character-pipeline`）未被引入或使用；后者在设计稿中明确标注“与 2D 像素无关，不用”。
- 仓库不包含 Unity / Godot 引擎本体；若通过 Releases 使用构建产物，其中引擎运行时按各自许可证分发（Godot 构建附 `Godot-NOTICES.txt`）。

## 项目状态与反馈

**本仓库是已完结的展示项目（仓库未归档，Issue / PR 仍可提交）：不继续开发，也不承诺维护。** Issue 和 PR 可能不会得到回复或合并，请把它当静态记录使用。

- 欢迎自取：**Fork 或直接 clone 即可，无需等待许可**；本地跑测试的命令见 [CONTRIBUTING.md](CONTRIBUTING.md)。
- 若发现事实性错误或文档笔误，可以提 [Issues](../../issues)（已配模板），但请知悉可能无人处理；自己改好发 PR 也随缘合并。
- 行为准则：[CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md)（Contributor Covenant 2.1）。
- 安全相关问题请勿公开提 Issue，按 [SECURITY.md](SECURITY.md) 私下报告。
- `.github/workflows/tests.yml` 会在 push / PR 时自动跑 JS 规则层 108 项测试，仅作回归冒烟，不代表会对第三方改动做审阅。

## 许可

- 代码：MIT（见 `LICENSE`）。
- 文档：CC BY 4.0。
- 美术、音频、AI 生成素材：全部为 AI 生成，随项目作为展示素材一并提供，不额外附加使用限制；生成内容的权利归属与可商用性以生成平台条款为准。
