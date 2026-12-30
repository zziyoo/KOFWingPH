# 出招表与训练工具

[查看实机截图、快照比对与测试报告](movelist-training/README.md)

[任务 5 的三形态实测、配色旧档和同版逐帧复验](task5-training/README.md)

## 快速操作

| 位置 | 操作 |
| --- | --- |
| 暂停菜单 → 出招表 | ↑↓ 选择，←→ 切分类，Tab 展开招式，F2 折叠分类，Page Up / Down 翻页。Enter 或原确认键换席，Esc 返回暂停菜单。 |
| 出招表鼠标 | 点击行、分类标题或席位，滚轮或拖动滚动条，右键返回。两席独立保存当前分类、选中行、滚动位置和展开状态。 |
| 练习 → 暂停 → 训练设置 | ↑↓ 选择，←→ 调整，确认执行。Tab 切换常规设置和「帧数与录制」，F4 打开「指令教学」，F11 打开「录制库」。 |
| 自由训练 | F2 判定框，F3 暂停或继续，F5 帧数条，F6 训练数据。F10 每次按下前进一帧，在运行中按下会进入暂停并前进一帧。 |
| [逐拍帧数条](training-frame-meter/README.md) | F12 切换经典和逐拍，F5 仍只控制显隐。也可在「帧数与录制」的「双人帧数条」一行点击样式。逐拍模式下按 F3 暂停，悬停任一格同时查看两席。 |
| 假人录制 | F7 录制或结束，F8 从头单次回放，F9 循环或停止。高级页可选栏位、重录、清除、设置延时、预览输入、从选中帧播放、单独暂停或停止回放。 |
| [本地录制库](training-record-library/README.md) | 在训练设置常规页或工具页按 F11。首行另存已停止的片段，↓ 选文件，Enter 载入当前空栏。Esc 取消命名或返回，文件不会自动覆盖。 |
| [本地双人对战回放](local-match-replay/README.md) | 双人选场地时按 F7 开启本场录制，终局结果页再按 F7 保存。在主菜单按 F11 打开完整比赛，F3 暂停，F10 单步，F5 倍速，Home 从头播放。 |
| 指令教学 | ←→ 切分类，↑↓ 选课程，确认练习。F4 示范，F5 重试，F3 和 F10 同训练。Esc 逐级返回。 |

常规页有 22 项，含独立的判定框、格挡触发框和返回暂停菜单。每屏显示 14 项，由 `TrainingSetting` 绑定值和回调。重排时只改列表顺序。出招表读取当前两席的角色和形态，摘要中的「+N」表示还有 N 个区间或变化，点开可查看完整数据。发射帧按角色招式时钟记录，飞行道具的生效区间按道具自身年龄记录。

## 实测帧数和录制

- 训练数据的招式帧从 F1 起算。起手、有效、收招与出招表共用 `MoveFrameData`，以角色可判定或发射的区间计算。空中招式收招显示至落地，击飞硬直显示至落地或受身。阶段及其剩余帧取自当前动作状态，可能与可判定区间长度不同。
- 录制状态、栏位和播放进度集中显示在上方控制条。开场和菜单暂停时不接受自由训练 F6–F9，逐帧暂停仍可启动录制、回放和单步。

- 训练场提交每个 `PresentationFrame` 时，两行各追加一格。上方状态栏的 F 值是刚完成的逻辑帧，`BattleState.Frame` 指向下一个待模拟帧。缓存最近 160 帧，可切换显示 96、80 或 60 格，可上下移动或隐藏。逐拍模式的金色光标和条带左上角的 F 值跟随暂停时指向的历史帧。
- 生效格检查可用 HitDef、已消耗的命中组、投技、实际发射和接触事件。道具在场期间单独标记，角色可先收招。HitPause 和全局暂停按每席实际冻结情况标记。取消标记说明该帧符合窗口和命中条件，仍须满足对应招式的输入、资源等门槛。
- 最近一次接触后，记录双方首次恢复行动的逻辑帧。P1 的帧差为 P2 恢复帧减去 P1 恢复帧，P2 取反。测量中显示省略号。取消或自动派生导致恢复时间不可分时放弃该次测量，等待新的接触。
- 手动暂停时停止调度和输入消费。单步使用同一输入源和 `StepExact(1)`，再让角色、判定框、训练数据和帧数条消费同一批提交。菜单暂停独立于逐帧暂停，打开菜单不推进战斗。
- 八栏沿用 `DummyRecorder`，各自保存朝向策略、输入和 0–600 帧起始延时。循环只在启动时延时一次。单独暂停回放时，假人输入为中立，战斗仍可继续。重置保留已录内容，换栏停止原栏，退出本次训练后释放内存栏位。已另存的片段可跨会话手动载入。选帧只预览录制输入和指定播放起点，不会倒放战斗。

## 课程数据

课程位于 [lessons.json](../data/training/lessons.json)，根对象包含 `schemaVersion = 1` 和 `courses` 数组。新增课程应先在对应角色和形态下跑通示范与手动操作。

| 字段 | 含义 |
| --- | --- |
| id | 唯一标识。标题和提示分别使用本地化键 `lesson.<id>` 和 `lesson.<id>.hint`。 |
| fighterId、mode | 精确匹配当前 P1 的角色 ID 和形态。 |
| category | `basics` 基础操作、`specials` 角色专属指令、`trials` 连招试炼。 |
| moves | 按顺序列出真实 moveId，必须能从当前出招表查到。 |
| limitFrames | 时限，取值 1–3600 个逻辑帧。 |
| demo | 按序提供 `frames` 和 `input`。每段持续正整数帧，输入使用 InputBits 枚举名，可组合方向与按钮。总长不得超过时限。 |

当前只提供默认形态特瑞的近身 A、能量波和近身 C 取消接能量波。课程从固定近距重置开始。示范走普通输入处理，练习和示范都以 MoveStarted、实际命中事件及连击计数判断。未绑定课程时显示空页。离开课程会按训练位置重新开局。

## 验收

在已导入项目资源、具备本地角色资源的 Godot 4.7.2 Mono 项目根目录执行。所有运行输出应指定到独立目录，示例中的 `$gd` 为 Godot 控制台程序路径。

```powershell
dotnet build NewKOF.csproj
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj
foreach ($case in @("move_table", "training_menu", "training_transport", "recording_slots", "frame_step", "lesson_smoke")) {
    $extra = @()
    if ($case -in @("lesson_smoke", "frame_step")) { $extra = @("--vulkan") }
    python -X utf8 "tools/GodotUiAcceptance/$case.py" --godot $gd --out "D:/KOF-I/check/$case" @extra
    if ($LASTEXITCODE -ne 0) { throw $case }
}
python -X utf8 tools/R17/pause_move_list_smoke.py --godot $gd --out D:/KOF-I/check/r17 --vulkan
python -X utf8 tools/R18F/ui_smoke.py --godot $gd --out D:/KOF-I/check/rb2
```

`frame_step.py` 仅在自动验收时打开 `--training-step-audit`，在四组连续与单步运行中逐帧比对逻辑帧号、双席有效输入、战斗事件类型顺序和提交后 BattleState 的 JSON SHA-256。正常游玩无需计算哈希。

交互参考 Capcom 官方[录制说明](https://game.capcom.com/manual/SF6/zh-hans/steam/page/8/6)和[练习模式](https://game.capcom.com/manual/SF6/zh-hans/steam/page/6/3)。
