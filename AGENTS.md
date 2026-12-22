# AGENTS.md

《井灯》首版切片：2D 像素、单人、实时探索。Unity 6000.3.30f1 (URP 2D) + 纯 C# 规则层；玩法与规则以 `03-井灯玩法设计-v0.3.md` 为现行版本。

> 本文件是项目期间约束 AI 代理的工作守则；整理仓库时删去了本机路径、内部代理配置与已不在本目录的路径，其余口径保持原样。

## 分工约定

- **实现**交给「规则层执行角色」：按契约写规则层/表现层代码、补测试、跑验证。项目期间由 `DeepSeek-Flash-1214` 承担（分工见 `README.md`）。
- **验收**交给「审查角色」：对照契约与现行设计给出 PASS/FAIL/PARTIAL 结论，只读、不改文件。项目期间由 `MiniMax-M4` 承担。
- **玩法设计、契约变更、跨模块一致性判断**保留给更强的模型，不要下沉给实现角色。
- **不要自审**：同一会话里既产出又验收等于没验收。审查走独立角色或干净的新会话。

## 事实来源

- `docs/开发契约-CSharp-v1.md` — 规则层接口、文件所有权、事件 key
- `docs/开发契约-Unity表现层-v1.md` — GameController 公共接口（第 12 节）、组件挂载、字体、验证方式
- `docs/项目蓝图-v2.md` — 工程总纲：范围、架构、模块归属、里程碑、完成定义
- `docs/交接说明-v2.md` — 当前进度、已知坑、验证命令
- `03-井灯玩法设计-v0.3.md` — 现行玩法设计
- `README.md` — 目录说明与运行命令

动手前先读对应小节；不要把契约条款复述或内联进代码。

## Setup commands

- Unity 编辑器：用 Unity 6000.3.30f1 打开 `JingDeng/`（无需手工搭场景，`GameBootstrap` 运行时自建）
- JS 对照版：`npm test`（`node --test tests/`）、`npm start`（`node server.mjs`）；无第三方依赖，无需 install

## Project layout

- `JingDeng/` — Unity 6000.3.30f1 工程（URP 2D）
  - `Assets/Scripts/Core/` — 规则层，纯 C#，asmdef `noEngineReferences: true`
  - `Assets/Scripts/Game/` — 表现层：胶水层（GameController / InputBindings / SaveStore）+ 世界表现 + 界面
  - `Assets/Tests/EditMode/` — NUnit 测试（159 条）
  - `Assets/Resources/Art/` — 像素精灵，PPU=16 / Point / 无压缩
- `src/` `tests/` — 早期 JS 版规则层（108 项测试），仅作对照实现，不移植、不同步
- `tools/` — Unity 之外的验证工程与脚本
  - `CoreLib/` `CoreTests/` — dotnet 工程，直接链接 Unity 工程源码，不复制副本
  - `pixelize.py` — AI 图转 16px 精灵的量化脚本（纯标准库）；`art-preview/` — 每张图的量化参数
- `docs/` — 契约、项目蓝图与交接说明
- `art-src/` — 图像 / 音乐生成请求（原图 40MB 未入库）

## Code style

- 规则层：纯 C#，`netstandard2.1`，`LangVersion 9.0`，`Nullable disable`；**不得引用 UnityEngine**
- 表现层：Unity 6000.3.30f1 / URP 2D
- 测试：NUnit 3.13.3 的 `[Test]` 写法，与 Unity Test Framework 共用同一批测试文件
- 外部验证工程用 `EnableDefaultCompileItems=false` + 显式 `<Compile Include>` 链接 Unity 源码；改源码不要往 `tools/` 下复制副本

## Testing instructions

- 规则层快测（优先）：`cd tools/CoreTests && dotnet test --nologo` —— 快，不占 Unity 工程锁
- Unity EditMode（改动触及表现层、且编辑器已开时）：用 Unity CLI 的 `cmd test run --mode editor --project-path <JingDeng>`；编辑器开着时用 `cmd test run`，不要用会另起批处理编辑器的 `unity test`（工程锁会被拒）
- 每条新增或修改的规则都要在 `JingDeng/Assets/Tests/EditMode/` 有对应测试
- 汇报时写明实际跑过的命令与观察到的输出；没验证的部分明确标为未验证

## 边界

- 不修改 `docs/开发契约-*.md` 与 `03-井灯玩法设计-v0.3.md`，除非用户明确要求
- 遵守契约里的文件所有权：一个文件一个归属方；要动别人的文件先说明
- 不把 UnityEngine 引入 `Assets/Scripts/Core/`
- 不在 `src/` `tests/` 移植或同步 JS 实现
