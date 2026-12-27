# L4 按键到绘制的复测

每个样本按席位、局号和 `sample` 定位。`feedback.csv` 继续沿用 [L3 动作匹配和预测修正规则](ROLLBACK_L3_FEEDBACK.md)，新增来源及可复核的本机时刻。报告时分开以下几类。

| source | 起点 | 可解释的范围 |
| --- | --- | --- |
| `script` | 逻辑步采样 | TerryDemo 直接给输入位。没有键盘事件时间。 |
| `key-probe` | 房间收到视口生成的 Godot 按键事件 | 真实运行映射、缓冲、采样、对局和绘制，键由本进程生成。停等期间只发送一次待消费的按键。 |
| `keyboard`、`pad-button`、`pad-axis` | 人工模式收到的映射事件 | 需另记操作人实际使用的设备和测量环境。程序仅能辨认事件类型。 |
| `unsourced` | 逻辑步采样 | 如开局已持有的方向，没有对应的按下时间。 |

`eventId` 是本局本席有新增输入位的事件序号。合并按键时只关联主动作最早的一次对应事件，序号允许跳过。保留 `bits` 和 `pressed` 供复查，不记录用户键盘文本。`eventMs`、`sampleMs`、`postMs` 是同一个 Godot 进程的单调毫秒时刻，禁止直接跨进程相减。这里的 `postMs` 是动作首个匹配投影的绘制完成时刻，`ticks.csv` 同名字段是从更新入口起的耗时。

- `eventToSampleMs` 包含窗口停等和从事件到采样的调度。探针在更新内发键，平时与采样相隔很短，不能由此估算人手按键相位分布。
- `eventToPostDrawMs = eventToSampleMs + sampleToPostDrawMs`，受 CSV 小数位舍入影响。没有匹配动作、无绘制信号或无事件时，相关耗时留空。报告正边沿总数、匹配数、绘制缺失数、修正数及有效样本的 P50、P95、P99、最大值。按 `corrected` 复查首次画面后续是否被修正。
- 软件计时到 Godot `FramePostDraw`。键盘接点、USB 轮询、系统投递和屏幕出光需要额外硬件测量。仅有自动结果时，物理按键和出光必须列为未测。

## 自动复跑

PowerShell 7 下准备 L4 Release 导出和独立的默认 P1 键盘绑定。仅使用本机 `127.0.0.1`。分别将 D 改成 0、2、4，链路改成 `clean`、`loss`、`jitter`。移除 `-KeyProbe` 可单独运行原脚本。

```powershell
Set-Location D:\KOF-L4\src
. .\tools\rollback_l4_env.ps1
$exe = 'D:\KOF-L4\out\candidate\NewKOF.exe'
$proof = "D:\KOF-L4\proof\probe-$(Get-Date -Format yyyyMMdd-HHmmss-fff)"
.\tools\run_rollback_pair.ps1 -Godot $exe -Evidence $proof -Exported -RequireIdle -NoShots -Trace -KeyProbe -Delay 2 -Window 8 -Network jitter
```

`--net-key-probe` 只接受本机自动、追踪、有证据目录的运行。两端按默认 WASD、JKUI 的位变化，调用 `Viewport.PushInput` 发出 `InputEventKey`。按下和释放都经 `_Input`、`KeyboardInputMap` 和 `InputBuffer`。停等时不重复按，同一更新推进多步时按逻辑帧补齐变化。每帧用缓冲结果与脚本核对，出错即停，输入哈希和事件仍由原验收链检查。测试期间不用外部按键。

## 一台 Windows 机器上的人工复测

先在普通入口检查本机 P1 为键盘，保留正常游戏配置。房主 P1 由人操作，来宾 P2 运行一场默认脚本。两端都是图形进程。脚本只回放固定输入，不会根据人工动作作出应对。以下步骤使用新目录，需保留所有未过门禁的记录。

```powershell
Set-Location D:\KOF-L4\src
. .\tools\rollback_l4_env.ps1
.\tools\run_rollback_hands.ps1 -Delay 2 -RequireIdle
```

1. 切到标题末尾为 P1 的窗口，按主键盘 Enter 或单击准备。开局横幅消失再操作。每次先回到静止，间隔独立点按 J、K、W、S、A 或 D，等动画结束或回到中立再按下一次。连续技另测。每个 D、每种动作建议累计至少 30 次，样本不足时保留原数。记录焦点变化和长停等位置。
2. 完成整场，等到全帧校验通过，脚本会关闭两个试验进程。不要在结算前退出或按 R。未完成时保存日志和现有 CSV。人工输入与脚本不同，因此两席逐帧文件、确认数、事件和哈希须彼此一致，另核对各自 `verified`。人工结果不应套用双脚本固定帧数。严格门禁未通过时保留证据。去掉 -RequireIdle 可另跑带负载的试验，脚本仍记录两段 CPU 样本和实际门禁结果。
3. 仅从人工席 `source=keyboard` 的记录汇总人手输入。按 `round,target` 对照 `frames.csv` 的 `round,frame` 和 `p1`，复查实际招式、停等、窗口解除、首次显示以及是否被修正。双机和接点到出光的测量设备与操作见 [L3 指南](ROLLBACK_L3_LAN.md)，使用 L4 的测试副本和 D 盘目录。遇到系统端口或防火墙提示时停止，保持原有网络设置。

## 复核最终版真人场次

下列路径对应[本机实测](ROLLBACK_L4.md#最终版真人复测)。复测时用新的证据目录替换 `$run`，从各端的 `feedback.csv` 和 `ticks.csv` 选出本场的采样、目标帧和满窗缺口。命令中的帧号只适用于这场。不要将原始按键时序上传到仓库。

```powershell
Set-Location D:\KOF-L4\src
. .\tools\rollback_l4_env.ps1
$run = 'D:\KOF-L4\proof\hands-spaced-d2-1412'
python -B tools\rollback_l4_summary.py --manual --require-post --out "$run\review" $run
python -B tools\rollback_l4_gap.py $run --seat 1 --round 2 --frame 628 --sample 626
python -B tools\rollback_l4_gap.py $run --seat 2 --round 2 --frame 634
```

先核对 P1 采样至目标确认和首次绘制。再以 P2 为接收端复查后续缺口。两条命令各以不同输入的首次发送为零点，跨表比较要先按同机 QPC 对齐。按 `ticks.csv` 的 `entryNext` 与 `next` 找到覆盖目标逻辑帧的更新，用当行 `periodMs` 减去上一行 `postMs`，可估算前次绘制完成至本次更新入口的间隔。
