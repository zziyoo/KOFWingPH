# Q4 共享核心合并门禁

**结论**　候选 `integration/q4-core-64eb2b84` 通过本轮共享核心门禁，供独立复审。未合入 main。14 行仍全部为 `incomplete / unverified`，没有开放新角色、招式安装或完整对局。正式导入器、角色包、资源、项目配置、旧证据和 F9 生产代码没有改动。

## 取件范围

| 用途 | Git 对象 |
|---|---|
| 第一笔提交的直接父级 Q3 | `64eb2b8402fb9f71bef3e5cb84ae16a3cc1c5872` |
| 唯一源增量 D12 → D13 | `c2da00f763cdfc2e9eaaa07abccf0972b6a0c456` → `b4f6be1d2704bf4145a8eaf79e3d3afb4777fb20` |
| 首次适配 | `f5090ef3341cce40688b80c2e3eaa84dfc3b6a2c` |
| 最后修改生产 Core | `2f77a6d1f5973018bf8fee9cefe9ff74826e29fa` |
| 最后修改测试与开关验证器 | `047719a2d1db0f6f00e188e5e995f8291ce6599e` |
| 两次执行的 Core 子树 | `66ad49d0c08a1548b0df45f6c4617aae75ee84ea` |
| O2 同机历史对照 | `eefc11b4f28fbb568abe7f22532ec3ec2baa989e` |

从 Q3 新建独立工作树。D13 的唯一父级为 D12，和 Q3 的共同祖先更早。取件用 `git diff --binary --full-index D12 D13` 和 `git apply --3way --index`，没有合并 D 支历史。[逐文件核对及结果](results.json)保留全部 29 个源文件与候选位置、对象号。19 个与源端逐字节相同。两处冲突分别保留 Q3 的单位倍率限制并叠加 D13 体宽校验，以及把历史格式位的处理迁到 [RootSchemas](../../core/BattleCore/State/BattleCheckpoint.RootSchemas.cs)。其余差异包含沿用 Q3 的结算、状态和测试环境，以及下列集成修正。

## 释放差异的复现和修正

先独立读取 D12 原带与 Q3 复采带。若要求同一物理退役拍对应同一释放拍，[复现工具](../../tools/Q4/clocks.py)返回 2。四组释放差异仍可复现。原期望来自冻结的 [Q3 releaseDelta](../integration-q3/d-native.json)，未改动其中任何数值。

| 案例 | 物理退役 | 释放拍（原带 → Q3） | 未绘制的更新次数 | 两次实际 Draw 数 |
|---|---:|---:|---:|---:|
| parent2 | 60 | 100 → 88 | 12 → 0 | 28 / 28 |
| control1 | 54 | 82 → 106 | 0 → 24 | 28 / 28 |
| control2 | 54 | 82 → 114 | 0 → 32 | 28 / 28 |
| nearGuard2 | 36 | 96 → 64 | 32 → 0 | 28 / 28 |

- 接触当拍消费唯一余击，保持 8110，禁止二次碰撞。普通距与新增路线共用 [Retire](../../core/BattleCore/Simulation/RootAction.Impact.cs)，结算后进入 8111、速度为零、游标为零。普通距沿用原始 D12 回执，不增加存档字段。落空则先检查移动前的位置，恰在 ±210 仍能前进，±212 时双席分别在 t105、t95 离屏退役，保留未使用的一击。
- [独立弹槽](../../core/BattleCore/State/CommandProjectileTail.cs)的物理更新不推进移除动画。只有实际绘制才消费一个游标，时长为 1+2+2+3+3+7+10。第 28 次 Draw 后仍保留资源，下一次更新才释放，释放拍不再位移、增龄、碰撞或付款。观测范围内每次更新之间绘制 0 或 1 次，故释放拍等于退役拍加 28 加未绘制次数。
- [时钟证据](clocks.json)记录两套原带 SHA-256 和相邻 end → initial 游标差。测试只按差值调用 Draw，绝不把观测游标写回模拟状态。原 nearGuard1 使用此前的 tail600 连续录制。D13 的 12 个真实存档起点和 448 次更新共 **460 行**，Q3 对应 484 行。另从普通距 t59 待付款档恢复、核对实际 t60 退役，再对照两席原带 70 行、Q3 58 行。共 1,072 行。[逐阶段原生检查](../../tests/BattleCore.Tests/R19CommandProjectileTailTests.cs)与[两套独立时钟回归](../../tests/BattleCore.Tests/Q4ProjectileClockTests.cs)均通过。原带留在本机，未重采或重写。
- 独立弹槽的后续更新只证明槽位寿命。没有增加整局 Step 的有效窗口，也未验证 Godot 实屏绘制或音频输出。

## 边界与交叉回归

绝对拍 385 为 t0，表内为允许的最后一拍。两席分别执行，后一拍均拒绝。

| 路线 | 发射 → 接触 → 结算 | 弹伤 | 最后拍 |
|---|---|---:|---:|
| 近距及受方贴墙 | 35 → 35 → 36 | 106 | 36 |
| 近距格挡及贴墙格挡 | 35 → 35 → 36 | 10 | 36 |
| 原创受方无冻结 | 52 → 53 → 54 | 117 | 54 |
| Pause / SuperPause | 59 → 60 → 61 | 117 | 61 |
| 空中落空 | 52 发射，无接触 | 0 | 60 |
| D12 普通距 | 52 → 59 → 60 | 107 | 60 |

原 D12 和关闭能力的 Q4 分别拒绝 16/16，显式启用的 Q4 接受 16/16。原始探针首次将 Q3 的外部 ReplayV29 编译项带入临时项目，导致找不到文件。仅在生成的单文件探针中排除该项，原测试项目及回放校验保持。复核 [D13 原始操作数、随机流和墙边证据](../r19-root-command-first-hit/README.md)，16 局 6,936 步，24,122 次抽数，含贴墙 1,688 步。未证明的普通距后退格挡、半贴墙、镜头滚动、任意停顿、第二击、KO、落地后正文及非单位倍率继续拒绝。

- D13 的分支校验会提前返回，初次适配中 6 个伪造确认帧测试全部误过。现在 205 只在 t11–21 保留命中确认帧 396，200 只在 t14–37 保留 399。两者均禁止伪造格挡确认。双格式校验覆盖命中、退出和结算，离线 v29 的两种写法均拒绝活跃分支。
- Q4 的 Branch、Branch+Hold、Branch+Launch、Branch+Hold+Launch 分别标记。原 D13 未挂起且未发射时格式为 71135395840001，挂起或发射后为 81872814080001。两个同步会话仍各有独立宿主。两席在 F215、216、431、432、441、446 各测四种新旧混配，共 48 组，包含冻结、待结算弹伤和第三投前后。F215 提前按键仍免投，下一拍拒绝并保留原状态。按计划在 216 取得，431 仅扣一次 187，后续生命保持 939，F446 弹伤仅记在另一会话。
- F9 复核 24 对和四组视图，Core 9,652 拍、52 笔唯一付款，52 次重放金额与时点一致。4 条提前输入于 215 免投并拒绝 216 的未证路径。18 条用例合计在局内 216 取得 20 次，其中两条发生重开。另两条延迟至 217。跑投 8 对 5,268 拍，12 笔付款、4 次于 375 再取得。两份原始回执均与 Q3 逐字节一致。

## 门禁结果

| 检查 | 实测结果 |
|---|---|
| Core Release | 6,921 / 6,921，失败 0、跳过 0。按全名和结果的多重集核对 Q3 6,849 项、D13 62 项，缺失 0，另增 Q4 10 项 |
| O2 默认倍率 | N 1,466、N2 7,202、K 316,087，合计 324,755 帧。七份文件与历史原件逐字节相同，K 162 局 12,138 个事件，倍率 14 个结果和 12 项拒绝一致 |
| 原始 K 字段 | 直接用旧私有字段写法仍有 316,087 帧 SHA 不同。除程序集标识外整份差分与 [Q3](../integration-q3/raw-k.json) 一致。版本外旧业务字段、输入、事件、生命、伤害和终局差异均为零。字段清单 1,218 → 1,233，新增 15 项均在 RootReversal 空值门后 |
| 旧档 | D10/F7 的 52 份样本、156 个文件摘要、240 个配对恢复通过。D11/D12/F8/F9 的 888 / 892 / 436 / 2,854 步，共 5,070 步、118 个恢复点，全部对上原写入器 |
| D13 旧档 | [从固定提交独立编译写入器](../../tools/Q4/compare_d13.py)。16 个共同初态、6,936 对不同编码的后继档，比较逐步输入、接触、事件、根轨迹和两种重捕获，越界拒绝 32 / 32 |
| 旧摘要与 Python | E20 64 帧和 A2 111 帧保持原摘要。R19E 78 / 78，含新增 5 项授权检查 |
| Godot C# | Debug、Release、五验收开关合并 Debug 均 0 错误。保留已有 BattleSimulation.SourceObjects.cs 第 152 行 CS8602 及既有测试编译警告 |
| 五包矩阵 | [冻结 CSV](../r19-batch-blocker-matrix/matrix.csv) 与本次输出均为 Git 对象 `b8905dcc1f7a00683f1143580ffe023a6351fbd1`。标准 5 行缺 3,109，有序 5 行缺 4,493，中性 4 行缺 2,728。14 行的安装、依赖闭合、最终链接和运行验证通过数均为 0 |

本轮没有解决 [Q3 另列的历史外接阻塞](../integration-q3/README.md)，包括两名禁空防角色的 G2 必备空防断言、旧 F3–F6 验证器直接比较新格式字节的失败。双格式恢复、旧字节核对与这些外接检查分开计数。未运行其余目录的完整 Python 套件。

## 同机复跑

使用 Windows PowerShell 7.7、现有 .NET SDK 10.0.403、Python 3.11.9 与 Godot.NET.Sdk 4.7.2。候选在 `D:/KOF-Q/q4`，复用 D 盘 Git 对象、SDK、NuGet、五包、原始轨迹和生成夹具。可变的大型验证目录、录制和 TRX 放在 C 盘独立临时目录。收尾时 D 盘余量低于 3 GiB，已停止新增大型产物。低于保留线请勿启动全量复跑。没有复制整套缓存，也没有提交 ZIP、私有带、完整回放、TRX 或程序集。

1. 使用独立的非 main 工作树。Git 对象库需含上表提交和 [旧 D10/F7](../../tools/Q/compare.py)、[D11/D12/F8/F9](../../tools/Q3/compare.py) 的固定提交。现有本机工作树已具备与 Q3 相同的 32 个忽略文件，位于 `data` 和 `tools/R19F/art`。若新建工作树，复用相同的只读生成夹具。
2. 保留 `D:/KOF-Q/env.ps1`、`q3run/inputs.ps1`、`q3run/d/inputs.ps1`、`q3run/checked.trx`、`q3run/d/root/build/d12`、`base` 的历史 Core 和 `q3` 的原 Release 程序集。脚本会校验布局对照程序集指纹。还需 `D:/KOF-D8` 的 D10–13 私有输入、D12 Release 测试程序集、D13 原 TRX 和 wall、`D:/KOF-F6`、`D:/KOF-F8` 的私有投技资料及 `D:/KOF-O2/history` 的原始夹具和录制。原带不会被更新。
3. [复跑入口](../../tools/Q4/run.ps1)串起本轮分阶段执行的命令，输出到新目录。全量较耗时，脚本在每组开始前检查空间。复核结果时对照 [验收器](../../tools/Q4/check_gates.py)生成的测试名与结果多重集摘要、源对象、旧档摘要、原始回执、回放和矩阵。TRX 含机器时间和运行 ID，日志及程序集也可能因路径、提交标识和耗时而变。缺少原带或仅执行默认测试时，不能宣称原生门禁通过。

~~~powershell
Set-Location D:/KOF-Q/q4
$work = Join-Path $env:LOCALAPPDATA ("Temp/KOFQ4-" + [guid]::NewGuid())
pwsh -NoProfile -File ./tools/Q4/run.ps1 -Work $work
if ($LASTEXITCODE) { throw 'Q4 gate failed' }
Get-Content "$work/results.json"
~~~

单独复现四处红灯时加上 `--require-identical-free`，预期返回 2。去掉该参数时仍会逐项检查原带事件、游标和冻结期望。下列命令只读本机私有证据。

~~~powershell
$prior = 'D:/KOF-D8/d12/build/d12impact/projection'
$fresh = 'D:/KOF-Q/q3run/d/root/build/d12/projection'
& D:/KOF-O2/python/python.exe -B tools/Q4/clocks.py $prior $fresh --require-identical-free
if ($LASTEXITCODE -ne 2) { throw 'Expected four release differences' }
& D:/KOF-O2/python/python.exe -B tools/Q4/clocks.py $prior $fresh
if ($LASTEXITCODE) { throw 'Native clocks failed' }
~~~

首轮 O2、独立旧档、Godot、F9 和原始 K 对照使用 `2f77a6d1` 的生产代码。最终 `047719a2` 上再次完整执行 Core、O2 和独立 D13 写入器。两份 Core 结果的名称与结果多重集 SHA-256 均为 `3e519898a6547912cc94bb18c456bc83fd61538ee463e2cc088989a8014b8379`。O2 和 D13 两轮的内容与摘要一致，复核时排除记录的提交号。此后只有 Q4 离线工具及报告变化。本轮分项执行并汇总，复跑入口已做语法检查，未再整串执行一次。
