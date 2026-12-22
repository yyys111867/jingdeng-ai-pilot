# 改动说明

<!-- 这个 PR 改了什么、为什么改 -->

## 类型

- [ ] 文档 / 勘误
- [ ] 规则层修复（含新增/修改测试）
- [ ] 表现层或工具修复
- [ ] 其他

## 验证证据

<!-- 写明实际跑过的命令与输出摘要；没跑的表示"未验证"，不要留空 -->

```text
node --test "tests/*.test.js"                                   -> 
dotnet test tools/CoreTests/JingDeng.Core.Tests.csproj --nologo -> 
godot --headless --path JingDengGodot --script res://tests/smoke.gd -> 
```

## 检查项

- [ ] 没有提交构建产物 / 缓存（Builds、Library、bin、obj、.godot）
- [ ] 规则层改动遵守约束：不引入 UnityEngine、System.Random 或读取时钟
- [ ] 没有改写历史文档中的既有结论（必要时在说明中解释）
- [ ] 同意遵守行为准则（CODE_OF_CONDUCT.md）
