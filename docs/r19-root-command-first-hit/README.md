# D13　1100 首次命中、格挡与未命中

基线为 [D12](../r19-root-command-impact/README.md) `c2da00f763cdfc2e9eaaa07abccf0972b6a0c456`。候选分支 `audit/r19-root-command-first-hit`，未合入其他线路。

内部 `SourceObjectPlan.CommandBirth` 的可选参数 `branch` 默认为空。沿用 D10–D12 已审核的命令、发射与受击操作数，另需明确选用近身、原创对手或跳跃的受限对局。正式导入器、包、公开弹池和角色可见性不变。**原包新增生成、依赖闭合、最终链接均为 0。**

## 开放到哪一拍

每组都以物理 P1 和 P2 各执行一次。种子 191702，首轮，两根人控。绝对拍 385 记为 t0。原包对局为 12 色卢卡尔与 1 色古利查力度。原创受方使用单独的 1800 生命、静止受击正文和无随机的命令表。下表为拍末读数，最后一列的下一拍全部拒绝。

|对局|进入 1100|发射 → 接触 → 记账|伤害|受方生命变化|开放至|
|---|---:|---|---:|---|---:|
|近距、受方贴墙近距|22|35 → 35 → 36|106|1120 → 1014|36|
|近距后键、受方贴墙后键|22|35 → 35 → 36|10|1120 → 1110|36|
|原创受方无冻结|39|52 → 53 → 54|117|1726 → 1609|54|
|原创受方 Pause、SuperPause|39|59 → 60 → 61|117|1726 → 1609|61|
|原包受方上跳|39|52 → 至 t60 未命中|0|1125 不变|60|
|原 D12 普通距|39|52 → 59 → 60|107|1125 → 1018|60|

t61 仅允许原创冻结两组在原生已观察的接触后记账。普通距后退格挡的 t61/62、1100 第 5 项、第二次受击、任意停顿、KO、半贴墙、滚动镜头及未证明的后续正文不开放。落空对局只运行到空中阶段。下文另列独立弹槽与原生尾段的证据范围。

## 从输入到结算

- [源核验](../../tools/R19E/literal_dispatch/command_branch_source.py) 从授权包、实际载入的 15 个源文件、固定 common 和引擎代码核对 [操作数](source.json)。Ikemen-GO 固定在 `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。沿用 D12 观察构建和 12 局中场采集，补采 4 局墙边。原始轨迹和 ZIP 都留在本机。
- [对局入口](../../core/BattleCore/Combat/CommandImpactPlan.Branches.cs) 检查精确开场、朝向、前后宽度和人控按键范围。两个拳种各自只有经过审核的动作。按 x 时要重新判定 P2BodyDist X 的 23 单位分界。初距 50 减 15 和 18 得 17，选择 205。使用默认最小间距 60 会在出拳前推开双方，已改用实际宽度。普通距仍是 200。两拳都须经过 BattleSimulation 的命令识别、实例去重、普通打击仲裁和原生攻击框复判。
- 205 在 t11 的 Time 3 命中，v50 为 103，t12 支付 80。攻击方只停 10 拍，受方在 5000 内震动 11 拍，随后 5001 继承动作，再由 5000 动作切到 5005。t18 终键被识别。t22 进入 -1 时 Ctrl 仍关，205 的 MoveContact 为 1，根指令剩 11、父 v12 为 30，第 19 项第二组允许取消，旧拳正文不再抽数。t28 两个命令 Helper 依次产生 0、30、0，t29 再写 30。普通距 t39 由已失效的根指令加父 v12=30 选入，随后 10000 清父值，31250 的局部时钟保持 10。
- [共享流](../../core/BattleCore/Combat/CommandImpactRandom.cs) 从开场种子推进。205 的正文第一项只有 4 次抽取，命中音效另有 1 次。200 分别为 21 和 1。HitPause 中根的三项忽略停顿抽数继续。受方 -3 在 Time 1 的额外消耗、命中语音门、AI 子体的出生和退场都按席位复核。跳跃在 t41、t44 各多两抽。原创受方无这些抽数。冻结期间双方根不抽数，两个命令 Helper 按各自的 Pause 或 SuperPause 额度继续。历史重推只用于快照准入。
- [根正文和判框](../../core/BattleCore/Simulation/RootAction.Branches.cs) 使用实际输入、根状态、当前拍的受方正文及碰撞位置。t33 开始按后且处于攻击距离内，受方恢复控制后进入 120。t35 先从 120 进入 130 再判框，挡住后待初始化 150，t36 才换 150 动作。t40–47 按上则进入 40，经三拍预备后 50 使用动作 41，速度 8.3，先位移再扣 0.46 重力。M 标志排除空中，根和弹均无假命中。
- t51 的原创对手单键 b 或 c 分别请求 Pause 或 SuperPause。t52–58 冻结七拍，根停在 Time 13，t59 只发射一次。无停顿对照在 t52 发射。每次都按声音请求、Projectile、8109、两个命令 Helper、弹体更新和碰撞的顺序执行。发射 v50 分别为近距 95、旧普通距 96、原创受方与跳跃 105。先算整数的 112 × v50 / 100 与 / 1000，在发射时锁存。弹体先向前移动 4 再判框，出生拍即可命中。原创受方首次接触恰好边缘相切。
- [结算](../../core/BattleCore/Simulation/RootAction.Impact.cs) 先把命中或格挡写入根所有的 ProjContact，余击 1 → 0，保留旧动作。火花分别为 8003、8052，震动 12、10。双方根与弹的 HitPause 均为 0，根 MoveHit 不会被弹改写。下一拍按被动增长和 100 / 15 气量结算，扣血，仅发出一次 ProjectileHit 或 ProjectileBlocked。近距气量为 187 / 30，原创对照 205 / 30，冻结组 203 / 30，普通距 211 / 30。没有新增音频播放或画面渲染验证。

### 贴墙和离屏是两项验证

[贴墙采集](../../tools/R19E/literal_dispatch/command_branch_edge.py) 只改变初始场地位置并锁定镜头。沿用相同原包和输入，未在对局中改位置、变量或动画。左右墙受方分别保持在 −145、145。近拳实际命中产生 5.5 / 0.7 的反向回推，t22–27 每拍移动后乘 0.7，小于 1 清零。发射方由 ±95 停在约 ±71.890816。检查 4 × 422 拍的非横坐标根字段、抽数、命令对象、结算及位置，见[墙边记录](edge.json)。出生及首次位移的世界坐标先在 0.00002 内检查原生 float32 舍入，再与中场的朝向相对坐标对齐。Core 的 Q16.16 回推误差门限为 0.0002，跳跃为 0.002。

[弹槽](../../core/BattleCore/State/CommandProjectileTail.cs) 在命中拍仍显示 8110，次拍实际动作换成 8111，速度归零，原动画编号保留。弹槽不会再次结算。屏幕边界 160 加上 50 的专属界限，按移动前的位置严格判定，恰在 ±210 时仍可前进。落空双席在原生 t105 / t95 由 ±212 进入状态 3，余击仍为 1，移除动作也继承 8111。只在绘制时推进 8111，达到 28 后的更新才释放。

[独立槽测试](../../tests/BattleCore.Tests/R19CommandProjectileTailTests.cs) 从 12 个中场对局的真实 BattleCheckpoint 恢复，随后只推进弹槽。原生两次游标观测之间的差值限定为 0 或 1，以此决定是否调用 Draw。复核 460 行，含 12 个恢复起点和 448 次更新。近距格挡第二席有 32 拍未绘制。另做无绘制长停、逐游标序列化、重复接触和释放后推进拒绝。独立槽的寿命不延长整局 Step 的许可范围。落空 t80 的落地及之后不相交来自原生观察，未安装到根角色的落地与后续正文。

## 验收和边界

[同一组夹具](../../tests/BattleCore.Tests/R19CommandBranchTests.cs) 分别链接精确 D12、关闭新能力的候选和启用后的候选。旧库和关闭组各拒绝 16/16，近距在 205 根库、原创对手在生命准入、落空在 1100 的非空输入门拒绝。打开后 16/16 通过。测试不向运行时灌入任何原生记录。

[逐拍恢复](../../tests/BattleCore.Tests/R19CommandBranchReplayTests.cs) 对每拍的实际输入分别从原状态和独立模拟器读取的 BattleCheckpoint 各推进一次，比较快照字节、事件与根轨迹。共新增 6,936 次，含中场 5,248 和贴墙 1,688。每拍比对共享游标、v50、v35、受方碰前时钟、AI 年龄、父变量及两份局部计时。共核 24,122 次抽数，含墙边重复的 6,334 次。进入 1100 后另对照 288 行详细原生投影。开场受方仅核受限时钟，未重建完整出场演出。详见[随机校验器](../../tools/R19E/literal_dispatch/command_branch_random.py)和[摘要](random.json)。

[版本化验证](../../core/BattleCore/State/CommandBranchState.cs) 采用独立格式位 42949672960000。门禁从开场重新推导允许的时钟、位置、接触、支付、发射锁存、冻结和余击数。[拒绝测试](../../tests/BattleCore.Tests/R19CommandBranchRejectionTests.cs) 包括错库、错误方向或终键、假游标、假父写历史、跳跃预备时钟、停顿种类、伪造墙边、重开弹槽和重复支付。

### 同机基线差分

对照使用精确 D12 树已有的逐项 TRX 和 Python 结果。两版用相同 SDK、授权档案和缺件环境。候选最初一次全量在加入贴墙处理时中止，结果作废。下表只统计最终实现。Python 逐模块运行，最多四个模块并发。按 L5 进度记录，最终 Core 全量于本机 15:37:20 启动，15:48:19 结束。L5 上一局于 15:23:40 结束，下一局于 15:48:24 启动。

|门禁|结果|
|---|---|
|D11、D12|保留原来的 1,776 + 892 次恢复和 28 次冻结恢复。普通距 t52、t59、t60 不变|
|历史摘要|旧 64 行 `05316d8ff6bc6c4aaf80a4b78443ddd7beb62f35defa82b385b0db111e5673dc`，A+C2 111 行 `93511bff5ea520fa94d9bb1075bab97c65b6c196baebaee1b9104ce0891887dd`。两份均逐字节一致|
|Core Release|D12 6,165 / 6,265 → D13 6,227 / 6,327，新增 62 项全通过，均无跳过。两树相同 100 项失败，与[历史清单](../r19-e20-c2/core-failures.tsv)逐名、归一化消息和项目调用栈完全一致。42 项缺文件、23 项缺目录、35 项缺生成配置。失败集 SHA256 为 `7108ef5accdf4c7b32028e96b98a196cc3536262ec94abc2c27bc528ab9b5a3a`|
|补件对照|独立目录复测相同 183 项，均通过，包含全部 100 个历史失败名。补件不抵扣默认环境结果|
|授权 R19E|70/70 → 75/75。增加源文件、205 命中、跳跃和格挡 AIR、证据窗口和导入边界校验|
|其余 Python|导入器 704 项中 657 通过，47 跳过。另 22 目录发现 204，启动 183，154 通过，27 跳过。Stage31 缺 duel.args.txt 的 2 项错误及 R18A–D 缺 terry.zip 的 6 项类初始化错误导致 21 项未启动。与[跳过原因](../r19-e20-c2/python-skips.tsv)和[缺件清单](../r19-e20-c2/other-python-errors.tsv)一致|
|Godot 工程|Debug 构建通过，0 错误，1 条既有 CS8602 位于 BattleSimulation.SourceObjects.cs 第 152 行|
|五包 14 行|standard 5、ordered 5、neutral 4。[覆盖表](../r19-global-literal-changestate/coverage.csv)和[13 个位点](../r19-global-literal-changestate/sites.csv)均未改变。根状态 / 对象合计解析 2275 / 201，局部生成 0 / 3，依赖闭合 0 / 0，最终链接 0 / 0。三个局部生成是同一既有特瑞对象。卢卡尔各行 196 / 16，后续三阶段为零。14 行运行时仍为 unverified|

## 复跑方式

需在 D 盘准备精确 [D12 工作树和私有证据](../r19-root-command-impact/README.md)，包括两套 Release 程序集、D12 逐项全量结果和历史摘要、固定引擎、已核成员和五个 ZIP。下例在候选工作树执行，`$r` 为 D8 工作根，`$w` 为复用的工具目录。选择新的输出目录，避免与 L5 严格空闲测量同跑。采集和验证都需要本机授权输入。

```powershell
. D:/KOF-D8/d11work/env.ps1
$base = "$r/d12"
$native = "$base/build/d12impact"
$private = "$w/d13-new"
$tool = 'tools/R19E/literal_dispatch'
$docs = 'docs/r19-root-command-first-hit'
New-Item -ItemType Directory $private -ErrorAction Stop
New-Item -ItemType Directory -Force build/reg | Out-Null
$env:GOMAXPROCS = '2'
$env:GOTMPDIR = $env:TEMP
$env:GOFLAGS = '-p=1'
$env:GOTOOLCHAIN = 'local'
$env:GOTELEMETRY = 'off'
$env:UseSharedCompilation = 'false'
$env:NEWKOF_D10_NATIVE = "$r/d10/native"
$env:NEWKOF_D10_SLICE = "$w/inputs/d10slice.json"
$env:NEWKOF_D10_ARCHIVES = $env:R19_D6_ARCHIVES = "$r/archives"
$env:NEWKOF_D11_NATIVE = "$w/native"
$env:NEWKOF_D11_SLICE = "$w/inputs/final.json"
$env:NEWKOF_D11_ARCHIVES = "$r/archives"
$env:NEWKOF_D12_CAPTURE = "$r/d11/build/d11shot"
$env:NEWKOF_D12_RANDOM = "$w/d12/random"
$env:NEWKOF_D12_NATIVE = "$native/projection"
$env:NEWKOF_D13_NATIVE = $native
$env:NEWKOF_D13_CHECK = "$private/oracle"
python -B "$tool/command_branch_source.py" --archives @zips --capture $native --out "$private/source.json" --check "$docs/source.json"
if ($LASTEXITCODE) { throw 'source' }
python -B "$tool/command_branch_random.py" --capture $native --dest "$private/oracle" --check
if ($LASTEXITCODE) { throw 'shared stream' }
python -B "$tool/command_branch_edge.py" --capture $native --dest build/wall-new --run --check
if ($LASTEXITCODE) { throw 'wall' }
python -B "$tool/snapshots.py" --a2 .
if ($LASTEXITCODE) { throw 'old snapshots' }
dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1 --logger 'trx;LogFileName=core.trx' --results-directory build/reg
python -B "$tool/command_branch_regression.py" $base --pair "$private/ref"
if ($LASTEXITCODE) { throw 'paired assemblies' }
dotnet build NewKOF.csproj -c Debug -p:NewKofPaletteAcceptance=true -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1
if ($LASTEXITCODE) { throw 'Godot' }
python -B tools/R19E/global_literal_audit.py --archives @zips --output "$private/matrix"
if ($LASTEXITCODE) { throw 'matrix' }
python -B "$tool/command_branch_regression.py" $base --matrices "$w/d12/matrix" "$private/matrix"
if ($LASTEXITCODE) { throw 'Core or matrix delta' }
python -B "$tool/command_branch_regression.py" $base --python "$private/python" --collect "$r/archives"
if ($LASTEXITCODE) { throw 'Python delta' }
```

已采集墙边时去掉 `--run`，使用原采集目录即可。红绿脚本在私有目录对同一首击测试文件分别绑定三个版本，仅调整新入口参数和文档路径。全量默认环境因历史缺件返回 1，按实际 TRX 做逐项差分。若按 [D12 补件布局](../r19-root-command-impact/README.md) 两边均有 `build/reg/supp.trx`，可加 `--supplement` 核对补件覆盖。Python 双采集按模块串行，已有相同条件的两套逐模块记录时，放入 `base` 和 `next` 子目录，省略 `--collect` 及其参数。工作树不包含原包、私有轨迹、日志或二进制。
