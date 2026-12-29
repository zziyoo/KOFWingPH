# 任务 4 · 历史战斗回放

2026-12-29 在 Windows x64 从 `2899adfc1c8d65d650cfbfb76583beedf6853039` 重新构建并运行。以 [O2 冻结记录](../../feature-o-stage-lighting/results/replay.json)、[N2 时钟约定](../../combat-visuals/n2-replay.md) 和 [Q6 历史校验](../../../tools/Q6/compat.py) 为准。使用 .NET SDK 10.0.403、Release、Python 3.11.9。构建保留既有 `BattleSimulation.SourceObjects.cs:152` 的 CS8602。所有步骤均离线执行，运行速度不计入图形性能。

## 本次复跑

[七份产物的完整 SHA-256、长度和分局计数](results.json) 均由实际输出生成。Q4 逐字节对照 O2 私有原件，并复核 Q3 摘要、倍率 14 项结果及 12 项拒绝。以原 v29 表示比对，未改写现在的存档或历史基准。开关两路只计一次逻辑覆盖，共 **324,755 帧**。

| 记录 | 复跑范围 | 结果 |
|---|---|---|
| N | 命中、防御、镜像、重复命中、飞行道具及其防御、超杀、KO、换局 | 开关两路各 1,466 帧、40 个事件，两份均匹配 |
| N2 | 雨夜暗巷与翠径石坪的默认镜像，另加翠径石坪 mode1 对 mode2。各两局 | 两路各 7,202 帧、356 个事件、6 次 KO。两份战斗记录、检查点和开启表现的姿态序列均匹配 |
| K | 9 人有序对战，双方各 9 种选择，两套恢复规则 | 162 局、316,087 帧、12,138 个事件。129 次 KO、1 次双 KO、32 次超时。逐步 AI 输入和结果摘要均匹配 |

### 同帧差异与恢复

[逐帧检查器](../../../tools/Task4/replays/inspect_replays.py) 重读 7,202 个输入、战斗步、检查点与投影帧。每个战斗步从 F 推进至 F+1，每个表现姿态按序投影一次。KO 时提交帧领先投影帧最多 6 步，六局末均归零。此值是主动慢放产生的姿态积压，不能据此推算渲染耗时。

两图默认镜像对齐 R1、R2 各 1,150 帧。每局 57 个事件、242 帧至少一席命中停顿、28 帧超级暂停。移除初态中的地图名后，同一局号的完整逻辑摘要相同。测试着色仅在防方 F867–896 出现，每局 30 个样本，含 6 帧重复年龄，F897 清除。mode1 对 mode2 的两局各 1,301 帧，无匹配着色。

**原始表现记录有一处跨场残值。** 翠径石坪接在雨夜暗巷后运行。R1 F0–325 的 `FocusSeat` 分别为 1 和 0，共 326 帧，双方 `FocusTicks` 都是 0。此差异也存在于冻结的姿态文件。[时钟 Clear](../../../scripts/CombatVisuals/CombatVisualClock.cs) 清空计时和队列，保留席位编号。[DrawCombatVisuals](../../../scripts/CombatVisuals/BattleScene.Visuals.cs) 此时给两席的焦点计时均为 0。结果保留去掉地图名后的原始姿态摘要，另列仅在计时为零时忽略席位编号的摘要。后者两局都相同。未用该派生摘要替换原件字节校验。

[受身及起身专项](../../../tests/CombatReplayN2/Edges.cs) 以 240 帧测试色做提前清除检测。三种形态、交换双方、两条恢复路径共 12 例。均在 F15 命中，受身 5201 在 F55 清除，前一帧年龄 38。自然起身 5120 在 F84 清除，前一帧年龄 67。剩余 HP 均为 862。未映射的对照仍有测试色，攻击方未染色。上述色值来自测试配置。

### 补充对照

- Q5 自动受身抬升双轨迹。默认值 0 的 316,087 帧与原带一致。仅在内存中显式设 20 后共 316,839 帧。155 局轨迹相同，7 局在自动受身首帧出现预期的垂直速度差异（P1 四局、P2 三局）。162 局的首差、时长、结局和整份输出 SHA-256 均与 Q5 相同。
- 双席、双方向的 KO 撤销、破招、空中受身与防御回滚共 16 例，确认 768 帧、重演 232 帧。两种存档写端均能恢复续步。
- F9 追投 24 对、9,652 帧，52 笔结算均与恢复后相同。冲投 8 对、5,268 帧、12 笔结算，4 例在第 375 拍再次取得目标。两份输出与 Q3 逐文件 SHA-256 相同。
- 单列 `archiveOnly`。复核 [Q7 留档](../../integration-q7/replay.md) 与本次 BattleCore Git 树一致，校验原有 52 例 156 份文件及 240 次配对恢复日志、D11/D12/F8/F9 共 5,070 步和 118 个恢复点的记录、D13 的 6,936 对存档与 32 个越界拒绝。此项读取旧档和日志，未重建各历史分支写端，不计入上面的复跑帧数。

## 同机复现

从工作树根目录用 PowerShell 7.4 或更新版本运行。需保留 Q7 的私有输入与旧档路径。只把脱敏后的汇总纳入仓库，原始轨迹、输入和产物留在工作树外。

```powershell
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
. D:/KOF-Q/env.ps1
. D:/KOF-Q/q3run/inputs.ps1
$env:HOME = $env:USERPROFILE = $env:ProgramData = "$Q/dotnet"
$w = "D:/KOF-T4/recheck-$([guid]::NewGuid())"
$env:TEMP = $env:TMP = $env:TMPDIR = (New-Item -ItemType Directory "$w/tmp" -Force).FullName
$ref = 'D:/KOF-O2/history'
& ./tools/Q4/replay_o2.ps1 -Work "$w/o2" -Reference $ref
dotnet build tools/Q5/Trajectory -c Release "-p:ArtifactsPath=$w/build" -v:q
dotnet "$w/build/bin/Trajectory/release/Trajectory.dll" . "$ref/history/record.bin" "$w/trajectory.json"
$env:DOTNET_PROCESSOR_COUNT = '2'
dotnet build tests/MechanicsRollback -c Release "-p:ArtifactsPath=$w/build" -v:q
dotnet "$w/build/bin/MechanicsRollback/release/BattleCore.Tests.dll" > "$w/rollback.log"
dotnet build tools/R19RootThrowContracts/Replay -c Release "-p:ArtifactsPath=$w/build" -v:q
$probe = "$w/build/bin/ContractReplay/release/ContractReplay.dll"
dotnet $probe repeat $env:R19_NORMAL_PROGRAM D:/KOF-F8/out/f9/native "$w/repeat.json"
dotnet $probe --image $env:R19_REAL_PROGRAM dash D:/KOF-F8/out/f9/dash/tapes "$w/dash.json"
python -B tools/Task4/replays/inspect_replays.py $w "$w/results.json" --archive D:/KOF-Q/q7run/verified/q6
```
