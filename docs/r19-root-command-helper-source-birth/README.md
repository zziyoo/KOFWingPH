# D10　卢卡尔命令 Helper 的动态创建

独立分支 `audit/r19-root-command-helper-source-birth`。父提交是 [D9](../r19-root-command-helper-runtime/README.md) `bbbf99c7ed5ed12c4f9386678c8accdd21a1a580`，再上游为 [D8](../r19-root-reversal-state-runtime/prefix.md) `8253e9df3b61dbcacfc7bb99f0315866e704de8b`。接续前核实本地工作树干净、两条远端引用均与交接相符，记录 D8 远端值并核对祖先关系。沿用原隔离工作树。

**结论**　第一回合、12 色、人控单人对固定异名敌手的受限切片能从开场计算两个 12000 的实际创建，保留缺键、独立时钟和父写顺序。默认、改变等待时长、无输入指令三组双席共 2,622 拍的选定字段与新原生运行一致。1100 只执行入口音效请求并验证至 Time 12。**正式导入增加的生成、依赖闭合、实际链接均为 0**。没有改变角色、菜单、资源、主分支或一般导入政策。

## 如何取得证据

[采集器](../../tools/R19E/literal_dispatch/command_birth_probe.py) 在固定 Ikemen-GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的私有观察构建中，在实际 Helper 创建、动作进入与返回、字节码求值结果、开场时钟和声音调用处采样。没有额外执行触发器。复用已核对的 D8 授权成员，逐成员比对 ZIP 解压流后只读硬链接，保留原引擎与 D8 证据。固定种子 191702，每局从开场首个物理拍开始。源包、引擎、私有素材和全量时间序列不入库。

[逐拍检查器](../../tools/R19E/literal_dispatch/command_birth_projection.py) 重建每次共享随机推进和相邻种子，检查已编译的 -3、-2、-1 控制器顺序与实际到达前缀。原生提前返回、HitPause 略过、全局冻结和触发器为假分开处理。出生必须有本席实际创建记录、第二次 ID 求值、父实例标识、新实例标识和初始 Time。每个已生对象检查动作顺序、局部时间、暂停额度、键存在性和全部到达的正文项。没有从成功的 NumHelper 判断推测出生。见 [16 局脱敏收据](native.json)。

- 8 组双席共 9,584 个物理拍，#153 实际查询 9,398 次。parent、late、shift 各 441 拍每席，pause、super 各 422，chain、recover 各 959，palette11 为 707。收据中 coreSha256 是截至 t51 的投影摘要，只有 parent、late、shift 用于本次 Core 对照。
- D8 的 8 局原始存档重算 6,132 拍、23,550 次随机推进。新跑重验同一组依赖、接触窗口和随机指纹。双席 parent 移除新增只读探针并规范独立加载项次序后，所有旧逐拍数据全等。D9 的两份旧轨迹各重算 27 行和 6 次写入，新跑再次对照。保留各自原始压缩文件哈希，新增采样改变了文件字节。
- D7 late、pause、super 双席复核。pause/super 沿用独立原创对手，不能据此证明原包对手在这些条件下会请求暂停。t15 和 t28 的提前选态、t16–22 的冻结共 9 拍未到 #153。冻结期间根 HitPause 留在 5，两个 Helper 仍各推进 7 拍，对应的 Pause 或 SuperPause 额度各减 7。
- shift 仅将 HUD 的 start.waittime 从 30 调为 35。第二个实例出生从绝对拍 29 移到 34，两组开战仍是绝对拍 385。相同席位的共享随机调用者、位点和值流摘要不变。两个实例最终 Time 从 441/412 变为 441/407。11 色对照的开战拍为 133，未作为 12 色的开场配置。

## 源序与运行时边界

1. #21 在 RoundState 为 1 或 2，v27 为零且未被命中停顿拦截时才可能写入。固定双方 DEF 对应 0 队友、1 名敌人，敌人的作者和名称不同时匹配自身。该分支写入 21250，后续 #22–24 的零值前提已不成立。固定引擎在 actionRun 前递减开场计数，初值是 start.waittime + ctrl.time + 1，递减后高于 ctrl.time + 1 才仍为阶段 0。模拟器用开场阶段计算条件。等待时长和阶段 1 长度是外部开场配置，未实现完整角色 Intro 或宣告动画。
2. #153 先读根 v59，再用 **当前** v27 加 10000 查询本席对象。同 ID 数量为零时创建，状态目标固定 12000。根 v59 在受限人控域内缺键为零。原生负状态不编译 persistent 计数器，故该项的 persistent=0 不会禁止下次检查。ignorehitpause 为真。其他 16 处创建者在这两个 v27 取值下无 ID 冲突。
3. 首拍 #153 早于 5900 正文，v27 缺键，ID 为 10000。5900 #2 的首次整数清零后，v27 与 v12 仍缺键。5900 → 190 → 192 路径中，192 #4 在 Time 0 请求 120 拍 Pause，根也有 120 拍行动额度。绝对拍 1–120 两个已生对象按各自存活时间扣减，出生拍也算。默认第一次进入阶段 1 时 #21 在 #153 之前生效，ID 变为 31250。此后 192 正文才创建 AI 对象 21250。原生动作次序为 10000、31250、21250。Core 只持有前两者，未创建替代 AI 对象。
4. [SourceObjectPlan.CommandBirth](../../core/BattleCore/Combat/SourceObjectPlan.CommandBirth.cs) 是显式启用的内部操作。复用 SourceObjectsState、SourceObjectInstance、按席银行、CountOwned、WriteBank 和 HelperGrant。先处理根的创建条件，再由 -1 读取旧父值，经根正文后按实例分配序执行对象，随后才结算碰撞。新生对象当拍执行一次。根受 HitPause 时 #21 受阻，#153 可查，-1 #19 不读，孩子不受根的 HitPause 冻结。D9 的原创生日列表仍在旧入口，D10 拒绝混装。
5. 普通命中在 t14 写入 10 拍 HitPause。双席 t8 同一个 x 按键发动近战，t15–18 方向镜像并以 x 完成指令，对手 t15 按 c。late 去掉整段方向和终键。指令在 t18 命中停顿中被识别，剩余 12，t25 恢复递减，t36 为零。#20 在根无 Ctrl、父值为零且命令仍有效时写父 v12=30。#23 仅在不同值时更新局部 v1，#24 在非零时累加 v2，超过 10 才依次执行 #25–27。
6. t18 第一体写 30，第二体同拍可见。t28 依次为第一体清零、第二体写 30、第二体再清零。t29 第一体再次写 30。t39 根 -1 #19 的命令已过期，读到父值 30 后先进入 1100，第一体随后清父值，第二体 v1 清零而 v2 保持 10。无指令组不选态。
7. 1100 的第 1 项在 Time 0 通过，实际进入 playSound，参数为本席声音组 1、编号 3、默认通道 -1。固定探针在 -nosound 返回，未验证可听效果。Core 只输出一次请求。AIR 前六元素合计 12 拍，第七元素偏移 1 时，原生 t52 同时通过第 2、3、4 项。Core 在这一拍执行前拒绝，不产生弹体、特效或虚构的退出。

## 导入与回放

[生成入口](../../tools/R19E/literal_dispatch/command_helper_birth.py) 对五个本地 ZIP 核对指纹，调用真实的 archive_inputs、build_ir、compile_character 和 apply_archive_gaps。核实两席身份、全局前缀、所有已知 ID 生成者、首轮重置、开场路由、命令声明、12000 和 1100。只输出[受限操作数](slice.json)。标准、顺序、中立三种编译均保留 #21 区间表达式、#153 sprpriority、#19 命令符号等拒绝项。#8 动态 SelfState、#192 的 5050、13 处常量 ChangeState 均未放行。

[14 行矩阵](../r19-global-literal-changestate/coverage.csv) 按 5/5/4 实际重编，与历史文件和 [13 个位点](../r19-global-literal-changestate/sites.csv) 一致。累计解析根/对象 2,275/201，真实生成 0/3，依赖闭合 0/0，实际链接 0/0。三个生成计数来自特瑞的同一对象。卢卡尔每条路线解析 196/16，其余三阶段均为零。状态 1100 只有 root 解析，12000 只有 object 解析。

[内部入口测试](../../tests/BattleCore.Tests/R19CommandBirthTests.cs) 将生成的切片绑定到 BattleSimulation.ForRootReversal。每拍重新从 BattleCheckpoint 读入并在全新模拟器对照事件、诊断及下一拍字节。所有输入执行完才读原生期望，逐拍比较 RoundState、开场暂停、根 HitPause 入出、v27、查询 ID 与计数、路由读取与选择、命令剩余、父变量、实例生日和时钟、局部键值及暂停余额、父写顺序和正文通过项。无本地私有轨迹时仍校验相同投影的已提交摘要。

[检查点](../../core/BattleCore/State/SourceCommandState.cs) 使用格式 6710886400001，StateVersion 30。对象域只嵌入所属根，避免常规调度二次推进。保留 D8/D9 形状与程序键。恢复需匹配程序、席位、创建顺序、年龄、缺键、开场余额、命令和接触时钟、1100 入口及边界。仅用于可信本机回放。

原生前缀在引擎里完整执行。Core 的原创根近战与受限操作仅用于上述投影，不能执行整张负状态表，不能把观测结果作为前缀通行证。Core 没有复算完整共享 RNG 流或每种 AI、特效和目标副作用。外部 Pause/SuperPause 组合、第二次识别、未证实命令变体、组队或镜像身份、任意动态目标和角色装载都不在该入口。正式编译器在前缀未闭合时继续拒绝。

**下一最小缺口**　对 1100 Time 13 的第 2 项先验证独立的音效请求语义，再在同拍核实第 3 项弹体的所有权、初始位置与首次碰撞时点，以及第 4 项特效的创建次序。未闭合同拍事务前保留整个边界拒绝。全角色链接还需要逐项闭合先行 -3/-2/-1、AI Helper 生命周期、共享随机消费者、特效和目标关系。

## 失败如何转为通过

- 先把等待改为 35，沿用 D9 定时创建的入口。第二个对象早生 5 拍，两席各失败一次（期望存活 1，实得 2），默认等待的两席与 D9 旧四项通过。改由阶段、写入、同 ID 查询决定创建后，同组 8/8。正式测试 [SecondBirthFollowsIntroTransition](../../tests/BattleCore.Tests/R19CommandBirthTests.cs) 同时检查变量是否存在、对象归属和实际出生拍。
- D8 旧采样没有独立的创建记录，新的创建核验器明确拒绝。加上引擎内只读探针后 16 局通过。给检查器交换根正文和 -1 的次序，最初漏报，补上跨阶段顺序断言后 4/4。缺失第二次 ID 读取、错误所有者、伪造计数、重复出生、对象停钟都会被拒绝。合成反例仅用于破坏检查器输入。
- 新生成器初版会接受不在身份白名单的敌人和错误的双重状态角色，也未输出开场 Pause 额度。分别复现 2 个失败和 1 个失败，绑定身份、核对两个状态的角色并验证开场跳转和 movetime 后 9/9。另有删除 -3/-2/-1 前缀、竞争 ID、篡改命令默认值、定时与 AIR、伪造链接的反例。
- 检查点曾接受 t18 把剩余缓冲从 12 改为 0、非法的待初始化 1100，配置曾允许对手通过 OwnOnGuard 绕过命令路由。三项复现后按命中年龄、入口状态、双方配置收紧，D10 共 13/13。额外拒绝错误格式、旧程序键、缺实例、跨席、伪造局部变量、开场提前输入与外部暂停。两次缺少新切片或 shift 收据的准备失败已补齐后重跑，不算语义反例。
- 本机在 `D:\KOF-D8\d10` 保留 `red.log`、`green1.log`、`domain-red.log`、`focus1.log`、`import` 和 `native`。原始采样在 `src\build\d10birth`。仓库只保留代码、测试和小型摘要。

## 从本机实际入口复跑

下例在已有 D8 工具链的 PowerShell 中从隔离工作树根目录执行。先确认 F7 重型编译已结束，给每次新采集使用空的 D 盘路径。环境脚本只在当前进程指定临时目录、Go、.NET、Godot 和 NuGet 缓存。保留原有 `build/d8focus` 作为逐拍基线，缺少授权缓存时采集会中止。shift 会在独立采集目录中切换 HUD，故最后运行。

```powershell
. ..\env.ps1
Get-PSDrive -Name C,D
dotnet nuget locals all --list
$env:GOMAXPROCS='2'
$env:GOFLAGS='-p=1'
$env:GOTOOLCHAIN='local'
$env:GOTELEMETRY='off'
$env:DOTNET_PROCESSOR_COUNT='2'
$tool='tools/R19E/literal_dispatch'
$out='build/d10birth-fresh'
$e="$r\d10\fresh"
New-Item -ItemType Directory -Path $e -ErrorAction Stop
python -B "$tool/command_helper_birth.py" --archives @zips --out "$e/slice.json"
if ($LASTEXITCODE) { throw 'source' }
python -B "$tool/command_birth_probe.py" --repo "$r/ikemen" --libs "$r/dll" --archives @zips --out $out
if ($LASTEXITCODE) { throw 'probe' }
foreach ($case in 'parent','late','pause','super','chain','palette11','recover','shift') {
    foreach ($side in 1,2) {
        Get-PSDrive -Name C,D
        python -B "$tool/command_birth_probe.py" --out $out --case $case --side $side
        if ($LASTEXITCODE) { throw "$case$side" }
    }
}
python -B "$tool/command_birth_projection.py" --archives @zips --capture $out --dest "$e/native" --check
if ($LASTEXITCODE) { throw 'projection' }
$env:NEWKOF_D10_NATIVE="$e/native"
$env:NEWKOF_D10_SLICE="$e/slice.json"
$env:NEWKOF_D10_ARCHIVES="$r/archives"
$env:R19_D6_ARCHIVES="$r/archives"
dotnet test tests/BattleCore.Tests -c Release --no-restore -p:UseSharedCompilation=false -m:1 --filter 'FullyQualifiedName~R19CommandBirthTests|FullyQualifiedName~R19RootCommandHelperTests'
python -B -m unittest discover -s tools/R19E -p 'test_*.py'
python -B tools/R19E/global_literal_audit.py --archives @zips --output "$e/matrix"
```

不提供私有输入时，Core 测试读取提交的两个 JSON，Python 的五项授权包检查按条件跳过。这只能验证程序和投影摘要，不能代替一次原生实跑。正式菜单没有增加可选角色。

## 回归结果与未跑项

[汇总收据](acceptance.json) 把原工作树默认结果和独立补件结果分开。D8 对比使用本机保留的 TRX、原生轨迹和 Python 逐项记录，D9 全量计数采用[已发布收据](../r19-root-command-helper-runtime/acceptance.json)。本次在 D10 重新运行全量，没有另建 D8、D9 工作树或重跑两套旧版本全量。

- Core Release（.NET SDK 10.0.403，net8.0）聚焦 158/158，含 D8 及以前 141 项、D9 四项、D10 十三项。额外移除两个私有路径变量，D9/D10 仍为 17/17。全量 `dotnet test tests/BattleCore.Tests -c Release --no-build` 得到 6,239 项，6,139 通过、100 失败、0 跳过，退出码 1。D8 的 6,222 个测试名和结果逐一相同，D9 新四项与 D10 新十三项全通过。失败名摘要与 D9 一致，归一化消息和项目栈与 [A+C2 清单](../r19-e20-c2/core-failures.tsv) 全部一致（42 缺文件、23 缺目录、35 缺生成配置）。
- 在 D8 既有补件目录使用 D10 独立的测试程序集输出，按七个类复跑。首轮 179/183，四个投技测试缺项目声明的 `data/fighters/Kai.json`。只补齐该公开测试夹具后 183/183，覆盖原环境全部 100 个失败名。保留两份 TRX，没有改动正式输入或将原环境改报全绿。
- 使用 [snapshots.py](../../tools/R19E/literal_dispatch/snapshots.py) 的探针，通过临时 MSBuild 导入指向独立证据目录，最终代码 3/3。E20 两席 64 行 SHA-256 为 `05316d8ff6bc6c4aaf80a4b78443ddd7beb62f35defa82b385b0db111e5673dc`，A+C2 111 行为 `93511bff5ea520fa94d9bb1075bab97c65b6c196baebaee1b9104ce0891887dd`。两者逐行与原基线一致。另跑的五包矩阵与原 CSV 在 LF 下全等。
- Python 3.11.9 在本机授权包下 R19E 48/48。单独取消 D10 授权目录再跑新增单测，8 通过、5 条件跳过。MugenImporter 159 个模块共 704 项，657 通过、47 跳过、0 失败。其余 22 个目录发现 204 项，实际运行 183 项，其中通过 154、跳过 27、Stage31 缺 duel.args.txt 报错 2。另有 6 个类因缺 Terry ZIP 初始化失败，涉及 21 个未开始的测试。这两组与 D8 逐项一致，包括[跳过原因](../r19-e20-c2/python-skips.tsv)与[缺失输入](../r19-e20-c2/other-python-errors.tsv)。
- 上述输入缺失的五套测试在原有独立补件环境通过 35/35。另用已验证的只读缓存补测 74 个历史跳过项中的 56 个，Importer 43、Stage32 五项、R19C 八项全通过。余 18 个未补测，分别需要工作树私有素材 4、旧 Stage32 原生轨迹 8、独立 Go 引擎探针 4、特定历史 importer 1、目录符号链接权限 1。此次 D10 的原生观察构建另行完成。
- `dotnet build NewKOF.csproj -c Debug -p:NewKofPaletteAcceptance=true -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1` 成功。0 错误，唯一警告是已有的 BattleSimulation.SourceObjects.cs 第 152 行 CS8602。实测入口是本地 ZIP → 真实编译报告与受限切片 → Core 逐拍及读档，以及固定引擎 → 新原生采集 → 对照。没有运行 Godot 交互场景、画面、声音、场景性能或正式角色选择验收。

## 本机资源与交付范围

北京时间 2026-12-27，开工和各重型步骤前使用 `Get-PSDrive -Name C,D`。初始 C/D 约 10.43/15.38 GiB，预计额外峰值 2–3 GiB。09:35 收尾采样 10.44/12.49 GiB。D 盘可用量变化约 2.89 GiB，含同时段其他任务，不能由此计算本任务独占峰值。先做源图与小型反例，确认 F7 重型任务结束及余量后分批执行原生、全量 Core、补件和 Godot 构建。没有并跑场景性能测试。

全程在 `D:\KOF-D8` 复用原工作树、工具链及缓存。先核对 `dotnet nuget locals all --list`，packages、HTTP、临时和插件目录分别为同一根目录下的 `nuget`、`nuget-http`、`nuget-scratch`、`nuget-plugins`。所有使用这套缓存的本任务进程共用同一 scratch。任务输出独立。没有复制整个项目或原包，没有修改全局环境或清理旧证据。普通推送仅限 D10 独立分支，不含原包、原文、素材、可执行文件、完整轨迹或测试输出。
