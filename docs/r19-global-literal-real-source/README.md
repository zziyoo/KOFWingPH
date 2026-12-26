# 原包 State -2 的实战触发核查

**卢卡尔第 192 项在固定原生引擎中有双席正样本。原包新增自动闭合 0，新增实际链接 0。** 五个角色的 13 个常量位点仍全部拒绝安装。复核范围为单人首局。没有改动原包、正式数据、角色可见性或默认开关。

## 基线和择取

[实验主线 CI #118](https://github.com/zziyoo/KOFWingPH/actions/runs/51966458906) 的 push 对应 `codex/r19-c-real-action` 精确 `5bc102c386b900cfa2777f630bafb5b89cc414d2`，结果为 success。确认后才从此提交建立 `audit/r19-global-literal-real-source`。CI 结论只归属 A2。D4 独立远端分支保留在 `4371eb6bf4a9497f54734db43a99eb6df6be864a`。

| 依赖 | 原提交 | 本分支 |
|---|---|---|
| D 的 14 行工具和四阶段基准，供 D2 复用 | 1af5531 | f5498f5 |
| D2 的诊断与解析核对 | bb87ed2 | 91043e8 |
| D3 的原生协议、负例与纯调度 | 6d4dcef | 495ac4a |
| D4 的对局红测、显式接入、异步夹具、恢复校验与审计 | 2c8ebd6、7bb359d、cecfbcf、0b86a5b、4371eb6 | ef0fb01、35b2fba、25cb4a2、d99ecfd、5ba9bbf |
| 集成检验 | 本次 | 0cce752 |

逐个 `cherry-pick -x`，无文本冲突。A2 相对 E20 改动的 24 个文件逐个核对 Git 对象，均未变动。D4 的原创五种 JSON 仍锁定在默认关闭的试验入口。所有受击数据仅供观测，未加入该入口。没有为原包新增 Core 或转换器白名单。

D 工具初次复跑出现 `compiler differs from E20`，4 项中 1 项出错。改为单独固定 A2 编译器 LF 指纹 `c58717ff2bc55ebf638226c838d23486a62669a3e217a6d4bbc69e584b25a6a8`，保留原始 E20 编译器收据指纹。两套已发布收据仅剔除环境相关的 manifestSha256 和 compilerSha256 后整份比较。再次测得 4/4 通过。现场重编的每一行仍须匹配 E20 的 ZIP、DEF、策略、域、测量值、[D 矩阵](../r19-batch-blocker-matrix/matrix.csv)和 [D2 四阶段与位点](../r19-global-literal-changestate/coverage.csv)。

## 13 处的调查顺序

优先选源目标唯一且能靠现有授权双方、活体单人输入重现的路径。其余按还需增加的前提、触发组、前序会截断或冻结的控制器和动画入口排查。同层顺序只表示排查顺序。编号从 1 起，条件列按 [D2 位点表](../r19-global-literal-changestate/sites.csv) 记为 triggerall 条数加每组条数，斜线分隔或组。前缀列不含普通写入。显式动作存在只证明有非空 AIR，不能据此认定所有依赖闭合。

|次序|角色与 -2 项 → 目标|条件|前缀关键项|目标、可达性与动画证据|
|---:|---|---|---|---|
|1|卢卡尔 192 → 5050|3 + 1/2|8 动态 SelfState，190 累加，191 清零|唯一。12 色实战连击触发，继承后切 5050。详见下文|
|2|特瑞 180 → 50|2 + 1/1|13、14 跳转，60 Pause|唯一。近敌身份与作者、820/821、823 元素 6 和自身离地姿态。五包匹配身份 0，动作 823 为 0，50 继承|
|3|特瑞 183 → 50|2 + 1/1|同上，另有 180|唯一。另一个身份门槛也零匹配，不能合并两个源位点|
|4|草薙京 29 → 190|1 + 1|13 Pause、24 跳转、28 SuperPause|唯一。要求 Turns 与 5900，显式动作 0|
|5|特瑞 14 → 5903|3 + 1|13 跳转|唯一。要求轮换队、后续回合与新上场，显式动作 9999|
|6|草薙京 24 → 6010|0 + 2|13 Pause|唯一。要求死亡和前防御态，继承，忽略命中停顿|
|7|特瑞 13 → 190|3 + 1/1|无前序跳转|原始两份、有效一份。轮换开局与身份条件，原始头为 0 或继承|
|8|假零 1 → 190|2 + 1|无|两份有效定义，轮换开局，190 或继承|
|9|假零 2 → 190|4 + 18 组各 1|1 跳转|同号歧义，开场身份分支，不能按顺序猜定义|
|10|古利查力度 2 → 120|5 + 1|无前序跳转|防御分支，缺根定义和原包 stcommon，入口无从核对|
|11|古利查力度 3 → 130|4 + 1|2 跳转|同上，缺 130|
|12|古利查力度 4 → 121|5 + 1|2、3 跳转|同上，缺 121|
|13|古利查力度 5 → 131|5 + 1|2、3、4 跳转|同上，缺 131|

共 7 处有效定义唯一但未闭合、2 处歧义、4 处缺失。其中 6 处连原始定义也唯一。排除缺态时没有借用引擎公共状态替换原包依赖。特瑞两处 50 的身份比较只输出匹配数，未改对手身份和动画。

## 真实原包路径

重用 [fd902324 的只读根观测点](https://github.com/zziyoo/KOFWingPH/tree/fd902324d49f0dffdced7578800fca804f4efe2c/tools/R19E/root_schedule)和 D3 物理席切换。固定 Ikemen-GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，仅追加决策瞬间的标量观测。原生单人首局，初距 120，随机种子 191702。两席均为人类控制器，脚本将按键送入原生输入层，t0 为首个 RoundState 2。两份 ZIP 逐成员核验后原样使用 DEF、CMD、CNS、AIR、ACT、SFF。隐藏窗口，禁声，无训练模式或直接写状态、能量、计数、动画、生命。假零 1 色与卢卡尔 12 色对局，各自交换 P1/P2，方向按席位镜像。

1. 假零从零气开始，在 t8、93、178、263、348 各输入四拍 下、下前、前、前+x。状态 1000 五次空挥，每次加 208。t430–451 持续前行。t456 起依次输入 下、下前、前、下、下前、前、前+x。t462 进入 2000，剩余 40 气。
2. t465–489 存在 SuperPause，卢卡尔此时没有执行 -2。完整对局包含这段前置冻结。t493–573 才是逐拍比较段，卢卡尔存活、属于本席、按键控制有效，未处于 Pause、SuperPause 或 HitPause。受击震动另列，不能与 HitPause 合并。
3. 基本组 chain 中卢卡尔始终空输入。palette11 只在选角时改用原有 11 色。recover 只给 12 色卢卡尔在 t551 输入 x+a。三个场景各有两场独立对局。逐拍核对 t0–573 全部物理输入，6 × 574 = 3444 拍。每场比较窗口 81 拍，共 486 拍观测。两席投影逐列相同才按场景合并为 [243 行](frames.csv)。这是源引擎投影，未向 BattleSimulation 喂入原包轨迹。
4. [脱敏收据](receipt.json) 含源/引擎、观测代码、二进制和直接 DLL 的摘要、三模式依赖与投影摘要。保留源码版本未声明的事实，固定引擎对卢卡尔根实际读数为 0.5。不能将此读数等同于 D4 所需的显式 1.0。
5. 在第二个空目录离线重建，再用 `--check` 交换席位重跑同样六局。两轮的探针摘要、脱敏投影及收据均一致，投影 SHA-256 为 `b82d0655c21699d90e1e8965358c2c3cd0c8b702c500fc4728c6a2f18ee40177`。统计只取一轮。原始轨迹含未投影数据，未将原始压缩文件计为逐字节一致。

|场景与时点|源触发和实际调度|
|---|---|
|chain t549|第 20 击，v8 已为 203。第二组还要求 hitcount 大于 20，第 192 项拒绝，继续至第 249 项，初始化 5000。|
|chain t551|待初始化 5000，Time=0、Ctrl=0、HitPause=0、hitshaketime=1，动画 5002 第 2 元素。-3 访问 166 项，-2 第 8 项动态 SelfState 判假。第 190 项把本席 v8 从 203 加 4 到 207，191 未清零，192 两次读到 207。LifeMax 1000，未到第一组阈值 334，第二组阈值 200 且第 21 击成立。|
|同一拍的后续|第 192 项实际选中本席 5050，-2 剩余 57 项未访问。-1 读取 5050/0/0，待初始化标记为真。57 条 ChangeState 均未命中，未改选。只初始化一次 5050，原 5000 未初始化。A/H/N 头沿用 5002 既有时钟，正文第 2 项切 5050，从 0 开始。帧末 5050/1/0，动画元素 1、已走 1 拍，生命 793。|
|chain t552–562|t552 已在 5050，拒绝再选，帧末新碰撞置 5020 待进入。t553、555 再次选中，v8 分别为 211、215。两次都从 5050 动画切回同号动作，实测时钟归零。t561 正文第 7 项转 5100，当拍初始化并进入动画 5100。t562 第 191 项清零。|
|palette11|t551 同为第 21 击，当拍伤害 4，v8 仍是 0。没有第 192 项选态，帧末为 5000。全局判断与碰撞后的引擎动作分别记账。|
|recover|t551 仍由 -2 选中 5050，-1 未改选，初始化 5050 后其正文第 5 项读到 recovery 命令，SelfState 到 5200 并在同拍初始化，截断正文后两项。t552 没有新增伤害，仍可凭累积量和 hitcount 再选 5050。该组每席命中 t551、552、553、555。|

**每席实际选中次数**为 chain 3、palette11 0、recover 4。合计 14 次选中只对应 1 个物理源位点。没有观察到 -1 改选成功，D3 原创改选样本与此处的正文改选分开报告。

CSV 中 state 至 clock 取自 192 判定点，v8 为 190 前值。gates 对应 190、191、192，y 表示真、n 表示假，body 另用 d 表示直接执行。visited 是 -2 实际访问项数。chain 中数字是执行的块，S 后为源块和选中状态，I 表示初始化，engine 表示无脚本调用者的引擎跳转，-10 是公共 +1。end 列为帧末。clock 为原生动画 curtime，animTime 是另一项引擎读数。逐拍比对限于上述投影字段，不要求两席的绝对位置、对象 ID 或所有随机写入完全相同。

## 为什么继续阻塞

|层面|已经证明|未闭合的依赖|
|---|---|---|
|素材与 AIR|5002 两帧时长 1、4，5050 单元素时长 −1，5100 单元素时长 4。所查有效帧的 SFF 键均唯一|5050 没有显式头动画，继承取决于上游。派生动作 5060 不存在，有 SelfAnimExist 守卫，不能直接计为本次必需缺件。5210 有动作头但解析帧数为 0，不能按非空时间轴处理。没有做像素验收|
|转换器|三模式均解析 5000、5020、5050、5100、5200、5210 各一份。对应的解析 / 生成 / 依赖闭合 / 实际链接逐态均为 **1 / 0 / 0 / 0**|5050 三模式首个缺口均为第 1825 行继承时钟。其他入口还存在受击条件、指令路由等缺口。整角另有 2850、2851 的 4 个条件解析问题，不归因到第 192 项|
|运行时|固定引擎证实受击待选、v8 写入、-2 截断、-1 不改选、正文、动画和恢复次序|既有 D4 限定无接触、无冻结、静止原创上下文。原包还需要版本、真实命中历史、受击待选、完整 -3/-2 前缀与 -1、随机与 Helper、恢复/落地和检查点可达性。一次判假不能消除动态第 8 项|

**下一项最小缺口**是让真实命中在全局控制器之前产生可恢复的本席受击上下文，先以 t549 和 t551 为一对反正例。要保存待初始化的 5000/5020、受击时的原动作和时钟、伤害、hitcount、震动、v8 和控制权，逐拍从真实检查点恢复，再验证 5050 继承和正文切换。仅看帧末生命差会漏掉判定时尚未结算的伤害。后续仍须证明动态前缀的封闭范围和恢复分支，不能仅凭这对样本生成整条路线。

## 回归门禁

Windows，.NET SDK 10.0.403，Release net8.0，Python 3.11.9。两份工作树同机同设置，对照为未修改的 A2，候选以 5ba9bbf 的 Core、编译器和 D4 测试为准。CI 等待期间先在 D4 的隔离目录试输入，候选通过本地集成门禁后在新目录重建引擎、重新核对原包并重采六局。首次路线预验未配置 MinGW 的传递 DLL 搜索路径，进程启动失败，未产生样本。补齐本地路径后才取数。正式复跑使用完整工具链环境。

|项目|A2|候选|核验|
|---|---|---|---|
|Core 全量|6069 通过，100 失败|6080 通过，100 失败|旧 6169 项同名和结果多重集一致，新增 11 项全过|
|Core 定向|88/88|99/99|E20/C2 88、D3 5、D4 6。D4 的原生投影 110/110，BattleCheckpoint 恢复 190/190|
|旧检查点|64 + 111|64 + 111|两列逐拍相等，111 帧另与 A2 的[存档](../r19-e20-c2/checkpoints.sha256)逐行相等|
|MugenImporter|657 通过，47 跳过|相同|159 个模块、实跑 704 个 ID、跳过理由相同|
|其他 23 个 Python 目录|211 发现、190 实跑、161 通过|230 发现、209 实跑、180 通过|新增 19 项通过。两侧均有 2 个 Stage31 缺参数错误、27 跳过。另有 6 个类缺 ZIP，21 项未启动|
|Godot.NET.Sdk 4.7.2 Debug|0 错误，1 警告|相同|同一 CS8602 位于 BattleSimulation.SourceObjects.cs 第 152 行。没有以本地构建代替画面验收|
|授权 ZIP 矩阵|[A2 已发布结果](../r19-e20-c2/matrix.md)|现场复编 14 行一致|标准 5 行 3109 缺口、ordered 5 行 4493、neutral 4 行 2728。草薙京无唯一源 0，不做 neutral|

- 三种 Helper 动画分别保留显式不同动作重启、缺省动作继承、显式同动作重启。取边时的动作与 tick 分别为 2202/0、2201/4、2201/0。检查点序列 SHA-256 为 `05316d8ff6bc6c4aaf80a4b78443ddd7beb62f35defa82b385b0db111e5673dc` 和 `93511bff5ea520fa94d9bb1075bab97c65b6c196baebaee1b9104ce0891887dd`。
- [100 项旧失败](../r19-e20-c2/core-failures.tsv)按消息与项目栈去除工作树根和行号后逐项匹配，测试名排序摘要 `7108ef5accdf4c7b32028e96b98a196cc3536262ec94abc2c27bc528ab9b5a3a`。在独立副本仅补缺失项并逐字节核对已有文件，两侧 7 类各 183/183 通过，覆盖全部 100 个失败名。
- Python 实测按模块分配 7 个工作进程，以 startTest 和完整发现结果交叉核对。导入器 ID 排序逐行 LF 摘要 `1fb10770ee04c984d4ab4a3b32edd6b90bb8f102e2e7061a1916d0acb667107e`。其余目录按 Git 跟踪的 test_*.py 所在目录分别发现。第一轮候选 R19E 23/23。加入原包证据的三项离线反例与投影检查后，复跑整个 R19E 为 26/26。表格仅以新结果替换同目录旧计数。
- [旧缺料目录](../r19-e20-c2/other-python-errors.tsv)在两侧隔离副本补测各 35/35。74 个默认跳过项各补测通过 72，含导入器 47、Stage32 的 13、R19C 原包的 8 和固定源码 Go 探针的 4。余下两项要求历史版本 aa8792b 的导入环境或创建目录符号链接的权限。所有补测与干净统计有重叠。
- 四阶段根/对象计数沿用 [D2 全部 14 行](../r19-global-literal-changestate/coverage.csv)。特瑞 228/30、假零 121/7、草薙京 107/9、卢卡尔 196/16、古利查力度 142/8 已解析。仅特瑞对象 187 有本地生成，其余本地生成为零。五角根与对象的依赖闭合、最终链接均零。没有把手工角色或原生对局计入转换成果。

## 复跑

在 D 盘检出独立候选和精确 A2 对照组，确保 Git 对象包含 E20、A2 和 `fd902324d49f0dffdced7578800fca804f4efe2c`。下列 PowerShell 从候选工作树运行。$base 为对照目录，$zips 为按任意顺序提供的五个本机授权 ZIP 绝对路径。设置 .NET、NuGet、Go、临时和补测目录均在 D 盘。用新工作树或空的输出目录，快照探针不能与同一工作树的构建并行。

```powershell
$here = (Get-Location).Path
$tools = "$here/tools/R19E/literal_dispatch"
$env:TEMP = $env:TMP = (New-Item -ItemType Directory -Force build/tmp).FullName
$env:DOTNET_TieredCompilation = $env:COMPlus_TieredCompilation = 0
$env:PYTHONDONTWRITEBYTECODE = $env:PYTHONUTF8 = 1
$env:NEWKOF_TERRY_AUDIT = $env:R19C_TERRY_ZIP = $null
$py = (Get-Command python -CommandType Application | Select-Object -First 1).Source
foreach ($tag in 'db','dc') {
    $tree = if ($tag -eq 'db') { $base } else { $here }
    Push-Location $tree
    $env:PYTHONPATH = "$tree/tools/MugenImporter"
    & $py -B "$tools/snapshots.py" --a2 .
    dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false -p:UseSharedCompilation=false --filter 'FullyQualifiedName~R19ExplicitAnimationRestartTests|FullyQualifiedName~R19E20InheritedAnimationTests|FullyQualifiedName~R19Literal'
    dotnet test tests/BattleCore.Tests -c Release --no-build --logger 'trx;LogFileName=core.trx' --results-directory build/reg
    dotnet build NewKOF.csproj -c Debug -p:NewKofPaletteAcceptance=true -p:NuGetAudit=false -p:UseSharedCompilation=false
    & $py -B "$tools/regression.py" --out "$here/build/results" --capture $tag
    git ls-files '*test_*.py' | ForEach-Object { Split-Path -Parent $_ } | Sort-Object -Unique |
        Where-Object { $_ -notmatch 'MugenImporter' } | ForEach-Object { & $py -B -m unittest discover -s $_ }
    Pop-Location
}
& $py -B "$tools/regression.py" --baseline $base --a2 --out build/results
& $py -B tools/R19E/global_literal_audit.py --archives @zips
```

复跑示例的 regression.py 自带 8 组、4 个工作进程，按相同发现规则覆盖导入器。现场将按模块实跑的全部 ID 及跳过原因按相同的组序汇总后再次用 --a2 比对。独立补测采用 [A2 同机对照方法](../r19-e20-c2/README.md)，参照对应的历史清单补入本地缺件，不向被测工作树补入私有文件。

原生采集需要 $ik 指向固定引擎 Git 仓库，$dll 为 D 盘直接运行库目录。按 [D3 构建条件](../r19-global-literal-dispatch/README.md) 设置 Go、MinGW、SDL2、FFmpeg 与 libxmp，工具链及其传递 DLL 目录加入 PATH，GOMODCACHE、GOCACHE、GOPATH 指向离线 D 盘缓存。固定记录含可执行文件、工具链及直接库指纹，换构建环境后应单独审查差异。始终在新 build 子目录构建，口令、绝对路径、原始日志、授权文件和二进制都不属于提交内容。

```powershell
$env:GOTMPDIR = $env:TEMP
$env:CC = 'gcc'
$env:CXX = 'g++'
& $py -B "$tools/real_duel.py" --repo $ik --libs $dll --archives @zips --out build/replay --check
& $py -B -m unittest discover -s tools/R19E -p test_real_source.py
```

[只读观测扩展](../../tools/R19E/literal_dispatch/observer.py)与[输入计划](../../tools/R19E/literal_dispatch/real_duel.py)在独立引擎树运行。[事件核验](../../tools/R19E/literal_dispatch/real_trace.py)要求物理席、源位置、选择、变量归属和初始化链同时匹配。[依赖核验](../../tools/R19E/literal_dispatch/real_dependencies.py)另查实际编译结果。离线反例能发现改写收据或误记选态，不能替代原生重跑。
