# 井灯 · 潮回 · 六井篇

每井至少带回一枚灯芯即可过关。上篇三井全过显示“上篇已通关”，六井全部过关显示“恭喜通关”。每关单趟最多带回三枚，六关最佳成绩合计十八枚会点亮“十八芯齐明”。同分时记录更快的回程。

上篇　苔井、悬桥、沉钟
下篇　霜泉、风窟、月蚀

先找好回程，再决定在哪取第一枚。取芯前水位静止。取芯后水位上涨，拿得越多涨得越快。带着灯芯回到“归”字门口按 E 结算。被水鬼追上会让水位猛涨，飞跃时可以撞散它。

霜泉　拿到灯芯后碰冰印，潮水与水鬼会停住四秒。每趟只能触发一次。
风窟　看顶部风向。空中会被风推，站在平台上和借灯飞跃时不受风影响。
月蚀　避开逆风，用冰印争取时间，从错层平台返回井口。

A / D 或左右方向键移动，空格按住跳高、点按跳低，S 或下方向键穿过平台。
E 取芯或回井。点击附近亮青灯，或用方向键和 F 飞向标出的灯。每盏青灯一趟只能用一次。
Esc 暂停选关，按 1 至 6 直接开始对应关卡。R 重开，M 切换声音，F11 切换全屏。
结算后按 E 继续。通关后按 E 选关补收，不会自动返回第一关。

旧三井版成绩由游戏自动读取，前三井均已通过的玩家直接从霜泉开始。新成绩存入 `%APPDATA%\JingDengTide\six-wells.cfg`，原 `tide.cfg` 保留。

## 工程与验证

使用 Godot 4.6.3 标准版。导入本目录的 `project.godot` 后按 F5 运行。

无头测试在仓库根目录执行。把 `$engine` 换成本机 Godot 4.6.3 控制台版可执行文件（Windows 文件名形如 `Godot_v4.6.3-stable_win64_console.exe`）：

```powershell
$engine = "C:/path/to/Godot_v4.6.3-stable_win64_console.exe"
& $engine --headless --path JingDengGodot --import
& $engine --headless --path JingDengGodot --script res://tests/smoke.gd
& $engine --headless --path JingDengGodot --script res://tests/routes.gd
& $engine --headless --path JingDengGodot --script res://tests/upgrade.gd
$stamp = [datetime]::UtcNow.Ticks
& $engine --headless --path JingDengGodot --script res://tests/records.gd -- write $stamp
& $engine --headless --path JingDengGodot --script res://tests/records.gd -- read $stamp
& $engine --headless --path JingDengGodot --script res://tests/notices.gd
& $engine --path JingDengGodot --script res://tests/preview.gd -- --demo-test
```

`records.gd` 的存档测试使用临时文件。`preview.gd` 回放会把截图写到 `JingDengGodot` 上级的 `tools/screenshots/`（仓库未收录该目录，需先创建；成品截图见仓库根目录 `screenshots/` 的 `six-*.png`）。

`dive.gd` 管六口井的布局和游戏规则，`well_art.gd` 绘制井壁、平台与水面，`well.gd` 管输入、动画、声音和存档。角色帧与音乐取自仓库内 Unity 工程 `JingDeng/Assets/Resources/`。
