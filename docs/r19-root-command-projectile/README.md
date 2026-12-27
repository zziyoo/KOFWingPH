# D11　1100 首次发射与碰撞边界

精确父提交为 [D10](../r19-root-command-helper-source-birth/README.md) `5d3a30836529da271ac2731bc7729cf41654d6f0`。独立分支 `audit/r19-root-command-projectile`。只研究人控 12 色、第一回合、两名根角色的这一段。首发控制器的 1 基序号是 #2、#3、#4。

**结论**　隐藏入口可验证 1100 的第二次声音请求、弹和特效的创建及首次碰撞前的飞行。原生主样本在 t59 命中，Core 在该拍拒绝结算。正式新增生成、依赖闭合和最终链接均为 0。

## 证据范围

- [原包检查器](../../tools/R19E/literal_dispatch/command_shot_source.py) 从五个本地 ZIP 重新执行 D10 的源图、编译报告和拒绝项检查，再核对 1100 正文、AIR、投射物的条件、伤害表达式、能量读取、效果与碰撞几何。D10 的源审核参照对手是假零，`parent` 和 `late` 实际原生对手是古利查力度。本次另外固定实际敌人的 ZIP、DEF、异名分支、坐标系、缩放及中立 AIR，不将两者视为同一个包。古利查力度缺 common、8 项解析问题和动作 7060 重复仍然存在。中立几何只适用于该动作，不能证明对手可自动从受击态返回。
- [原生采集](../../tools/R19E/literal_dispatch/command_shot_probe.py) 在 Ikemen-GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的 D10 观察构建上增设只读点。观察声音调用与静音返回、Projectile 和 Explod 分配完成、动作前后、实际进入碰撞的双方、变换后的框、原命中判断与结算结果，不重算触发器。固定初始种子 191702。按物理席分别从开场跑，比较时保留创建者、席位和实际实例关系，只把镜像空间投影为朝前距离。
- [逐拍核验](../../tools/R19E/literal_dispatch/command_shot_projection.py) 对每个 `parent`、`late` 的前 441 拍重跑 D10 检查，对比旧投影、RNG 调用者和重叠窗口收据。第二个 Helper 仍由 #21 改写 v27 后在 #153 实际创建。绝对拍 0、29 出生的两体各有独立时钟，第一体与第二体顺序固定。t18 父 v12 写 30，t28 按长幼先后写 0、30、0，t29 写 30。t36 缓冲已空。t39 根 -1 #19 先读 30，选入 1100，第一体随后清零，第二体局部 v2 仍是 10。去掉 t15–18 指令的 `late` 不选入。
- [前缀核验](../../tools/R19E/literal_dispatch/command_shot_prefix.py) 检查人控 AI 入口、对象存续和共享流。绝对拍 29 的 -3 在 #21 赋值之前按缺键 0 查询，实际重定向到第一体；这一拍稍后 192 正文才创建 21250。此后 -3 读到 21250 的本地 v59 缺键。该体执行自己的 -1 命令检查和 20000 正文。t8 仍可读到它，动作时写本地 v59 为 -1，根 v59 没被写入，t9 起 -3 查询到 0 个。不能把 AI 对象与命令对象合并，也不能把一次缺键观察当作常量折叠依据。

## 双席逐拍结果

[14 局收据](native.json) 每局 458 拍，开战 t0 在绝对拍 385，共 6,412 拍、22,248 次共享随机推进。首接触窗口共 50 次对敌方根的判框，10 次命中、2 次格挡。观察持续到 t72，未见此弹重复接触。下表是两席各自的结果，伤害取首接触记录并核对下一拍扣血。

|组别|条件或参照|选入 1100|发射|首判 → 首接触|发射时 v50|结果|
|---|---|---:|---:|---|---:|---|
|parent|初距 80，原包对手|39|52|52 → 59|96|命中 107|
|late|去掉 t15–18 方向和终键|无|无|无|无|无 1100、声音请求、弹或发射特效|
|near|初距 50|22|35|35 → 35|95|命中 106|
|guard|对手 t38 起后退防御|39|52|52 → 61|105|格挡 11|
|control|原创对手，无暂停|39|52|52 → 53|105|命中 117|
|pause|原创对手 t51 请求 Pause|39|59|59 → 60|105|命中 117|
|super|原创对手 t51 请求 SuperPause|39|59|59 → 60|105|命中 117|

`near` 入口真指令剩余 11，父 v12 为 30，当拍无清零。它证明可以出生即命中，不能证明过期指令在 t22 选态。`late` 的 t39 父 v12 缺键。两组冻结以 `control` 为参照，在 t52–58 分别消耗 Pause 或 SuperPause 的 7 至 1 拍。根保持 1100 Time 13，无正文调用。两个命令对象按自己的额度各动七拍。恢复后只发射一次。不能由此推断原包敌手会发起同样的暂停。

### 主样本的创建与首次碰撞

|拍或阶段|固定引擎观察|
|---|---|
|t8 至 t18|本席按 x，t14 普通命中。十拍命中停顿内输入下、斜前下、前、x，对方 t15 按 c。命中停顿与全局冻结分别记录。|
|t39|#1 在入口调用 S1,3，默认通道 -1。根选态早于命令子体写回。|
|t51|1100 Time 12，动作第七元素偏移 0，#2–4 全假。|
|t52 根正文|前六元素时长 1、2、3、2、2、2。第七元素偏移 1 对应 Time 13。#2 调用 S4,5，通道 -1。#3 读参数并创建弹。#4 创建 Explod。#5 未退出。两次声音均在 `-nosound` 返回，仅证明调用。|
|t52 #3|根实例分别为 56、57，弹的所属席索引分别为 0、1，ownerId 等于该根实例。ID 1100，动作 8110，优先级 10，余命中数 1。根 x 分别为 -60、20，弹在朝前 60、y=1 创建，世界 x 分别为 0、-40。两个 12000 都不是创建者。|
|t52 #4|发射特效 ID 0、动作 8109，与弹同属根。绑定锚点为根加 (0,3)，来自 draw.offset。控制器另有朝前 27、向下 4 的相对偏移，bindtime=1、优先级 5、独立调色。锚点不能当作最终绘制位置。|
|t52 后段|发射者正文返回，对方行动，10000、31250 执行。弹 update 朝前 4 后才进行本拍首次有效判框，世界 x=4、-44。判框后 tick，物理年龄从 0 到 1。|
|t52–58|相对根向前 64、68、72、76、80、84、88，七次均未碰撞。按单位比例、双方朝向、真实攻防框及边界相接规则独立复算。|
|t59|朝前 92，世界 x=32、-72。敌方根 x 约 50.95014、-90.95015。首次重叠后创建 8003 火花，结果为命中，震动 12，弹余命中数降至 0。对手待进入 5000、Time 0、Ctrl 关，生命仍是 1125。防御组另为 8052 火花、150、震动 10。|
|t60|对手 5000 Time 1，生命 1018，能量 15 → 30。接触拍和扣血拍分开。|

[共享流和 AI 收据](prefix.json) 对正负两组双席各检查至 t60，共 1,784 拍，其中与 D10 重合 1,764 拍。AI 体 21250 每拍先检查自身 -1 的 57 项。根 v30 在开战拍从 0 写为 387。t8 该体 20000 正文第 2 项写本地 v59，随后第 3 项读父 v59 缺键并销毁，第 4 项被截断。两个 12000 继续存在。

两席主样本 t52 均从 832846254 开始。根 -2 的 #33、#52、#200 依次推进至 348579832、245847408、198849428。稍后对手 -3 推进至 577781664。#2–4 本身没有额外抽数。#3 先两次读 v52 缺键，再为命中和防御各读一次 v50=96、f10=1、f37=100，得到 107、10 及双方能量参数。t59 的 v50 已为 95。命中使用发射时求得的值，不能取碰撞拍的随机值。换对手或防御输入也可能改变共享流。

## 隐藏运行时和拒绝条件

- [受限操作数](shot.json) 由授权输入重算。只有内部 `SourceObjectPlan.CommandBirth` 显式传入额外参数才启用 [CommandShotPlan](../../core/BattleCore/Combat/CommandShotPlan.cs)。沿用 D10 固定人控与开场限制，等待 30、阶段一 356。旧入口仍在 Time 13 拒绝。操作数校验覆盖来源、动作时钟、音效、几何及关闭标志。没有启用通用转换器。
- 实际 `BattleSimulation.Step` 在根正文依次记录请求、弹和特效，所有根及命令子体行动后才按方向移动并执行矩形重叠检查。只维护独立的接触前状态，普通战斗弹池及其 ID 不变。只接受静止站立的对手、空输入和已审的几何，最多七次无接触推进。检测到重叠时整拍拒绝，既不提交半个发射也不生成伪命中、扣血或能量。动作 8110 的四个元素攻击框相同，检查的是实际物理寿命和框。画面提交会影响引擎动画游标，不用绘制游标替代物理时钟。
- 暂停入口只接受宿主已排队、由对方发起、边界恰为 Time 13 的七拍全冻。沿用暂停计数和两体的各自行动额度。未实现对手发起控制器、任意飞行中暂停或时限结算。检查点在含冻结记录或飞行状态时增加版本位 10737418240000，计划指纹区分是否启用。读取与下一次 Step 分别验证持有者、出生拍、时钟、方向、锚点、对方位置、余额和之前经过的框。拒绝跨计划恢复及跨越首碰的存档。
- [Core 测试](../../tests/BattleCore.Tests/R19CommandShotTests.cs) 从空状态和镜像输入出发。原生记录仅用于事后断言。主正负例双席各跑 444 拍，每拍写入 BattleCheckpoint，再交新模拟器读取和重走一步，逐次比较序列化状态、事件和根轨迹，共 1,776 次。t39–58 另对照 80 行原生投影，含 Time、控制器序号、请求、相对位置、寿命、检测与接触。暂停双席另验 28 次逐拍恢复、恢复时发射及不重发。
- 夹具的普通拳与对手为原创。使用普通击退、受击和摩擦推进间距，没有写入原生位置、接触或随机历史。双方的位移曲线与原包有差别。仅比对列出的相对量。保留近距离当拍拒绝和主样本 t59 拒绝，近距拒绝夹具没有复制原生 t22 路由。原生 guard 和 near 没有开放为 Core 可玩路径。
- 下一步要让战斗内的两个根及 AI 真实消费同一随机流，并在发射时按完整 -3/-2 前缀锁存伤害和能量。还需对手原生受击位移、资格和防御分支、消弹、火花、震动、次拍结算和 #5 退出。继续拒绝 #8 动态 SelfState、#192 的 5050 和旧 13 处常量 ChangeState。没有增加正式生成、依赖闭合或链接。

## 复跑方法

工作树、授权 ZIP、引擎和只读缓存均在 D 盘。以下 PowerShell 示例沿用 D8 本机环境脚本，设置 TEMP、TMP、TMPDIR、Python、Go、NuGet、DOTNET_CLI_HOME 和 Godot 各目录。`$r` 是本机 D 盘私有根目录，`$zips` 是五个授权 ZIP 的路径数组。另需已核验的 D8 成员缓存、D10 的原生投影和同机 D10 干净工作树。可按 [D10 复跑说明](../r19-root-command-helper-source-birth/README.md) 重新采集。Go 版本 go1.27.4 windows/amd64。新建目录，私有记录留在 build 或仓库外。

```powershell
. D:/KOF-D8/d11work/env.ps1
$tool = 'tools/R19E/literal_dispatch'
$base = "$w/base"
$e = "$w/fresh"
$out = 'build/d11shot-fresh'
New-Item -ItemType Directory $e -ErrorAction Stop
$env:GOMAXPROCS='2'
$env:GOFLAGS='-p=1'
$env:GOTOOLCHAIN='local'
$env:GOTELEMETRY='off'
$env:DOTNET_PROCESSOR_COUNT='2'
$env:UseSharedCompilation='false'
python -B "$tool/command_helper_birth.py" --archives @zips --out "$e/slice.json"
if ($LASTEXITCODE) { throw 'birth' }
python -B "$tool/command_shot_source.py" --archives @zips --out "$e/shot.json"
if ($LASTEXITCODE) { throw 'source' }
python -B "$tool/command_shot_probe.py" --repo "$r/ikemen" --libs "$r/dll" --archives @zips --cache "$r/src/build/d8focus/build/probe/chars" --out $out
if ($LASTEXITCODE) { throw 'probe' }
foreach ($case in 'parent','late','near','guard','control','pause','super') {
    foreach ($side in 1,2) {
        python -B "$tool/command_shot_probe.py" --out $out --case $case --side $side
        if ($LASTEXITCODE) { throw "$case$side" }
    }
}
python -B "$tool/command_shot_projection.py" --archives @zips --capture $out --dest "$e/native" --check
if ($LASTEXITCODE) { throw 'native' }
python -B "$tool/command_shot_prefix.py" --capture $out --check
if ($LASTEXITCODE) { throw 'prefix' }
```

原环境成对运行。先看 TRX，再检查失败签名。两边均保留历史缺件，`dotnet test` 全量退出码为 1。对比工具另有 `--supplement` 用于已有双侧补件 TRX 的情况。Python 比对工具移除可选授权环境，只有 R19E 获得授权包目录。去掉 `--collect` 及其参数可只读复查既有 Python 记录。

```powershell
$env:NEWKOF_D10_NATIVE="$r/d10/native"
$env:NEWKOF_D10_SLICE="$e/slice.json"
$env:NEWKOF_D10_ARCHIVES=$env:R19_D6_ARCHIVES="$r/archives"
foreach ($tree in $base,$PWD.Path) {
    Push-Location $tree
    try {
        $env:PYTHONPATH="$PWD/tools/MugenImporter"
        if ($tree -ne $base) {
            $env:NEWKOF_D11_NATIVE="$e/native"
            $env:NEWKOF_D11_SLICE="$e/shot.json"
            $env:NEWKOF_D11_ARCHIVES="$r/archives"
        }
        New-Item -ItemType Directory -Force build/reg | Out-Null
        python -B "$tool/snapshots.py" --a2 .
        if ($LASTEXITCODE) { throw 'snapshots' }
        dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1 --logger 'trx;LogFileName=core.trx' --results-directory build/reg
        python -B tools/R19E/global_literal_audit.py --archives @zips --output "$e/matrix-$(Split-Path $PWD -Leaf)"
        if ($LASTEXITCODE) { throw 'matrix' }
    } finally { Pop-Location }
}
python -B "$tool/command_shot_regression.py" $base --matrices "$e/matrix-$(Split-Path $base -Leaf)" "$e/matrix-$(Split-Path $PWD -Leaf)"
if ($LASTEXITCODE) { throw 'core' }
python -B "$tool/command_shot_python.py" $base "$e/paired" --collect "$r/archives"
if ($LASTEXITCODE) { throw 'python' }
dotnet build NewKOF.csproj -c Debug -p:NewKofPaletteAcceptance=true -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1
```

本次采集分批使用相同探针和独立可写目录，核对了配置、观察源码和引擎指纹。Python 全量实际按模块分进程调度，提交的比对工具也提供串行采集入口。详细证据只在本机。无私有环境时 Core 使用提交的操作数和摘要，不能替代原包重算与原生运行。

## 同机对照与复审

完整计数见[脱敏汇总](acceptance.json)。D10 和候选分别在 D 盘的两棵树运行。D10 的本机旧切片与基线提交有差异，早期试跑已弃用。重新从五包生成后，两版使用同一 D10 输入。D10、D11 操作数均与库内文件按 LF 相同。开发中第一轮断言还误判了 t39 父写顺序，已按选态后由 10000 清零的观测修正。

- 双席红→绿使用同一份测试源码和相同原创击退参数，分别引用两版 Release 程序集。用 D11 夹具的 Start、Input 和 Plan 运行到 t58，验证 t39 过期选态、两次声音请求且其余拍没有重复。D10 与未启用的 D11 均在 t52 抛出 `Unlinked projectile and effect boundary`。只有显式传入操作数的 D11 两席通过。仓库测试中的 `NoPartialCommitOrBorrowedLaunch` 保留对旧入口的拒绝检查。
- Core 的 D10/D11 授权聚焦 26/26，撤去私有输入后 D9–D11 合计 30/30。E20 两席 64 行和 A+C2 111 行逐行未变。Core Release（SDK 10.0.403，net8.0）全量从 6,139/6,239 变为 6,152/6,252。13 个新增测试全部通过。两边均为 0 跳过、100 项既有失败，其中 42 缺文件、23 缺目录、35 缺生成配置。失败名、归一化消息和项目栈与 [A+C2 清单](../r19-e20-c2/core-failures.tsv) 全部相同。在另一份已补齐本地输入及公开 Kai 夹具的布局上，两版各复测七类，均为 183/183，包含所有 100 个旧失败名。补件结果独立记录。
- Python 3.11.9 授权 R19E 从 48/48 增至 60/60。新增 12 项去掉原包目录后 7 通过、5 条件跳过。两边 Importer 各 159 个模块 704 项，657 通过、47 跳过。其余 22 目录各发现 204，执行 183，154 通过、27 跳过。Stage31 缺 duel.args.txt 有 2 个运行错误。R18A、B、C、D 各 1、1、3、1 个类缺 terry.zip，21 项未启动。全部 [74 个跳过原因](../r19-e20-c2/python-skips.tsv)与 [8 个缺件错误](../r19-e20-c2/other-python-errors.tsv)相同。
- 在独立补件目录，R18A/B/C/D 和 Stage31 五套各侧合计 35/35。另用只读缓存补跑原跳过项，两侧各 56/56，含 Importer 43、Stage32 五项、R19C 八项。仍有 18 项历史跳过没有补跑。补件不计入默认结果。
- Godot 工程 Debug 构建通过，0 错误，1 条既有 CS8602，位于 BattleSimulation.SourceObjects.cs 第 152 行。未运行交互场景，不作画面或可听音效验收。

### 五包 14 行

两版重新跑 [global_literal_audit.py](../../tools/R19E/global_literal_audit.py)。[覆盖记录](../r19-global-literal-changestate/coverage.csv) 和 [位点清单](../r19-global-literal-changestate/sites.csv) 规范换行后与历史文件逐字节相同。每列按根状态 / 对象状态计数，跨模式合计会重复同一状态。

|模式|行数|已解析|局部生成|依赖闭合|最终链接|
|---|---:|---:|---:|---:|---:|
|standard|5|794 / 70|0 / 1|0 / 0|0 / 0|
|ordered|5|794 / 70|0 / 1|0 / 0|0 / 0|
|neutral|4|687 / 61|0 / 1|0 / 0|0 / 0|
|合计|14|2275 / 201|0 / 3|0 / 0|0 / 0|

三项生成都是既有的同一个特瑞对象。卢卡尔三行每行各解析 196 / 16，其余三阶段均为 0 / 0。14 行仍为 unverified。隐藏夹具不计入任何正式成功数。

本次工作在 D 盘的独立树执行。初期磁盘空间不足，为 D8 的 SDK 和 MinGW 工具目录启用了 NTFS 透明压缩，未删除旧数据。没有更改正式角色可见性、正式包或其他分支。提交只含源码、测试、文档和脱敏数据，不含原包、私有成员、二进制、完整轨迹和本机日志。
