# 贡献指南（Contributing）

> **维护状态：本仓库是已完结的展示项目（仓库未归档），不继续开发，也不承诺维护；Issue / PR 可能不会回复或合并。** 欢迎直接 Fork 自取或自行修改。

下面是本地验证方式和改动约定，供 Fork 或提 PR 时参考。

## 开始之前

- 改动较大时可先开一个 Issue 说明动机与范围。
- 参与本项目即表示同意遵守[行为准则](CODE_OF_CONDUCT.md)。
- 安全漏洞不要公开提 Issue，按 [SECURITY.md](SECURITY.md) 私下报告。

## 本地验证

不用打开 Unity 或 Godot 编辑器，就可以在命令行验证规则层与无头测试：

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

- 规则层改动必须配测试：C# 规则层在 `JingDeng/Assets/Scripts/Core/`，不要引入 `UnityEngine`、`System.Random`，也不要读时钟；对应测试在 `JingDeng/Assets/Tests/EditMode/`（与 `dotnet test` 共用同一套文件）。
- 历史文档不改写：`03-井灯玩法设计-v*.md` 和 `docs/` 下的契约、交接记录是当时过程的存档，除非是事实性纠错，否则不要改写历史结论；新发现写进 PR 说明或新增文档。
- 不要提交构建产物：`Builds/`、`Library/`、`bin/`、`obj/`、`.godot/` 等已在 `.gitignore` 中忽略。
- PR 里请写明：动机、改了哪些文件、实际跑过的验证命令和结果（没验证的部分就写“未验证”）。

## PR 流程

1. Fork 本仓库，从 `main` 建分支；
2. 小步提交，提交信息说清改了什么、为什么改；
3. 按仓库 PR 模板填写，附上验证输出；
4. 提交 PR 后由维护者酌情审阅，不承诺处理时限。
