# D8 根角色接触历史与受限 SelfState

精确基线 `audit/r19-global-literal-movereversed` 的 `f310b99a66b64ffe060019dc32ee454cb35b6c6c`。独立候选 `audit/r19-root-reversal-state-runtime`。结论限定于明确启用的原创双根对局。授权包的第 8 项和第 192 项仍拒绝，**新增生成 0、依赖闭合 0、实际链接 0**。

## 运行时边界

- 入口是 Core 内部的 [BattleSimulation.ForRootReversal](../../core/BattleCore/Simulation/BattleSimulation.cs)。调用方显式传入两个根的 [RootBank 和动作绑定](../../core/BattleCore/Combat/RootReversalPlan.cs)。绑定校验三个姿态的自有目标、控制器次序、重复定义和正文环。它还计算校验值检查恢复时的程序兼容性。没有按已知 JSON 摘要选择行为，也没有导入器或正式角色启用此入口。
- [RootAction](../../core/BattleCore/Simulation/RootAction.cs) 只生存一拍。-3 和 -1 在各自入口重新检查代码归属。本席 -2 可在借态中运行。第 8 项的受限表达式是根、色号满足、MoveReversed 非零，按读取时的站、蹲、空中三种姿态查本席状态。姿态来自实际发动的单一姿态命令，停顿中选中不会提前覆盖它。命中停顿防重比较每个列表中从 0 开始的编译索引，先于 ignorehitpause 和条件读取。选中只返回当前列表。受限 -1 可在解冻拍按实际按键改选，只有胜出的状态头初始化。
- 选中即时撤销旧的可攻击动作，Time 归零。停顿中保留原动画和时钟。允许的正文均不能在命中停顿内执行，待初始化时两次正文调用都不执行状态头。非冻结拍先初始化，再做入口 ChangeAnim 和有界同拍跳转。显式同号重启从 0 开始，省略动画沿用旧时钟，单帧无限保持只进到 1。外部 Pause 和 SuperPause 使用不同的战斗暂停字段，都冻结 HitPause、索引和历史。没有接入任意 AIR 播放或改动 C2 的 Helper 时钟。
- 写入只来自实际根近战仲裁和结算。在正文之后，成功 ReversalDef 给反制方写 Hit、给被反制方写 Reversed。普通命中和防御分别写 Hit 和 Guarded。保留写入拍、归一化前有符号值和归一化计数。碰撞写 -1，提交为 1。无新接触时只随非冻结拍增龄。MoveContact 只读 Hit 或 Guarded。状态头默认清计数、保留类型，显式 movehitpersist 可保留。旧攻击实例字段 ReversedStrike 在离开攻击时正常消失。
- [根快照](../../core/BattleCore/State/RootReversalState.cs) 进入 [BattleCheckpoint](../../core/BattleCore/State/BattleCheckpoint.cs) 的独立格式 `1342177280001`，保留旧 StateVersion 30。两席一起存取。Number、CodeOwner 和 Pending 指定当前代码或待初始化目标，Previous、Pose、Time、Ctrl、动画归属与时钟、跳转索引及接触历史随拍保存。格式错配、字段缺失、年龄越界、缺少任一席、程序不符、拿旧状态中途启用均拒绝。还拒绝中立态孤立的有效接触、与实际攻击实例不一致的反转、冻结中异常增龄和错误的跳转索引。仅面向可信本地重放，校验不证明任意外部数据的来源。终局沿用冻结规则，下一回合从新状态出生，接触为 Hit/0。
- 范围只含单人根对根、固定单一姿态动作、受限负状态和头部动画/跳转。相杀、互中、投技、物件、任意动态表达式和借态出口等未证能力不在此入口。借态用实际后续命中的受限转移验证，仅覆盖外来状态头和受击期间的正文，精灵库始终为本席。旧 SourceControllerProgram 与此调度不能混装。

## 验收方法

[原创夹具](../../tests/BattleCore.Tests/R19RootReversalTests.cs) 的首对测试在原 D7 两席都已确认 t14 产生反转事件和 11 拍停顿，在 t15 缺少待初始化状态处失败。候选只切换工厂，使用独立编号 710、810 和动画 712。两席同一断言转绿。其余独立断言覆盖 -1 改选、显式同号和继承的时钟差、持久与清除、同招再发动独立碰撞、KO、换回合及损坏的恢复请求。

第二套原创碰撞框和状态表复用 D7 的**编号**以便逐字段核对。每组输入先跑完整窗口，每一步从 BattleCheckpoint 字节在全新的模拟器重放并比对事件、诊断和下一拍字节。运行结束后才打开 [D7 逐拍表](../r19-global-literal-movereversed/cycles.csv) 与[时钟表](clocks.csv)。7 组各两席合计 480 个模拟步，原生对照每席 122 拍，共 244 拍。比对入口状态、Time、停顿、接触、读取与短路、-3/-2/-1 调用、选中和初始化序列、各节点动画号与 curtime、拍末代码/动画归属、Ctrl 和计数。未模拟 -4、-10 和整张原包控制器表，不比较完整控制器数量、前缀写入数量、渲染或音频。站、蹲解冻后各额外按一次后退，触发原创对局的真实防御，用于比对后续选中 150 的时序。其输入不能证明原包的防御来源。

| 组别 | 已验证节点 |
|---|---|
| stand | t14 两个读取先见 0，之后发生反转。t15 选 150 并截断 -2，-1 仍被调用。t16–25 共用索引 7 防重，第 9 项可读 1。t26 重选一次，初始化 150、151、130、140 时的动画/时钟依次为 200/7、155/0、155/0、135/0，拍末 145/1。 |
| low | t12 反转，t13 和 t24 选 152。t24 经过 153、131、140，拍末 141/1。 |
| jump | 真实起跳与空中攻击，t43 反转，t44 和 t55 选 154。154、50 入口都保留 620/6，拍末 41/1。 |
| p11 | 第 8 项色号短路，第 9 项 t26–28 读 1、2、3。t27 后续命中进入待初始化的对手 251，动画仍为本席 200/9。t28 只运行本席 -2，外来头随后清零，拍末对手动画 251/1。 |
| late | 普通命中与停顿，不得产生 MoveReversed。t25–28 拍末 MoveHit 和 MoveContact 递增至 2–5。 |
| pause、super | 对手在反制后另按键。t16–22 暂停从 7 到 1，HitPause 保持 5。t23 恢复防重，t28 再选、初始化并清零。 |

## 授权包统计

[逐角色矩阵](../r19-global-literal-changestate/coverage.csv) 与[常量位点](../r19-global-literal-changestate/sites.csv) 在基线和候选重编结果完全一致。下表每格为根状态 / 对象状态，按运行路线求和，角色及状态在不同路线间会重复。

| 路线 | 行 | 解析 | 真实生成 | 依赖闭合 | 最终链接 |
|---|---:|---:|---:|---:|---:|
| standard | 5 | 794 / 70 | 0 / 1 | 0 / 0 | 0 / 0 |
| ordered | 5 | 794 / 70 | 0 / 1 | 0 / 0 | 0 / 0 |
| neutral | 4 | 687 / 61 | 0 / 1 | 0 / 0 | 0 / 0 |
| 各路线累计 | 14 | 2275 / 201 | 0 / 3 | 0 / 0 | 0 / 0 |
| 其中卢卡尔每条路线 | 1 | 196 / 16 | 0 / 0 | 0 / 0 | 0 / 0 |

三次对象生成来自同一特瑞既有对象。全部 14 行仍不完整，整包自动链接为 0。D7 三种编译策略拒绝第 8 项的结论保留。150、152、154、5050 仍仅解析。13 处常量 ChangeState 仍未安装，第 8 项动态 SelfState 另计。原创程序没有作为转换器入口或原包闭合证据。

## 第 190 项以前

[八场独立核验](prefix.md) 从开场逐次检查 6,132 个物理拍、23,550 次共享随机推进，单独记录了两个状态 12000 的 Helper、状态 20000 的 Helper、前帧变量、共享随机流、特效计数及目标方向。新增的是[可复跑的依赖校验](../../tools/R19E/literal_dispatch/reversal_prefix.py)，收据见 [prefix.json](prefix.json)。核心已有 SourceRandomFrame 的推进算法。逐消费者调度仍缺，不能只给第 33 项单独播种。第 52 项即使拒绝也取随机数，第 53 项有条件取数。第 192 项的截断还会跳过第 200 项，影响下一拍。第 172 项需要本席持有目标，在受击窗口中观察到的是反方向。

**下一项最小运行时缺口**是从开场按真实顺序建立两个命令 Helper，恢复各自的计时和根命令缓冲，按实例次序提交父变量。以 t18、28、29、39 作为双席反例。早生实例在 t18 写父 v12=30，后生实例当拍就见到。t39 根 -1 先按 v12 进入 1100，随后才有 Helper 清零。还需处理恢复后 AI Helper 退出、逐席特效寿命、真实目标关系和全部随机读取。现阶段不能略过未执行的前缀去连接 5050。

## 同机验收

- 固定 Ikemen-GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，沿用 D7 采集合同。D8 重建的 D7 探针 SHA-256 为 `6c0fd70cc75e3d20b36f265b8db992620f01bd935eafcbda3b0c11071b776689`。与本机 D7 存档的 81 个差异字节仅在 Go build ID 和 PE 校验和。首次 low1 在主机满载时超过 600 秒，空轨迹废弃。重验引擎、DLL 和暂存输入后复用成功的前四局，原参数补齐其余 16 局并严格重验 20 局。三份 D7 文本与基线 Git 字节全等。另用[时钟提取脚本](../../tools/R19E/literal_dispatch/reversal_clocks.py) 对比两席，122 行表的 SHA-256 为 `f46f7f3b86999ce777e277d3dbd5d868b794ae91f42401124ffb75bc44594db7`。
- D6 用原收据固定探针 `69e6ab6119d9aa0694d970e66009b2a6008f278f89e18724f296ecac5070a564`，核对 59 个引擎文件和 8 个 DLL。六局 486 拍，138 次共同碰撞、11 色另两次，138 项间距通过。三份 D6 文本与 Git 字节一致。覆盖 t549 拒绝、t551 接受、恢复指令和重复受击。两树开启授权 AIR 的 D6 测试均为 11/11。
- 两树分别通过 E20 64 行与 A2 111 行快照门禁。聚焦测试基线 116/116，候选 141/141，保留三种动画语义、D4 原创入口和 D6/D7。两树 Godot 项目 Debug 构建成功，只有既有 `BattleSimulation.SourceObjects.cs:152` CS8602 警告。未作画面验收。
- .NET SDK 10.0.403、net8.0、Release，完整 Core 两侧均设 `DOTNET_PROCESSOR_COUNT=2`，基线结束后才启动候选。基线 6097/6197，候选 6122/6222。所有旧测试 ID 与结果逐项相同，新增 25 项全部通过。两侧各有 100 个历史失败，含 42 项缺文件、23 项缺目录、35 项缺配置。归一化消息和项目栈摘要全部与 [A2 逐项清单](../r19-e20-c2/core-failures.tsv) 一致。按该清单另在独立副本补件，两侧各 183/183，涵盖全部失败名。原工作树的全量结果保留不变。
- Python 3.11.9 导入器按模块错峰跑完两树的 159 个模块，每侧 704 项中 657 通过、47 跳过、0 失败。测试 ID 摘要为 `1fb10770ee04c984d4ab4a3b32edd6b90bb8f102e2e7061a1916d0acb667107e`。逐项比较结果和跳过理由。
- 其余 23 个目录发现 234 → 239，实际运行 213 → 218，184 → 189 通过。R19E 从 30/30 到 35/35。各有 27 项跳过、2 项 Stage31 缺 duel.args.txt 报错、6 个类缺 Terry ZIP 导致 21 项未启动。[首次阻塞逐项清单](../r19-e20-c2/other-python-errors.tsv) 与[两套 Python 跳过原因](../r19-e20-c2/python-skips.tsv) 未变。独立补件各 35/35。合计 74 项默认跳过中另行补过 72 项，仍受限于 aa8792b 专用历史导入器及本机目录符号链接权限。补件结果不替代干净运行。

## 复跑

在 D 盘隔离目录中准备两个独立工作树 `base`、`src`，前者固定 D7，后者为本候选。沿用 [D7 环境与工具链](../r19-global-literal-movereversed/README.md#复跑)，路径前缀全部换为 `D:\KOF-D8`。SDK、Git、Go、MinGW、Python、五包、引擎和 DLL 都从本地提供。每次切换工作树重设 PYTHONPATH。只向私有 build 目录输出大文件。两树不要同时执行全量。红测在干净的基线测试目录临时加入同一对断言，结束后自动移除，再做正常构建。

```powershell
$r = 'D:\KOF-D8'
$base = "$r\base"
$env:DOTNET_PROCESSOR_COUNT = '2'
$tool = 'tools/R19E/literal_dispatch'
$zips = @((Get-ChildItem "$r\archives\*.zip").FullName)
python -B "$tool/reversal_red.py" --baseline $base
python -B "$tool/reversal_observer.py" --repo "$r\ikemen" --libs "$r\dll" --archives @zips --out build/d8native --check
python -B "$tool/reversal_clocks.py" --native build/d8native --check
python -B tools/R19E/global_literal_audit.py --archives @zips
python -B -m unittest discover -s tools/R19E
```

D6 沿用[六局和间距门禁](../r19-global-literal-hit-context/README.md#复跑)。旧收据还固定了可执行文件的 SHA-256。重新构建时 Go build ID 的变化会造成严格校验失败。本次在私有目录核对原探针与 fingerprint.json、对应 DLL 和固定 Git 运行文件，再用原 `real_duel.stage`、`real_duel.run` 和 `hit_observer.publish(..., True)`。没有用新的二进制哈希替换原收据。两侧分别在对应工作树执行下列命令，基线聚焦过滤省略最后一项。快照命令结束后再启动常规测试构建。

```powershell
$env:PYTHONPATH = "$pwd/tools/MugenImporter"
$env:R19_D6_ARCHIVES = $null
python -B "$tool/snapshots.py" --a2 .
$filter = 'FullyQualifiedName~R19ExplicitAnimationRestartTests|FullyQualifiedName~R19E20InheritedAnimationTests|FullyQualifiedName~R19Literal|FullyQualifiedName~R19HitContext|FullyQualifiedName~R19MoveReversed|FullyQualifiedName~R19RootReversalTests'
dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false -p:UseSharedCompilation=false --filter $filter --logger 'trx;LogFileName=focus.trx' --results-directory build/reg
$env:R19_D6_ARCHIVES = "$r\archives"
dotnet test tests/BattleCore.Tests -c Release --no-build --filter 'FullyQualifiedName~R19HitContextTests'
$env:R19_D6_ARCHIVES = $null
dotnet test tests/BattleCore.Tests -c Release --no-build --logger 'trx;LogFileName=core.trx' --results-directory build/reg
dotnet build NewKOF.csproj -c Debug -p:NewKofPaletteAcceptance=true -p:NuGetAudit=false -p:UseSharedCompilation=false
```

按 [D5 双侧 Python 回归](../r19-global-literal-real-source/README.md#复跑) 分别汇总 db、dc 八组 ID、结果和跳过理由。在候选执行 `python -B "$tool/regression.py" --baseline $base --d8 --out build/results`，逐名比较两侧 Core、导入器及旧快照。
