# 贡献指南（Contributing）

感谢关注《井灯》！本仓库首先是**已归档的 AI 驾驶员案例记录**，不是持续迭代的开源项目；但文档纠错、复现结论补充和小修复非常欢迎。

## 开始之前

- 提交 PR 前请先开一个 Issue 说明要改什么、为什么改。
- 参与本项目即表示同意遵守 [行为准则](CODE_OF_CONDUCT.md)。
- 安全漏洞**不要**公开提 Issue，请按 [SECURITY.md](SECURITY.md) 私下报告。

## 本地验证

仓库不需要安装任何依赖即可验证三套实现中的两套：

```bash
# 1. JS 对照版规则层（108 项）
node --test "tests/*.test.js"

# 2. C# 规则层（159 项，需 .NET 6 SDK）
dotnet test tools/CoreTests/JingDeng.Core.Tests.csproj --nologo

# 3. Godot 4.6.3 六井篇（无头冒烟 + 通关路线，需 Godot 4.6.3 控制台版）
<godot-console> --headless --path JingDengGodot --script res://tests/smoke.gd
<godot-console> --headless --path JingDengGodot --script res://tests/routes.gd
```

## 改动约定

- **规则层改动必须配测试**：C# 规则层在 `JingDeng/Assets/Scripts/Core/`，不要引入 `UnityEngine`、`System.Random` 或读时钟；对应测试在 `JingDeng/Assets/Tests/EditMode/`（与 `dotnet test` 共用同一套文件）。
- **历史文档不改写**：`03-井灯玩法设计-v*.md`、`docs/` 下契约与交接记录是当时过程的存档；除非是事实性纠错，否则不要改写历史结论；新发现请写到 PR 说明或新增文档。
- **不要提交构建产物**：`Builds/`、`Library/`、`bin/`、`obj/`、`.godot/` 等已在 `.gitignore` 中忽略。
- PR 请说明：动机、改动文件、实际跑过的验证命令与结果（没验证的部分请明确写“未验证”）。

## PR 流程

1. Fork 本仓库并从 `main` 建分支；
2. 小步提交，提交信息说清“改了什么/为什么”；
3. 按仓库 PR 模板填写并附上验证输出；
4. 维护者确认后合并。
