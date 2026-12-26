# 卢卡尔第 192 项的受击上下文

从 [D5 固定提交](https://github.com/zziyoo/KOFWingPH/commit/ef7bc9d43f2cd55dbcfca9f2a116eb3ca2c652f2) 建立独立候选 `audit/r19-global-literal-hit-context`。**原包新增生成 0、依赖闭合 0、实际链接 0。13 个常量位点仍未安装。**

这次在 BattleSimulation 中复现了第 20 击拒绝、第 21 击接受的接收方时序。固定 Ikemen 的两名原包角色完成了整场输入路径。Core 从进攻动作的首拍开始，在固定间距下用独立的攻击载体产生碰撞。接收方的原生状态、变量和动画只在内部审计模式中推进。没有改变公开加载器、注册表、默认对局、Helper 时钟、正式包或角色可见性。

## 第 20 与第 21 击

|基本组|本拍读到的受击上下文|写入和控制流|帧末|
|---|---|---|---|
|t548 → t549|前拍结束再次挂起本席 5000。第 20 击，Time 0、Ctrl 0、生命 801，待扣 4，震动 1，HitPause 0，动作 5002 第 2 元素，时钟 1|190 把 v8 从 199 加到 203。191 不清零。击数等于 20，未超过 20。192 判假，原生 -2 走到 249，-1 没有改选，只初始化 5000|生命 797，5000/1/0，动作 5002 时钟 1|
|t550 → t551|前拍命中时实际受击框属于 5002 第 1 元素，时钟 0。下一拍为 5000 待初始化，第 21 击，生命 797，待扣 4，震动 1，HitPause 0，动作 5002 第 2 元素，时钟 1|190 把 203 加到 207。第一组需 334，第二组需 200 且超过 20 击。192 命中第二组，跳过 -2 剩下 57 项。-1 看到待初始化的 5050/0/0。只初始化 5050，头仍为 5002 时钟 1。正文第 2 项切到 5050 时钟 0|生命 793，5050/1/0，动作 5050 第 1 元素，时钟 1|
|t552 → t553、t554 → t555|5050 本身阻止重选。两次后续碰撞各挂起未初始化的 5020。受击参数记录的纵速 −6 没有覆盖根的当前速度|第 22、23 击进入 5050，v8 依次 211、215。头继承原有 5050，正文显式切同号动作，时钟仍从 0 开始|第 23 击后生命 785，时钟 1|

- **11 色**用相同输入，第 21 击伤害仍为 4。190 不累加，v8 为零，192 不选态。t562 原生三组都建立第 24 个 HitDef，只有 11 色接触，两席各一次。它晚于共同窗口，单独记在表内。
- **恢复组**在 t551 仅多按一次 x+a。5050 的头和正文第 2 项先执行，第 5 项再转 5200，当拍初始化并继承 5050，两个正文各加一次纵速。-1 未改选。t552 没有新伤害，仍凭第 21 击及 207 累积量再次选中 5050。此拍碰撞时已经同号重启，时钟 0，基本组则为 1。
- **震动与停顿**在这条路径上，进攻方与受击方的 pausetime 为 0、1。受击方 hitshaketime 为 1，HitPause 为 0。全局控制器可执行。未从 ignorehitpause=1 推断实际冻结时其余控制器都可执行。真实 HitPause、Pause、SuperPause、死亡等不进入试验，早先原生 t465–489 的 SuperPause 没有在 Core 重演。

## 证据与适用边界

1. [只读原生探针](../../tools/R19E/literal_dispatch/hit_observer.py)基于 Ikemen-GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，复用 [D5 输入和 ZIP 核验](../r19-global-literal-real-source/README.md)。在实际 HitDef 激活、碰撞、挂起、全局判定、状态头、正文、ChangeAnim、扣血前后读取标量。两席独立运行，6 局核对 3444 拍输入和 486 拍细节。每个场景两席逐列相等才折叠为 [243 个时钟观测](native.clocks.csv)和 [70 个接触观测](native.csv)。14 次选择都落在同一物理位点。表中 `clock` 串按动作号、元素、curtime、元素已走时长、AnimTime 排列，draw index 从零起。Y 和纵速保留百分之一单位。
2. [私有输入核验](../../tools/R19E/literal_dispatch/hit_source.py)检查授权包、DEF、成员、源表达式、入口、命令、HitDef 和 AIR。两份 ZIP 的几何数据只经本地管道交给测试。假零根 2000 前 23 个 HitDef 的触发窗来自原包 AIR。实测 v5 恒为 0，v6 从 0 到 22，缩放量依次 22、11、5、2，之后为 1。乘 1000 除 145 向上取整，再按防御倍率 2 四舍五入，得到 76、38、18、7，之后为 4。Core 按已证的连中顺序为攻击载体设置各组伤害，另查实际命中组、Combo、事件、扣款和空挥。没有导入对手完整变量程序。
3. [接收方入口](../../core/BattleCore/Simulation/HitContextProbe.cs)仅程序集内部可用。用一次 LP 启动独立载体，调用既有 HitDetection 和 ApplyCombatSettlement。真实结算写入连击、伤害和震动，检查点保留当时的生命。下一拍进入全局阶段时先观察命中，再扣除前拍伤害，随后才可能再次碰撞。接触事件保留在碰撞拍。默认对局仍采用立即扣血与受击停顿。测试未提供私有目录时只用公开的几何对照，不证明授权框。
4. [接收方判定](../../core/BattleCore/Combat/HitDecision.cs)以本次已观测的活体、单人、未防御、无冻结、对手仍在攻击为前提，投影 190–192、-1 入口和受击正文。-1 的 57 个 ChangeState 有 269 个编号触发组，Ctrl 和局部状态域可单独排除 265 组。第 12、13、17、18 项的第 11 组还需 v51 为零。原生入口无该键，值为零，条件实际短路，没有执行读取。Core 只验证此受限入口，完整列表、访问数与短路由原生事件证明。恢复只接收实测单拍组合。未生成通用 CMD 或负状态解释器。
5. [检查点](../../core/BattleCore/State/SourceHitContext.cs)只为该域增加格式偏移。检查席位、色板、输入、时钟、Ctrl、待初始化标记、本席伤害、震动、连击、v8 和历史接触。历史位图从真实结算生成。窗口表用于拒绝不一致快照，不能自行产生接触。恢复仍要求相同阵容和规则。宿主的通用逻辑状态维持 Hitstun，独立记录受击来源、空中状态和落速。没有向角色包写入 5000、5020 或 5050 可玩动作。
6. **空间限制**为左右镜像的固定中心距 60 和空挥 440。原生横向推进和推挤没有搬入 Core。另对 138 个接触用实际碰撞元素和纵向位置检验，在 26 至 60 的整个水平间距区间都存在严格相交的框对，440 均分离。区间覆盖接触时接收方与帧末攻击方的锚点读数。原生两席的绝对坐标没有作为运行时输入。未做图像或像素验收。

## 门禁和剩余依赖

[测试](../../tests/BattleCore.Tests/R19HitContextTests.cs)从独立对局起点推进至 t555，逐拍序列化原状态，换新模拟器恢复，用同一输入比对结算、事件、判定和下一检查点。每组 94 拍，共 564 次恢复。t494–555 共 372 拍和原生逐项核对，包含 138 个真实接触。t494 的站立 Time 和 -1 站立 Time 因起点不同未比较。原作开场、空挥攒气和输入进入 2000 的证明来自固定引擎。

红测提交 `38b0b39` 先用独立框，`fb29278` 加入私有攻击框。两轮均已实际命中 20、21 次，恢复后预期生命 801、797，旧 Core 实得 797、793。接入提交 `5efd0e2` 后转绿，`9206c45` 进一步拒绝移位接触、错误站位和缺少组合键边沿的检查点。未经授权输入验证的普通回归与私有框运行分开计数。

|同机门禁|D5|候选|结果|
|---|---|---|---|
|Core 全量|6080/6180|6091/6191|新增 11 项全过，旧项同名同结果。100 项既有失败的消息和项目栈归一化后与 [A2 清单](../r19-e20-c2/core-failures.tsv)逐项一致|
|补齐本机缺件的独立副本|183/183|183/183|覆盖全部 100 个失败名。已有文件保持逐字节相同|
|Core 定向|99/99|110/110|A+C2 88、D3 5、D4 6、D6 11。D4 五个原创夹具 110 个原生投影、190 次恢复。另用授权目录重跑 D6 11/11|
|旧检查点|64+111|64+111|逐行相同，111 帧还与 A2 存档逐行一致。显式换号、缺省继承、显式同号重启均保留|
|Godot .NET Debug|0 错误|0 错误|同一条 CS8602，BattleSimulation.SourceObjects.cs 第 152 行|
|导入器 Python|657 通过、47 跳过|657 通过、47 跳过|159 个模块，704 个实跑 ID 和跳过理由一致|
|其他 23 个 Python 目录|发现 230、实跑 209、通过 180|发现 234、实跑 213、通过 184|R19E 从 26/26 到 30/30。两侧各有 2 个 Stage31 参数文件错误、27 跳过，另 6 个类缺 ZIP 导致 21 项未启动|

- Python 双侧各补测缺件目录 35/35。74 个默认跳过项中各补过 72 项，另两项仍受历史 aa8792b 专属环境和目录符号链接权限限制。补测与全量统计有重叠。
- 中间版本的全量测试与其他任务并行时 D3、D4 夹具生成超时。停止该轮，未更改超时或忽略失败。上表采用加固后的独立完整运行。Core 和 C# 测试固定在 `9206c45`，`5e52ce1` 仅加强 Python 和证据检查。导入器两侧按模块交错执行。新增 4 项离线检验后重跑了整个 R19E 目录，表中用这 30 项替换最初的 26 项。导入器 ID 排序摘要为 `1fb10770ee04c984d4ab4a3b32edd6b90bb8f102e2e7061a1916d0acb667107e`，跳过项及理由排序摘要为 `b6435f403d2dddaa2bb8da88a572d429517575e9475e1977ba9e3fe124d4ab6b`。
- 两个旧检查点序列的 SHA-256 分别为 `05316d8ff6bc6c4aaf80a4b78443ddd7beb62f35defa82b385b0db111e5673dc`、`93511bff5ea520fa94d9bb1075bab97c65b6c196baebaee1b9104ce0891887dd`。
- **D5 原探针严格收据检查有一处差异**。D6 目录两次独立重建 D5 原版均为 `83a3337488e5a460e05f7c0b69f4e7fc00869f3c62b78c880b8bca1b4aca918c`，原存档为 `7541ba0ff6cc34a63494e02b0a48a53026b5351c28b0c3beeb06b1e98cfcb95f`。因此 D5 原命令的 `--check` 返回失败。保留了原门禁。只读比对两份 15,630,848 字节的文件，共 82 个不同字节，全部位于 Go build ID 与 PE 校验和字段。没有修改二进制，也没有用排除这两个字段的摘要替代原校验。逐字段核对只差 binary，源码观测点、Go 版本、直接 DLL、回退代码、依赖记录均相同。六局的 D5 投影与存档逐字节相同，SHA-256 为 `b82d0655c21699d90e1e8965358c2c3cd0c8b702c500fc4728c6a2f18ee40177`。
- **D5 原二进制的严格对照通过**。在 D6 新目录中使用本机留存、完整 SHA 为上行 `7541ba0f…` 的原始探针和原 fingerprint。先逐项比对重建目录内的直接 DLL 及除 binary 外全部构建记录，再用 D5 的 `stage`、`run` 重采六局，调用原 `real_trace.report` 且开启 compare。两份输出逐字节复现存档，收据 SHA-256 为 `e616814bdec05cd9d28428080a4f70e8e19f4d6a196cfe120301961918803758`。此对照需要本机留存的原二进制，未将其提交。
- D6 追加观测点的探针从两个空目录构建并各运行六局，均为 `69e6ab6119d9aa0694d970e66009b2a6008f278f89e18724f296ecac5070a564`。两表和[新收据](native.json)逐字节相同，D6 的 `--check` 通过。只统计一轮。

五包的 [14 行矩阵](../r19-global-literal-changestate/coverage.csv) 逐行未变。标准 5 行 3109 个缺口、ordered 5 行 4493 个、neutral 4 行 2728 个。草薙京仍无唯一源 0。三种模式下卢卡尔根/对象解析数 196/16，生成、依赖闭合、实际链接均为 0。5000、5020、5050、5100、5200、5210 逐态仍为 **1 / 0 / 0 / 0**。5050 的源报告仍先阻塞在第 1825 行继承时钟。此次条件投影没有改变编译结果。

**下一条真实缺口**在到达 190 之前。必须证明真实 -3 与 -2 前缀中第 8 项动态 SelfState 的 MoveReversed 来源、存续和清除时序，包括前帧反转、跨席及检查点恢复。当前只证明该条件在采样窗口判假，没有消除动态依赖。无法证明时应在它之前拒绝整条路由。还需闭合 v51 等前缀写入、原包指令与完整 -1、受击分支和落地后继，才能讨论实际链接。未将 D4 五份原创夹具、原生选择次数、接触次数或审计状态计为新增自动闭合。

## 复跑

用同一台 Windows 机器的独立 D 盘工作树。D6 工作目录、运行副本、Go 工具链与模块、Python、NuGet、.NET CLI 数据、临时目录、Godot 构建与缓存及本地日志均在 `D:\KOF-D6` 下。固定引擎仓库、Go、MinGW、Python 3.11.9、8 个直接运行库和五个授权 ZIP 只在本地准备。SDK 为 10.0.403，目标 net8.0。以下命令从候选根执行。输出目录应为空，私有管道不可重定向到公开日志。不要把本地 build 目录加入提交。

```powershell
$r = 'D:\KOF-D6'
$base = "$r\base"  # detached ef7bc9d43f2cd55dbcfca9f2a116eb3ca2c652f2
$env:TEMP = $env:TMP = $env:TMPDIR = $env:GOTMPDIR = "$r\tmp"
$env:DOTNET_CLI_HOME = "$r\dotnet"
$env:NUGET_PACKAGES = "$r\nuget"
$env:NUGET_HTTP_CACHE_PATH = "$r\nuget-http"
$env:NUGET_SCRATCH = "$r\nuget-scratch"
$env:NUGET_PLUGINS_CACHE_PATH = "$r\nuget-plugins"
$env:DOTNET_CLI_USE_MSBUILD_SERVER = $env:DOTNET_TieredCompilation = $env:COMPlus_TieredCompilation = '0'
$env:MSBUILDDISABLENODEREUSE = '1'
$env:APPDATA = "$r\profile\Roaming"
$env:LOCALAPPDATA = "$r\profile\Local"
$env:XDG_CACHE_HOME = "$r\cache"
$env:GODOT_USER_HOME = "$r\godot"
$env:PYTHONNOUSERSITE = $env:PYTHONDONTWRITEBYTECODE = $env:PYTHONUTF8 = '1'
$env:PYTHONPYCACHEPREFIX = "$r\pycache"
$env:PIP_CACHE_DIR = "$r\pip"
$env:PYTHONPATH = "$pwd\tools\MugenImporter"
$env:GOROOT = "$r\go"
$env:GOCACHE = "$r\go-cache"
$env:GOPATH = "$r\gopath"
$env:GOMODCACHE = "$r\gomod"
$env:GOENV = $env:GOPROXY = $env:GOSUMDB = 'off'
$env:CC = 'gcc'
$env:CXX = 'g++'
$env:PATH = "$r\python;$r\go\bin;$r\mingw64\bin;$env:PATH"
$tools = "$pwd\tools\R19E\literal_dispatch"
$zips = @((Get-ChildItem "$r\archives\*.zip").FullName)
python -B "$tools\hit_observer.py" --repo "$r\ikemen" --libs "$r\dll" --archives @zips --out build/observed --check
python -B "$tools\hit_source.py" --archives "$r\archives" --check-spacing build/observed
$env:R19_D6_ARCHIVES = "$r\archives"
dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false --filter 'FullyQualifiedName~R19HitContextTests'
$env:R19_D6_ARCHIVES = $null
python -B tools/R19E/global_literal_audit.py --archives @zips
python -B -m unittest discover -s tools/R19E
```

完整历史对照沿用 [D5 的双侧命令](../r19-global-literal-real-source/README.md#复跑)，替换基线为上面的精确 D5，保留 `snapshots.py --a2 .`，定向过滤器追加 `|FullyQualifiedName~R19HitContext`。全量使用相同的 Release 配置、Python 导入路径和空的授权测试变量。原生构建、快照临时探针、Core 全量和补测建议错峰执行。同目录不要并行构建。导入器按两侧实际测试 ID、跳过理由和失败详情比对。现场分模块采集后按同样 8 组汇总。汇总时使用新增的 D6 基线校验。

```powershell
python -B "$tools\regression.py" --baseline $base --d6 --out build/results
```
