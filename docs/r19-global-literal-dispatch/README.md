# D3　State -2 常量 ChangeState 调度核查

**五包 13 个位点继续拒绝，新增自动闭合 0，新增链接 0。** 原创夹具验证了调度顺序。只在独立 Core 候选中运行通过原生验证的普通帧切片。没有把原包登记、负态选中、目标初始化或手工角色计为自动链接。

- 父提交为 [D2](../r19-global-literal-changestate/README.md) `bb87ed2c6a974f0920fd726ed20308cc6b4496cd`。分支 `audit/r19-global-literal-dispatch`，无后续开发合并。
- 任务给出的原生审计编号少一位。按题名及本地、远端 `audit/r19-five-root-scheduling` 核对为 [fd902324d49f0dffdced7578800fca804f4efe2c](https://github.com/zziyoo/KOFWingPH/tree/fd902324d49f0dffdced7578800fca804f4efe2c/docs/r19-root-scheduling)。原审计校验器通过 135 局、45,240 帧。在原审计中，五个原包各自的 -2 没有实际选态。其 F-order 能证明 -1 可替换 -2 的待初始化目标，不能单独证明两条 -2 同时为真时的顺序。
- 固定 [Ikemen-GO 5dac5caf](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12434-L12533)，包含该提交公共 ZSS。单人、初局、MUGEN 1.0、自有活体玩家根、keyctrl 有效，种子 191702。沿用该审计的对手、空场、无精灵 AIR、观测点和原生输入注入。仅扩展观测席位，不写角色生命、状态、变量、接触、时钟或冻结标记。禁声、隐藏窗口、禁手柄，缺可选手柄映射库不影响按键注入。

## 原生结果

[原创 CNS](../../tools/R19E/literal_dispatch/root.cns) 与 [CMD](../../tools/R19E/literal_dispatch/root.cmd) 由[复跑工具](../../tools/R19E/literal_dispatch/native.py)生成九个变体，逐一交换 P1/P2。18 局各取 t8 至 t18，合计 [198 行](frames.csv)。t0 是首个 RoundState=2。t8 按 x 进入 410，t9 起检查。普通间距 110，命中对照 32。每个变体两个席位除席号外逐列相同。path 以竖线分隔，调用记为“块号(当前状态/Time/Ctrl/等待初始化)”，S 为选态，I 为初始化。ST 和 CMD 后的数字是文件行号。未访问行没有事件。变量空栏表示尚未写入，0 表示已写零。-10 是公共 +1。

|场景|原生动作与观测|
|---|---|
|first|t9 的两条条件完全相同。-2 前写 v20=41，第一条选 17。未访问第二条及 -2 尾写。-1 看到 17/0/1/1，写 v21=42、v22=1。随后 I17，正文在 Time=0 写 v23=42，帧末 Time=1。旧 410 的 v27 未写。|
|reverse、fallback|交换两条目的地后先选 18。仅把第一条所需值改为 40 时，第一条判假、第二条判真，同样进入 18，v24=42。证明优先级取决于源顺序，第二条可达。|
|miss|两条均需 40 时，-2 尾写 v20=99，410 正文 v27=1，帧末 Time=2。|
|override|先 S17，-1 读 v20 并写 v21=42 后 S19。-1 的尾写也被截断。只有 I19，正文 v25=42，未出现 I17 或 v23。每次截断只作用于正在执行的列表。|
|hp|真实 HitDef 令攻击方 t9–14 HitPause 由 6 降至 1，410 的 Time 停在 1。-3 只有忽略停顿的计数推进。-2 的前写可执行，两条普通跳转均被拦截。t15 重新判定并选中、初始化 17。|
|hp-ignore|两条跳转均显式忽略 HitPause。t9 S17 后保持待初始化和 Time=0。t10–14 有同索引 repeat 抑制。目标块被调用也没有完成初始化。t15 -2 尾写 v20=99，-1 再读得 v21=100，随后 I17、v23=100。不能把选态时的变量快照直接交给目标。|
|pause、super|对方在 t8 分别触发 7 帧 Pause、SuperPause，可动余量为零。各自余量在相应列从 7 降至 1。t9–15 只有 -4 与 +1，-3/-2/-1、两个计数和 410 时间均不动，显式 ignorehitpause 也无效。t16 才完成跳转。未推广到带 movetime 的暂停。|

## 候选范围

[lower.py](../../tools/R19E/literal_dispatch/lower.py) 默认只给出 D2 登记及原有链接结果。显式 `--experimental-literal-dispatch` 才从 E20 的真实源 IR 生成五种普通场景的指令。校验固定引擎、版本、单人域、唯一根定义、目标引用、控制器条件及源文件组合指纹。指纹是 LF 规范化 CNS、单字节零、CMD 顺序连接的 SHA-256。保留全部 -2 控制器及可达 -1 顺序。发招命令先要求 StateNo=0，观察窗口内不可达。410 的 HitDef 仅 Time=0 生效，窗口从它执行后的下一帧开始。目标均为显式 S/I/N、anim=0，正文只有 Time=0 的整数写。任何新源须另证。

[Core 独立入口](../../core/BattleCore/Combat/SourceRootLiteralDispatch.cs) 仅为 internal，要求显式开关和宿主条件。只负责 -3 后至最终正文及 Time 推进的状态号、控制权和整数变量切片。先校验所有已编译目标，复制当席变量，再按源序短路，分开返回 -2 选择、-1 选择和最终初始化号。没有安装到 BattleSimulation 或角色加载器。未实现对战、碰撞、AIR、暂停恢复、死亡、借态、队伍、跨版本或一般表达式。动态值、重号、缺态、目标正文未知、非普通帧均不放行。没有改 Helper 动画时钟、快照格式、正式资源或可见角色。

[红绿测试](../../tests/BattleCore.Tests/R19LiteralDispatchTests.cs) 在同一份原创输入上调用 D2 的真实编译与登记。关闭候选时登记 [17,18]、原有链接为空，要求两条可执行选择的断言实际得到 [] 并失败。显式启用后同一断言通过。进一步对普通五种情景的每席 t9–18 连续运行，逐帧比较 100 个原生样本的起止状态、时间、两层选择、初始化、正文和全部 v2x 观测槽。每步也从序列化还原的切片重放。该局部重放与下方的 BattleCheckpoint 向后兼容核查分开统计。

## 原包结果

[13 行对照](sites.csv) 用角色、块序号、源行、目标、triggerall 数、触发组数和 ignorehitpause 回连原生 order.csv。passed 与 selected 是既有原包实测次数，均为零。无原包位点符合本候选的完整前提。

|角色|位点 → 目标|继续阻塞的前提|解析 根/对象|本地生成 根/对象|依赖闭合 根/对象|最终链接 根/对象|
|---|---|---|---:|---:|---:|---:|
|特瑞|13→190、14→5903、180→50、183→50|前两处依赖轮换队与开局，后两处依赖近敌身份与动画时点。目标未闭合|228/30|0/1|0/0|0/0|
|假零|1→190、2→190|同号双定义|121/7|0/0|0/0|0/0|
|草薙京|24→6010、29→190|死亡分支与轮换队，目标未闭合|107/9|0/0|0/0|0/0|
|卢卡尔|192→5050|色号、受击状态与计数、IH=1，目标未闭合|196/16|0/0|0/0|0/0|
|古利查力度|2→120、3→130、4→121、5→131|四处缺源目标|142/8|0/0|0/0|0/0|

授权原包按指纹重跑 standard 5/5、ordered 5/5、neutral 4/4。草薙京缺源 0，按 D 口径排除其 neutral。全部结果与 [D2 四阶段表](../r19-global-literal-changestate/coverage.csv) 及 [D 矩阵](../r19-batch-blocker-matrix/matrix.csv) 一致。特瑞 187 仍仅对象本地生成。首个失败依赖未变。

## 回归与复跑

- Windows x64、Python 3.11.9、.NET SDK 10.0.403，Release net8.0。D 的 Core 共 6101 项，6001 通过、100 失败。候选共 6106 项，6006 通过、100 失败。五项新增均通过。按测试名及结果比较，旧项差异为零。工作树路径和行号规范化后，失败消息、项目栈无变化。100 个历史失败涉及文件、目录或生成配置缺失，名称排序后每行 LF 的 SHA-256 为 `7108ef5accdf4c7b32028e96b98a196cc3536262ec94abc2c27bc528ab9b5a3a`。
- E20 原提交和候选分别复用 E20 的真实生成夹具和 BattleSimulation。每席连续 32 步，每步从 BattleCheckpoint 恢复再执行并比字节。64 个帧末检查点 SHA-256 按席号和时间排列，大写十六进制加 LF，合并后的 SHA-256 均为 `05316d8ff6bc6c4aaf80a4b78443ddd7beb62f35defa82b385b0db111e5673dc`。原检查点与模拟器没有注入候选调度。
- D 与候选的 MugenImporter 在相同默认环境按模块分 8 组、各 4 个工作进程。发现的 697 个 ID、通过 650、跳过 47、失败 0、跳过原因逐项相同。ID 排序后每行 LF 的 SHA-256 为 `a77cfc9549ff9401806f81dd7e9268359627f9ee60dc86124efceee88df8922e`。
- 另将 NEWKOF_TERRY_AUDIT 指向本机授权资源目录，仅重跑这 47 项。两侧均通过 43 项，test_action_assets 的 4 项因工作树缺 mode2 manifest 报相同的 5 条错误，含子用例。按 [D2 补件方法](../r19-global-literal-changestate/README.md) 在 D 盘临时目录使用匹配的本地清单、图集、声音和导入缓存、核对指纹后的适配输入，双方各 4/4 通过。此复核不改写默认跳过数。R19E 工具测试 23/23，R19F 工具测试 16 通过、1 因目录符号链接权限跳过。
- 两轮固定引擎各完成 18 局，规范化记录一致。第二轮首局在 120 秒进程上限超时，改为 300 秒后用同一构建重跑全批。原生工具实际使用 Python 3.14、Go 1.27.4、MinGW GCC，具体引擎、源码插桩与第二轮直接依赖见 [构建指纹](engine.json)。编译环境与 fd902324 的旧探针构建不同。原始轨迹、可执行文件、DLL、TRX、工作树路径及私有输入都只保留本地。

### 本地命令

在 D 盘独立 Git 工作树运行。需 D、D2、E20、fd902324 的 Git 对象，固定引擎的 Git 源码、Go 离线模块缓存、C 工具链、SDL2、FFmpeg 与 libxmp 开发库及运行 DLL。不要将授权包放进待提交目录。下方 `$ik` 是本地引擎仓库，`$dll` 是本地运行依赖目录，`$zips` 是任意顺序的五个授权路径。先按本机安装设置 PATH、CC、CXX 和 D 盘的 GOCACHE、GOMODCACHE、GOPATH。原审计复验可在独立目录运行该提交的 `tools/R19E/root_schedule/verify.py`。

```powershell
$here = (Get-Location).Path
$tools = Join-Path $here 'tools/R19E/literal_dispatch'
$env:TEMP = Join-Path $here 'build/tmp'
New-Item -ItemType Directory -Force $env:TEMP | Out-Null
$env:TMP = $env:TEMP
$env:GOTMPDIR = $env:TEMP
$env:PYTHONUTF8 = '1'
$env:PYTHONDONTWRITEBYTECODE = '1'
$env:DOTNET_TieredCompilation = '0'
$env:COMPlus_TieredCompilation = '0'
git worktree add --detach build/d-base 1af553149b795fe8d79080466111e32afc8b1ba4
git worktree add --detach build/old-e20 4e3d684e58e17c00830f6599ea54c7892ab9f1e8
python -B "$tools/native.py" --repo $ik --libs $dll --out build/native-new
python -B tools/R19E/global_literal_audit.py --archives @zips
python -B -m unittest discover -s tools/R19E
python -B -m unittest discover -s tools/R19F
python -B "$tools/lower.py"
python -B "$tools/lower.py" --experimental-literal-dispatch
```

红测应只运行指定断言。后续正常运行前清除红测环境开关。快照脚本临时创建一个独立测试文件，结束时移除，不与同一工作树的其他构建并行。回归比较脚本在两套测试结束后运行。使用全新的 build/compare 目录保存本地日志。

```powershell
$env:R19_DISPATCH_RED = '1'
dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false --filter FullyQualifiedName~SimultaneousSourceHasTwoExecutableChoices
Remove-Item Env:R19_DISPATCH_RED
python -B "$tools/snapshots.py" build/old-e20
python -B "$tools/snapshots.py" .
foreach ($tag in 'db','dc') {
    $tree = if ($tag -eq 'db') { Join-Path $here 'build/d-base' } else { $here }
    Push-Location $tree
    $env:PYTHONPATH = Join-Path $tree 'tools/MugenImporter'
    python -B "$tools/regression.py" --out "$here/build/compare" --capture $tag
    dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false --logger "trx;LogFileName=core.trx" --results-directory build/reg
    Pop-Location
}
python -B "$tools/regression.py" --baseline build/d-base --out build/compare
```
