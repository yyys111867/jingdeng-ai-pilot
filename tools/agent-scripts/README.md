# tools/agent-scripts

开发期用于驱动已打开的 Unity 编辑器的 Roslyn 脚本（通过 `unity cmd script eval --file <脚本> --project-path <工程>` 执行），用于验证存档、音频、键帽、布局、角色动画等。

完整目录在开发期约 190 个文件，**本仓库选录了 31 个**（覆盖文档中直接引用的脚本），便于对照 `docs/交接说明-v2.md` 追溯；其余一次性探针与截图未收录。

- `reset-save.cs`：清空验证产生的存档与音量档位键（T-6 打包前使用）。
- `font-check.cs`、`m2-*-probe.cs`、`r2-*.cs`、`probe-handoff-issues.cs`、`save-state-dump.cs`、`import-art.cs` 等：`docs/交接说明-v2.md` 中引用的只读验证 / 量化导入 / 物理模拟脚本。

这些脚本依赖 Unity 工程内运行的 `JingDeng.Game` 类型，不在仓库内单独编译；仅作阅读和追溯用。
