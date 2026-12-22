# 贡献指南（Contributing）

> **本仓库已归档只读，不再接受 Issue、PR 或修改。** 欢迎直接 Fork 或 clone 自取，并在自己的副本里任意改动。

## 本地验证

```bash
# 1. JS 对照版规则层（108 项）
node --test tests/*.test.js

# 2. C# 规则层（159 项，需 .NET 6 SDK）
dotnet test tools/CoreTests/JingDeng.Core.Tests.csproj --nologo

# 3. Godot 4.6.3 六井篇（无头冒烟 + 通关路线，需 Godot 4.6.3 控制台版）
<godot-console> --headless --path JingDengGodot --script res://tests/smoke.gd
<godot-console> --headless --path JingDengGodot --script res://tests/routes.gd
```

## 改动约定（在自己的 Fork 里）

- **规则层改动要配测试**：C# 规则层在 `JingDeng/Assets/Scripts/Core/`，不要引入 `UnityEngine`、`System.Random` 或读时钟；对应测试在 `JingDeng/Assets/Tests/EditMode/`（与 `dotnet test` 共用同一套文件）。
- **历史文档不改写**：`03-井灯玩法设计-v*.md`、`docs/` 下契约与交接记录是当时过程的存档；除非是事实性纠错，不要改写历史结论。
- **不要提交构建产物**：`Builds/`、`Library/`、`bin/`、`obj/`、`.godot/` 等已在 `.gitignore` 中忽略。

## 行为与安全

- 行为准则见 [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md)。
- 安全说明见 [SECURITY.md](SECURITY.md)：本仓库已归档只读，不受理报告，请直接在你的 Fork 中处理。
