# D12　1100 的首次接触与次拍结算

基线为 [D11](../r19-root-command-projectile/README.md) `0caac4daee55f306abc0f2df338108e04e60872e`。独立分支 `audit/r19-root-command-impact`。

**范围**　仅在内部对局明确提供第三份[受击操作数](impact.json)时，允许双席人控普通距离样本从开场推进至 t60 结束。原入口仍在首碰拒绝。普通导入器、正式角色、可见性和普通弹池不变。五包的正式新增生成、依赖闭合、最终链接均为 0。

## 为什么分两拍

固定引擎为 Ikemen-GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，Go 1.27.4。以开场第 385 个零基物理拍为 t0，种子 191702。发射者是 12 色卢卡尔，对手是 1 色古利查力度。下表的状态与时钟取拍末，控制器判断用拍初时钟。两席按真实物理位置分别重跑。

|拍|接触和命令|发射方气量|对方生命 / 气量|
|---|---|---:|---:|
|t8|按 x，选入普通拳。AI 子体读到本地和根的 x，写自身 v59 后销毁|10|1200 / 0|
|t14|普通拳实中，v50=97。攻击方 HitPause 10，对方待初始化 5000，震动 11|16|1200 / 0|
|t15|命中后首次写生命和气量。震动 10，动作 5010 重启|75|1125 / 15|
|t26–35|5001 初速为 5 / 0.85，先移动再乘 0.85。最后一拍移动前另乘 0.6|77 → 85|1125 / 15|
|t36|对手回 0 并恢复 Ctrl。根指令已失效|87|1125 / 15|
|t39|根 -1 第 19 项读父 v12=30 进入 1100，发出 S1,3 请求。10000 后写回 0，31250 的局部计时仍为 10|89|1125 / 15|
|t52|1100 Time 13。#2 请求 S4,5，#3 锁存并创建弹，#4 创建 8109。发射时 v50=96|103|1125 / 15|
|t58|朝前 88，第七次判框未中|109|1125 / 15|
|t59|朝前 92，首次重叠。锁存伤害 107，登记双方气量 100 / 15，火花 8003，余击数 1→0。对手选入 5000，Time 0，Ctrl 关，保留动作 0，震动 12|109|1125 / 15|
|t60|本席 -2 第 12 项被动加 2，再收 100。对方 5000 Time 1，动作 5012，扣血，震动 12→11，再收 15|211|1018 / 30|

[发射参数校验](../../tools/R19E/literal_dispatch/command_impact_source.py) 逐项检查整数表达式、v52 缺键、浮点乘数、之前的目标关系、气量上限、被动增长和 common 的来源。两项伤害先用整数除法，分别取 `112 × v50 / 100` 与 `112 × v50 / 1000`。该样本发射时得到 107 与 10。若改用接触拍的 95，会错算为 106。t60 的 101 也不能回填。1501–1503 才符合的额外气量条件对 1100 不成立。

[原生观察](../../tools/R19E/literal_dispatch/command_impact_native_probe.py) 在真实队列写完、火花、命中登记、受击更新、能量写入、移除动作选择和释放点读取原值。弹与火花属于物理席根 56 或 57，无一属于命令子体。弹的接触记录从 `(0,-1,0)` 变为 `(1100,0,0)`，次拍为 `(1100,1,0)`。根 MoveContact、MoveHit、MoveGuarded 仍为 0。两根及弹的 HitPause 都为 0。击中后震动递减，受击正文和 Time 继续推进。

[随机与 AI 核验](../../tools/R19E/literal_dispatch/command_impact_random.py) 覆盖双席各 446 拍、1,698 次抽数。根 -2 的 #33、#52、#200 在普通拳 HitPause 内仍消费共享流。200 正文还有 21 次首项抽数和 1 次命中音效抽数。对方 -3 在 Time 1 额外抽数 10 次，其他语音判断 326 次，值表达式 2 次。攻击方在入拍已经攻击时先运行。P2 在 t39 选入前仍排在对方后面，故两席 t39 的 v50 分别为 104、98。双席发射时均已消费 1,665 次，t60 均结束于 861281999。见[逐席摘要](random.json)。

沿用 D10 的两个命令对象、局部时钟和父写顺序。绝对拍 29 的 -3 在 -2 改写 v27 之前仍按缺键查 0，随后才有 31250 和 AI 体 21250。原生检查 AI 体的 57 条 -1 门，以及 20000 正文第 2 项写本地 v59=-1、第 3 项读根缺键并销毁、第 4 项被截断。Core 只实现该人控域中会影响共享流的时钟、按键和生命周期，不提供通用 AI。原生投影只在完成 Step 后读取。

## 九组原生双席

[收据](native.json) 共 18 局、9,842 拍、34,988 次共享流推进。[校验器](../../tools/R19E/literal_dispatch/command_impact_native.py) 对 14 个旧样本各比对前 458 拍，合计 6,412 拍。比对保留物理席、实例、输入、控制器、命中及结算顺序。跨构建排除新增观察点、绘制驱动的弹动画游标和结算后弹槽的释放差异。另检查 D12 全部尾段。

|样本|发射 → 首碰 → 次拍|结果与边界|
|---|---|---|
|parent|52 → 59 → 60|主路径命中 107。Core 只开放这一组|
|near|35 → 35 → 36|初距 50，t22 活指令还有 11。发射当拍命中 106，生命 1120→1014|
|nearGuard|35 → 35 → 36|与 near 相同的间距、普通拳与终键，对手 t33 起按住后。t34 仍在 120，t35 在轮到判框前进入 130，出生即挡，选入 150。t36 生命 1120→1110，双方气量 85→187、15→30，震动 10→9|
|guard|52 → 61 → 62|对方 t38 起后退，从 130 选 150，火花 8052，接触类型 1，震动 10→9，生命 1125→1114。双方气量 111→213、15→30|
|control|52 → 53 → 54|原创对手，命中 117，发射方 103→205|
|pause / super|59 → 60 → 61|原创对手于 t51 分别触发 Pause / SuperPause，t52–58 根停在 Time 13，两个命令对象各按额度推进七拍。恢复只发射一次，命中 117，发射方 103→203|
|late|无|撤去方向和终键，无选态、声音、弹或发射特效|
|miss|52 → 无|只改原包对手的真实输入，t40–47 按上。t52–79 空中不符合受击资格，落地后虽判框但已经错过。无火花、伤害或命中气量|

**消亡分三步。** 主路径 t59 拍末状态为 1、余击 0、物理年龄 8。t60 位置不变、速度清零、物理年龄 9，原动画编号字段仍为 8110，实际动作切为无攻击框的 8111。绘制游标到 28 才释放槽。该次采集主路径分别在 t88、t100 释放。近距命中 t64，近距格挡 t64 / t96，普通格挡 t90，无冻对照 t82，暂停和超停 t89。落空则在 t105 / t95 因边界进入状态 3，t133 / t123 释放。落空尾段仍能进入资格检查，已没有攻击框。近距格挡第一席的短采集到 t180 仍未释放。为核实寿命，另从开场连续复跑到 t780，校验相同输入、窗口内的全部抽数、对局结果和首次结算，再用该次独立长采集观察到 t64 释放。额外 1,166 拍不重复计入总数。单次物理释放拍不能用作固定销毁时限。

## 隐藏候选和门禁

- [入口](../../core/BattleCore/Combat/CommandImpactPlan.cs) 限定首轮、站立单挑、两席镜像、初始 80 间距、固定开场与人控输入。输入限制只排除未证分支。实际选态仍靠指令识别、父变量和 Ctrl。开场对手时钟为受限投影。普通拳仍需原创夹具的真实近身接触和原包 200 攻击框的独立复判。双方的首次气量与生命变化从这次碰撞生成。
- [共享流](../../core/BattleCore/Combat/CommandImpactRandom.cs) 从初始种子正向消费，区分两根和 AI 体。第一拳之后与受击根自己的状态、时钟和 Pending 互证。对手缺少自带 common，由固定引擎的 fallback 提供 5000 和 5001。受击者在 5000 震动期重启动作，进入 5001 时继承。Core 采用 Q16.16，首碰前静止位置与原生 float32 相差小于 0.0004 单位。t58 留有约 0.95 的间隙，t59 重叠约 3.05，不影响判定。
- [对局](../../core/BattleCore/Simulation/RootAction.Impact.cs) 在双方根和两个命令对象行动后推进飞行并判框。只有活体、静止中立且之前没有重叠的对手可接收。t59 的接触与火花用内部收据表达，t60 实扣才发一次 ProjectileHit。次拍不再判框。火花未绘制，声音只核对静音模式下的请求。未替换公开弹池或分配其 ID。
- [快照](../../core/BattleCore/State/CommandImpactState.cs) 增加独立版本位 21474836480000。校验从开场推导的游标、来源、射程、计时、待扣值、生命、气量与命中历史。拒绝跨计划恢复、伪造冻结、重新激活已消耗的弹、提前支付或移动对手。历史重算仅用于校验，不向 Step 注入结果。
- [双席测试](../../tests/BattleCore.Tests/R19CommandImpactTests.cs) 每拍写 BattleCheckpoint，交独立模拟器恢复并重走一步，逐拍比较状态、事件和根轨迹。新增 892 次恢复，t39–60 两席另逐项对照 44 行原生投影。[共享流测试](../../tests/BattleCore.Tests/R19CommandImpactRandomTests.cs) 核对 892 行游标、局部 AI 生命周期和对手时钟。原 D11 的 1,776 次逐拍恢复和 28 次冻结恢复保留在旧计划。
- **继续拒绝** t61 起的正文、后续受击、移除动画完整生命周期与 1100 #5。近距需另证普通拳和活命令入口，格挡需实现对手移动及 130→150，跳跃需证明空中资格与边界，暂停组还需要原创对手的独立随机前缀。不能从这几组原生证据推导出通用受击或原包角色自动链接。

## 同机验收

本次复用精确 D11 工作树的同机 Release、逐项测试记录、原生采集和授权成员缓存，候选独立运行。Python 按模块单独采集，最多四路并行，遇到重复组只计一次。D11 原生投影和前缀校验另从原工作树重算通过。未合并其他候选或主线。

|门禁|实际结果|
|---|---|
|同一双席夹具|D11 两席及关闭功能的 D12 两席均在 t59 的 `CommandShotPlan.Advance` 首碰拒绝。启用后两席均推进到 t60，下一拍仍拒绝|
|核心聚焦|D10、D11、D12 授权 39/39。撤去授权路径，包含命令 Helper 和 E20 动画在内共 69/69|
|历史摘要|两席旧版 64 行与 A+C2 111 行逐字节不变。前者 SHA256 为 `05316d8ff6bc6c4aaf80a4b78443ddd7beb62f35defa82b385b0db111e5673dc`，后者为 `93511bff5ea520fa94d9bb1075bab97c65b6c196baebaee1b9104ce0891887dd`|
|Core Release|D11 6,152/6,252，D12 6,165/6,265。13 项新增全部通过。两版均无跳过，同样 100 个失败。与[历史清单](../r19-e20-c2/core-failures.tsv)逐名、归一化错误和项目栈一致，42 项缺文件、23 项缺目录、35 项缺生成配置|
|独立补件|沿用 D11 补件布局和公开 Kai 夹具，复测双方相同的七类 183 项，均通过，覆盖全部 100 个历史失败名。未抵扣默认环境失败数|
|Python 授权 R19E|60/60 → 70/70。新增 10 项全通过。最后一次近距格挡补采后的 70 项逐项复跑相同|
|Python 其余|导入器 159 模块，704 项中 657 通过，47 项既有跳过，0 错误。另 22 目录发现 204，执行 183，154 通过，27 跳过。Stage31 缺 duel.args.txt 的 2 个错误，以及 R18A–D 缺 terry.zip 的 6 个类初始化错误、21 项未启动，与 D11 相同。[74 条跳过原因](../r19-e20-c2/python-skips.tsv)和 [8 个缺件错误](../r19-e20-c2/other-python-errors.tsv)均无新增|
|Godot 工程|Debug 构建成功，0 错误，既有 CS8602 警告 1 条，位于 BattleSimulation.SourceObjects.cs 第 152 行。未做交互画面及可听音效验收|
|五包 14 行|standard 5、ordered 5、neutral 4。[覆盖表](../r19-global-literal-changestate/coverage.csv)与[位点表](../r19-global-literal-changestate/sites.csv)规范换行后均与旧版相同。合计解析 2275 / 201，局部生成 0 / 3，依赖闭合 0 / 0，最终链接 0 / 0，斜线前后分别为根状态和对象。三个生成项均为同一既有特瑞对象。卢卡尔三行各 196 / 16，后续三阶段均为零。13 个旧常量位点仍未开放|

首次接入时误把 t60 提交后供恢复的边界也挡住，已区分完成态的读取和下一次推进。测试保留了对已结算快照的读回及 t61 的拒绝。为缓解本机 D 盘空间压力，对候选树的 data、docs 及复用的 Go 编译缓存和 NuGet 包缓存启用了 NTFS 透明压缩，未删除历史输入。

## 复跑

工作树和全部私有输入、缓存、日志留在 D 盘。下例使用 D11 本机环境，`$r` 是 D8 工作根目录，`$w` 为 D11 的私有工作区。需准备五个授权 ZIP、对应的已核验成员缓存、固定引擎源码与库。D11 原生采集、输入和历史测试基线按 [D11 方法](../r19-root-command-projectile/README.md) 准备，保持独立树。以下命令在候选根目录执行，新采集使用空目录。

```powershell
. D:/KOF-D8/d11work/env.ps1
$base = "$r/d11"
$prior = "$base/build/d11shot"
$tool = 'tools/R19E/literal_dispatch'
$out = 'build/d12impact-recheck'
$private = "$w/d12-new"
New-Item -ItemType Directory $private -ErrorAction Stop
$env:GOMAXPROCS='2'
$env:GOFLAGS='-p=1'
$env:GOTOOLCHAIN='local'
$env:GOTELEMETRY='off'
$env:UseSharedCompilation='false'
$env:DOTNET_PROCESSOR_COUNT='2'
python -B "$tool/command_impact_source.py" --archives @zips --capture $prior --out "$private/impact.json"
if ($LASTEXITCODE) { throw 'source' }
python -B "$tool/command_impact_random.py" --archives @zips --capture $prior --dest "$private/random" --check
if ($LASTEXITCODE) { throw 'random' }
python -B "$tool/command_impact_native_probe.py" --repo "$r/ikemen" --libs "$r/dll" --archives @zips --cache "$r/src/build/d8focus/build/probe/chars" --out $out
if ($LASTEXITCODE) { throw 'probe' }
foreach ($case in 'parent','late','miss','guard','near','control','pause','super','nearGuard') {
    foreach ($side in 1,2) {
        python -B "$tool/command_impact_native_probe.py" --out $out --case $case --side $side
        if ($LASTEXITCODE) { throw "$case$side" }
    }
}
python -B "$tool/command_impact_native.py" --capture $out --d11 $prior --check
if ($LASTEXITCODE) { throw 'native' }
```

若绘制进度过慢，标准窗口结束时尚未释放，可在同一次构建上以相同组别和席位加 `--tail 600` 重跑，随后重做 `--check`。延长观察不改变判框和结算的比较窗口。

下例需要精确 D11 已生成的 Release 程序集、`build/reg/core.trx`、快照和五包对照记录。复跑旧门禁时，在 D11 与候选均使用同一授权输入。核心全量在历史缺件环境中返回 1，需逐项对照失败名、归一化消息和项目栈。补件结果可在两树均有 `build/reg/supp.trx` 时，用 `--supplement` 追加校验。红绿对照用同一测试正文分别编译到独立临时目录，链接旧 DLL、关闭功能的新 DLL 和显式启用的新 DLL，检查实际加载程序集及两席失败栈。

```powershell
$env:NEWKOF_D10_NATIVE="$r/d10/native"
$env:NEWKOF_D10_SLICE="$w/inputs/d10slice.json"
$env:NEWKOF_D10_ARCHIVES=$env:R19_D6_ARCHIVES="$r/archives"
$env:NEWKOF_D11_NATIVE="$w/native"
$env:NEWKOF_D11_SLICE="$w/inputs/final.json"
$env:NEWKOF_D11_ARCHIVES="$r/archives"
$env:NEWKOF_D12_CAPTURE=$prior
$env:NEWKOF_D12_RANDOM="$private/random"
$env:NEWKOF_D12_NATIVE=(Resolve-Path "$out/projection").Path
New-Item -Type Directory -Force build/reg | Out-Null
python -B "$tool/snapshots.py" --a2 .
if ($LASTEXITCODE) { throw 'snapshots' }
dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1 --logger 'trx;LogFileName=core.trx' --results-directory build/reg
python -B "$tool/command_impact_regression.py" $base --pair "$private/ref"
if ($LASTEXITCODE) { throw 'pair' }
python -B tools/R19E/global_literal_audit.py --archives @zips --output "$private/matrix"
if ($LASTEXITCODE) { throw 'matrix' }
python -B "$tool/command_impact_regression.py" $base --matrices "$w/py/matrix-next" "$private/matrix"
if ($LASTEXITCODE) { throw 'core' }
python -B "$tool/command_impact_regression.py" $base --python "$private/python" --collect "$r/archives"
if ($LASTEXITCODE) { throw 'python' }
dotnet build NewKOF.csproj -c Debug -p:NewKofPaletteAcceptance=true -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1
```

[回归核验器](../../tools/R19E/literal_dispatch/command_impact_regression.py) 的 Python 双采集模式按模块串行运行。已有两侧同条件结果时，去掉 `--collect` 和目录参数，仅做逐项比较。仓库仅保留源代码、断言、常量与脱敏摘要。未提供 ZIP、素材、完整轨迹、可执行文件或机器日志。
