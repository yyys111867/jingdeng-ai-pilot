# 《井灯》：多 AI 协作开发 2D 像素游戏的工程案例

> 一个人定玩法和验收，多个 AI 模型分角色写代码、审代码、出素材。本仓库保留从玩法设计稿、开发契约、原子工单、自动化测试到踩坑交接的完整工程档案，并附带**两个可直接试玩的 Windows 成品**。

| 苔井实机（Godot 六井篇） | 潮水危局 | 十八芯齐明 |
| :---: | :---: | :---: |
| ![苔井实机](screenshots/six-second.png) | ![危局](screenshots/six-danger.png) | ![十八芯齐明](screenshots/six-perfect.png) |

## 两个可玩成品与三套源码

直接试玩请前往 [GitHub Releases v1.0](https://github.com/yyys111867/jingdeng-ai-pilot/releases/tag/v1.0) 下载 Windows x64 试玩包（二进制构建包单文件较大，不纳入 git 历史）：

1. **《井灯》Unity 首版切片**（`JingDeng-Windows-x64.zip`，解压运行 `JingDeng/JingDeng.exe`）
   按现行设计稿 `03-井灯玩法设计-v0.3.md` 实现的 2D 像素实时探索版。提着灯下三层竖井捡旧物、取灯芯，管理 5 格灯油、4 格背篓（栈结构）和 1 格跨趟保留的灯匣，每层到井台决定回井收手还是继续往下赌。
2. **《井灯 · 潮回 · 六井篇》Godot 简易版**（`JingDeng-SixWells-Windows-x64.zip`，解压运行 `Godot-SixWells/JingDeng.exe`）
   同题材衍生的单屏竖井街机平台版（即上方截图）。取第一枚灯芯后潮水上涨、越拿涨得越快；每口井 6 盏青灯每趟限用一次，借灯飞跃可撞散追人的水鬼；下篇加入冰印（冻结 4 秒）和风向交替。上篇苔井 / 悬桥 / 沉钟，下篇霜泉 / 风窟 / 月蚀，每关最多带回 3 枚灯芯，六关全满 18 枚显示“十八芯齐明”。

两版游戏同题材但玩法不同：Unity 版是按三版设计稿推进的探索向核心工程，Godot 版是用另一套模型单独做出的轻量街机版。仓库内一共收录三套源码：

| 实现 | 目录 | 对应成品 / 用途 |
|---|---|---|
| Unity 6000.3 首版切片（v0.3） | `JingDeng/` | 可玩成品 1；纯 C# 规则层（零 UnityEngine）+ 表现层 + NUnit 测试 |
| Godot 4.6 简易版（六井篇） | `JingDengGodot/` | 可玩成品 2；3 个 GDScript 共 1402 行 + 6 个无头测试脚本 |
| HTML5 / JS 对照版 | `src/` `tests/` | 早期规则层对照实现，零依赖，`node --test` 直接运行 108 项测试 |

## 角色分工

| 角色 | 负责方 |
|---|---|
| 玩法决定、需求变更与最终拍板 | 我（人类） |
| Unity 版（v0.3 切片）主持与审核 | MiniMax-M4 |
| Unity 版（v0.3 切片）代码实现 | DeepSeek-Flash-1214（4.1） |
| Godot 4.6 简易版（六井篇）实现 | GPT（GPT 改版） |
| JS 对照版 | 早期规则层规格实现（时间线见 `03-井灯玩法设计-v0.3.md` §17） |
| 美术 / 音乐 | AI 生成（图像经 `tools/pixelize.py` 量化为 16px 像素精灵） |

我在开发过程中具体管的事：

- 定玩法和红线：灯油 5 格、背篓 4 格栈、灯匣 1 格保底、井台三选一、灯芯与记忆等核心规则由我定；同时写死禁止项（不做战斗、武器、等级、商店、永久死亡、联机、无限层，见设计稿 §11）。
- 拍板范围变更：`docs/项目蓝图-v2.md` §0 的三项变更由我决定——先收拢 3 层内容加结局的编译闭环（M2.1）、井台允许直接用油壶（M2.2）、撤掉房间内三层叠字 HUD 做氛围重塑（M2.5），M4 新机制延后。
- 自测与收口：在 Unity 编辑器内自测反馈（见 `docs/交接说明-v2.md`）；暂缓原定的 10 人试玩（M3），优先产出两个 Windows 独立试玩包并确认交付。

## 多 AI 协作如何控质量（仓库内可逐条核对）

这个项目的重点不是“一句话让 AI 生成游戏”，而是记录怎么把多个模型约束在工程流程里：

1. **角色分权与严禁自审**（`AGENTS.md`、`docs/项目蓝图-v2.md` §4）
   主持与架构（我 + 强模型）负责玩法、范围和跨模块接口裁定，不把未拍板的设计权下放给执行模型。执行模型（DeepSeek-Flash-1214）一次只接一张工单，按契约写代码、补测试、跑验证；验收由独立审查角色（MiniMax-M4 或干净的新会话）只读核验代码、测试输出与实机截图，给出 PASS / PARTIAL / FAIL，禁止同一会话自产自审。
2. **原子工单与防卡死规则**（`docs/DeepSeek-Flash-1214执行指导方案-v1.md`）
   以 T1 为例，工单把编译断口精确列到 `文件:行号`，写明“允许改的文件”“禁止改的文件”和实现规格。每张工单带完成定义和熔断条件：同一问题连续 3 次修不好就停手，交出错误日志和已改文件清单，不许删测试硬凑绿灯。
3. **可执行的验收闸门**
   规则层限定为纯 C#（`netstandard2.1` / C# 9，零 `UnityEngine`、零 `System.Random`、零 `DateTime`），脱离 Unity 用 `dotnet test` 必须全绿；表现层要求 Unity `recompile` 0 Error、EditMode 测试全绿加关键画面截图目检。只改代码没跑测试不算完成。
4. **交接记录与踩坑补丁**（`docs/交接说明-v2.md`，73KB）
   记录了开发期遇到的工程坑和命令级绕法：Unity 6 `BuildPlayer` 在中文路径下抛 `ExecutionEngineException: String conversion error: Illegal byte sequence`（需纯 ASCII 路径）；编辑器已打开时的工程锁与 `unity cmd test run` 用法；TextMeshPro 缺 Essentials 导致文字不显示；AI 生成图量化为像素精灵时的逐像素返工（红围巾丢失、兜帽偏紫、图标品红残留、根须变棕）；以及非 16:9 窗口下键帽条遮挡的取舍。
   中途出现过“4 个文件改到一半、编译中断”的现场，之后把教训写进蓝图 §7：统一纯 ASCII 路径、上本地版本控制、每张工单验收 PASS 后立即提交，避免半途改崩无法回滚。

## 本地验证与工程规模

2026-12-22 在本仓库干净克隆下实测结果：

| 验证项 | 命令 | 结果 |
|---|---|---|
| JS 规则层 | `node --test "tests/*.test.js"` | **108 / 108 通过**（约 0.6 秒） |
| C# 规则层 | `dotnet test tools/CoreTests/JingDeng.Core.Tests.csproj --nologo` | **159 / 159 通过**（约 0.6 秒） |
| Godot 六井冒烟 | `godot --headless --path JingDengGodot --script res://tests/smoke.gd` | **PASS**：六口井取芯与回井、青灯、潮水、水鬼、冰印、风 |
| Godot 通关路线 | `godot --headless --path JingDengGodot --script res://tests/routes.gd` | **全部通过**：六井 3 芯路线（2.15–3.25 秒/局）+ 1 芯无灯路线（1.00–1.42 秒/局） |

Godot 命令里的 `godot` 换成你本机的 4.6.3 控制台版可执行文件（Windows 文件名形如 `Godot_v4.6.3-stable_win64_console.exe`）。

| 模块 | 规模 |
|---|---|
| Unity 规则层（`Assets/Scripts/Core`） | 3297 行纯 C#，0 处 UnityEngine 引用 |
| Unity 表现层（`Assets/Scripts/Game`） | 6639 行 C# |
| Unity EditMode 测试（`Assets/Tests`） | 4680 行源码，`dotnet test` 执行 159 条 |
| JS 对照版（`src/` `tests/`） | 规则层 2380 行 + 测试 3125 行（108 条） |
| Godot 简易版（`JingDengGodot/`） | 3 个主脚本 1402 行 + 6 个测试脚本 624 行 |
| 美术与音频 | 47 张像素 PNG + 1 首循环 BGM（Godot 版复用其中 10 张角色帧与 BGM） |
| 设计稿迭代 | v0.1（13KB）→ v0.2（35KB）→ v0.3（53KB） |

## 仓库结构

```text
.
├── README.md                            本文件
├── AGENTS.md                            给 AI 代理的项目守则
├── 03-井灯玩法设计-v0.1/0.2/0.3.md       玩法设计三版迭代（v0.3 为现行版本）
├── docs/
│   ├── 项目蓝图-v1.md / v2.md           工程总纲、范围、里程碑、完成定义
│   ├── 开发契约-CSharp-v1.md            规则层接口 / 文件所有权 / 事件 key
│   ├── 开发契约-Unity表现层-v1.md        表现层接口与验证方式
│   ├── 开发契约-v1.md                   早期 JS 版契约
│   ├── DeepSeek-Flash-1214执行指导方案-v1.md   T1–T6 原子工单
│   └── 交接说明-v1.md / v2.md           进度、踩坑记录、验证命令
├── JingDeng/                            Unity 6000.3 工程（Scripts / Tests / Resources / Scenes / Settings / TMP）
├── JingDengGodot/                       Godot 4.6 简易版（六井篇），含 tests/ 无头测试与 art/
├── src/ tests/ server.mjs               JS 对照版与 108 项测试
├── tools/
│   ├── CoreLib/ CoreTests/              脱离 Unity 的 dotnet 验证工程（直接链接 Unity 源码）
│   ├── pixelize.py                      AI 大图 → 16px 像素精灵量化脚本
│   ├── art-preview/                     各精灵量化参数与预览拼图
│   └── agent-scripts/                   开发期经 Unity CLI 执行的探针脚本（选录文档引用的 31 个）
├── art-src/*.json                       图像 / BGM 生成请求（40MB 原图未入库）
└── screenshots/                         15 张 Godot 六井篇实机截图
```

> **Unity 工程说明**：`JingDeng/` 已收录脚本、测试、素材、`Scenes/`、`Settings/`（URP 配置）与 `TextMesh Pro/`（TMP Essentials），用 Unity 6000.3.30f1 打开即可，不含 `Library/` 缓存与构建产物。本仓库发布前已脱离 Unity 用 `dotnet test` 跑通规则层测试，但未启动 Unity 编辑器对当前快照做打开实测。
> 开发期的 `tools/screenshots/*`（早期 Unity 实机截图）、`tools/scratch-*`（临时验证工程）与 `Builds/*` 未纳入仓库，相关路径见 `docs/交接说明-v2.md`。

## 已知不足

- **没做过真实玩家试玩**：`docs/交接说明-v2.md` 和设计稿 §16 都写明“规则自洽不等于好玩”。设计稿 §12.3 的六条体验验证问题（井台是否犹豫、灯匣有没有用、失败后想不想重来等）没有采集到实测数据。
- **Godot 简易版体量偏小**：6 关共用同一套结构，只靠冰印与风向做变奏；1 芯保底通关只需 1.0–1.4 秒/局，挑战集中在 3 芯路线和刷回程时间。
- **代码未做系统重构与静态分析**：Unity 表现层的几个 UI 文件偏大（`UiFactory` 781 行、`PlatformUI` 812 行、`HubUI` 640 行、`SettingsUI` 602 行），拆分和可读性还有优化空间。
- **AI 生成素材的商用限制**：像素素材由 AI 生成图经 `tools/pixelize.py` 量化得到，BGM 亦为 AI 生成，版权归属与可商用性需按对应生成平台条款自行评估。

## 第三方参考与原创性

- 仓库内的代码、素材与工作流文档（`AGENTS.md`、蓝图、开发契约、工单）均为本项目编写或由 AI 为本项目生成，未引入第三方代码库或外部模板。
- 设计期间阅读并评估过开源项目 [Scallop-OpenSource](https://github.com/ASMALLSHELL/Scallop-OpenSource)（MIT，见 `03-井灯玩法设计-v0.3.md` §17），因面向 Unity 2022.3 / URP 14 未采用，未拷贝其代码或资源。
- 仓库不包含 Unity / Godot 引擎本体；Releases 中的试玩包内含引擎运行时，按各自许可证分发（Godot 构建内附 `Godot-NOTICES.txt`）。

## 项目状态与反馈

**本仓库是已完结的展示项目（仓库未归档，Issue / PR 仍可提交）：不继续开发，也不承诺维护。** Issue 和 PR 可能不会得到回复或合并，请把它当作静态工程记录使用。

- 可以直接 Fork 或 clone，不用等许可；本地测试命令见 [CONTRIBUTING.md](CONTRIBUTING.md)。
- 发现事实错误或文档笔误，可以提 [Issues](../../issues)（已配模板），但可能没人处理；提 PR 也随缘合并。
- 行为准则见 [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md)（Contributor Covenant 2.1）。
- 安全问题不要公开提 Issue，请按 [SECURITY.md](SECURITY.md) 私下报告。
- `.github/workflows/tests.yml` 会在 push / PR 时自动跑 JS 规则层的 108 项测试，只作回归冒烟，不代表会对第三方改动做审阅。

## 许可

- 代码：MIT（见 `LICENSE`）。
- 文档：CC BY 4.0。
- 美术与音频：全部为 AI 生成，随项目作为展示素材提供，不额外附加使用限制；权利归属与可商用性以生成平台条款为准。
