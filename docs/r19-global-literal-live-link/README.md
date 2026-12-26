# R19 活体根调度接入核查

基线 `6d4dcef450fa15a671237b2d2b9368577798a97c`，独立分支 `audit/r19-global-literal-live-link`。仅供复审，等待 A 修复验收。未改正式角色、可见性、C2 Helper 时钟或默认导入路径。

## 红测与接入

1. 在 `2c8ebd6` 检出红测。这个提交相对基线只增加 [原创对局生成器](../../tools/R19E/literal_dispatch/live.py) 与测试。普通加载器加载同一份内层 fighter，真实 LightPunch 在第 8 拍启动 410。第 9 拍 `SelectedRootInterruptsRealLaunchAtTimeOne` 要求退出，实际 MoveId 仍为 410，1 项失败。复现时用下方过滤命令并单独检出这个提交。
2. `7bb359d` 新增显式 [加载入口](../../core/BattleCore/Data/FighterDataLoader.cs) 与 [模拟入口](../../core/BattleCore/Simulation/BattleSimulation.cs)。相同断言转绿，并核实最终状态 19。红测提交与接入提交有先后依赖。择取时需一起审阅。
3. [6 项测试](../../tests/BattleCore.Tests/R19LiteralLiveTests.cs) 通过。每例用普通空对手交换 P1 / P2，双方 X 为 −55、55。第 0 至 18 拍每拍先存 BattleCheckpoint，再以重新加载的阵容、全新模拟器和同一输入重放，190 次帧末字节一致。原状态写回字节也未变。第 8 至 18 拍逐行比对 [D3 固定引擎记录](../r19-global-literal-dispatch/frames.csv)，共 5 × 2 × 11 = 110 行。D3 的引擎、源码及取证方法见 [前次审计](../r19-global-literal-dispatch/README.md)。本轮复用原生记录。

```csharp
var actor = FighterDataLoader.LoadExperimentalLiteralRoot(document, "probe").Definition;
var roster = new FightRoster(actor, FightRoster.CreateEmpty().Player2);
var simulation = new BattleSimulation(roster, experimentalLiteralRoot: true);
```

`document` 为生成器输出中一项的原始 JSON 文本。普通加载器拒绝外层文档，缺少模拟开关或只有开关没有程序也拒绝。[程序](../../core/BattleCore/Combat/SourceLiteralProgram.cs) 同时锁定五份文档的字节指纹，包含引擎、版本、single、载体招式、输入映射、顺序和全部目标。上游 [lower.py](../../tools/R19E/literal_dispatch/lower.py) 校验源文件、唯一解析和字面量。即使重新排版也需要重新核准文档。禁止从角色名或注册表推断许可。

## 逐拍结论

0–7 拍处于站立态。沿用该固定对局进入 RoundState 2 时的 Time 35，首个采样点第 8 拍开始时为 43。第 8 拍由指令识别器消费 x，对应 `-1 → 410`，帧末 Time 1、Ctrl 0。正常帧 -3 的 v10、v11 每拍各加一。第 9 拍先写 v20=41，随后在动作状态机推进前按源序执行 -2、受限 -1 和唯一正文。

| 场景 | -2 选中 | -1 改选 | 唯一初始化 | 当拍结果 |
|---|---:|---:|---:|---|
| first | 17 | 无 | 17 | v21=42，v22=1，v23=42 |
| reverse | 18 | 无 | 18 | v21=42，v22=1，v24=42 |
| fallback | 18 | 无 | 18 | 首项不满足，第二项命中，写入同上 |
| override | 17 | 19 | 19 | v21=42，跳过 v22 和 v23，v25=42 |
| miss | 无 | 无 | 无 | 尾写 v20=99，原正文 v27=1，410 继续，Time 2、Ctrl 0 |

选中时 -2 尾写和 410 正文均被跳过。-1 可读待进入的状态号、Time 0 和 Ctrl 1。最终目标在当拍执行 Time 0 正文，帧末 Time 1、Ctrl 1，真实 MoveId 清空。第 10–18 拍时钟递增，正文没有重复初始化。另测第 10 拍再按 x，识别器记录新边沿，UsedByMove 为假，目标仍为 19。此附加输入只核对 Core 与恢复一致性。

[检查点](../../core/BattleCore/State/BattleCheckpoint.cs) 仅在有 [根快照](../../core/BattleCore/State/SourceLiteralState.cs) 时加版本偏移，持久化程序指纹、席位、起招时刻、选择、初始化、Time、Ctrl 与只读变量。恢复后检查时钟、动作阶段、变量写入形状和席位，执行时再绑定程序。换席、错程序、漏写、时钟错误和普通模拟器接收实验快照均有负例。

## 适用范围

只覆盖一方启用的单人对单人静止无接触片段。410 用 12 拍无判定招式承载输入与中断，目标为静止 S/I/N。该候选未翻译 HitDef、AIR 绘制、碰撞或通用 Ctrl 行动库。仅接收启用席的空输入或轻拳，起招窗口截止第 8 拍，最多再推进 10 拍。超窗、接近、移动、冻结、死亡、队制、通用比赛宿主、动态或歧义目标等均拒绝。不会排队补跳。没有把原包放进该许可集。

## 同条件回归

以下按相对基线无新增失败判定，完整 Core 两侧均有历史失败。测试结果、原包与构建物仅存 D 盘本地工作区或原有输入位置。

| 检查 | 基线 | 候选 | 核验方式 |
|---|---|---|---|
| Core Release net8.0 | 6006 通过，100 失败 | 6012 通过，100 失败 | 全部旧测试名及结果相同，失败消息和项目栈规范化后相同 |
| MugenImporter | 650 通过，47 跳过 | 650 通过，47 跳过 | 697 个 ID 及跳过原因逐项一致 |
| R19E / R19F | 23 通过 / 16 通过、1 跳过 | 相同 | 目录符号链接权限限制 |
| E20 真实检查点 | 原 E20 两席各 32 拍 | 64/64 一致 | 每拍比较 SHA-256，合并摘要见下文 |
| 五包重编译 | 标准 5、ordered 5、neutral 4 | 14/14 一致 | 全行比对 [D 矩阵](../r19-batch-blocker-matrix/matrix.csv) 及 [D2 四阶段](../r19-global-literal-changestate/coverage.csv) |

- 首次全量跑的 6 个新用例共享同一个夹具生成子进程，均在 120 秒同步等待上超时。保留了原超时与全部断言，在 `cecfbcf` 改成异步等待，随后全量重跑。另在 `0b86a5b` 加固恢复校验后再次跑 6 项、64 摘要与完整 Core。加载时对独立的 410/1 值做纯计算，只为检查恢复的分支和变量是否可达。对局实际跳转仍从当前席位的真实变量求值。改写 v22、移植其他程序指纹和缺失输入历史都在提交下一拍前拒绝。
- 100 个既有失败为文件缺失 42、生成配置缺失 35、目录缺失 23。失败名称排序摘要为 `7108ef5accdf4c7b32028e96b98a196cc3536262ec94abc2c27bc528ab9b5a3a`。E20 检查点序列的合并摘要为 `05316d8ff6bc6c4aaf80a4b78443ddd7beb62f35defa82b385b0db111e5673dc`。
- Python 测试 ID 摘要为 `a77cfc9549ff9401806f81dd7e9268359627f9ee60dc86124efceee88df8922e`。另按 [D3 补充方法](../r19-global-literal-dispatch/README.md) 在两侧分别启用本地资源复跑 47 个跳过项。各通过 43 项，4 项因工作树缺少 mode2 清单报错，含子用例共 5 条错误。仅在 D 盘隔离夹具补入核验过的清单、图集、声音及缓存后，两侧均 4/4 通过。不改默认统计。
- [13 个位点](../r19-global-literal-dispatch/sites.csv) 仍全部阻塞。原包新增自动依赖闭合 **0**、新增实际链接 **0**。两边都未把手工角色或本次原创载体计入原包统计。

## 门禁后单点核查

选取特瑞 State -2 第 180 项，脱敏定位 `ST4@1774`。目标 50 在原始定义与有效定义中都只有一份，有两处 -2 入边。本次只评估第 180 项。[核查工具](../../tools/R19E/literal_dispatch/live_target.py) 现场重编三模式，并把 [脱敏收据](target.json) 与本地 ZIP、编译结果、固定原生审计逐项比对。

| 前提 | 证据与结论 |
|---|---|
| 输入与归属 | 原包、DEF 与原生证据的指纹匹配，MUGEN 1.0，根角色，目标字面量 50。ZIP 依赖检查通过。 |
| 帧门槛 | 普通命中暂停策略为默认 0，persistent 为 1。条件没有静态活体保证。原生样本只取 RoundState 2、帧末生命正、己方所有权与控制字段符合、无停顿、无待选、经过 -2 与 -1 的帧。仅证明样本范围。 |
| 源序与短路 | -2 共 193 项。到此之前有第 13、14 项跳转与第 60 项 Pause，还存在其他写入。若此处选中，按已测协议应截断后 13 项。第 183 项也指向 50。不能跳过前缀或合并两条边。 |
| 公共触发 | 两条 triggerall 要求最近敌方的指定身份和作者、single、己方姿态非 A 且非 L、纵坐标非零。原生对手名称核对失败。原创接入夹具固定地面 Y=0，也无法满足此条件。 |
| 替代组 | 两组分别要求对手状态 820 或 821，动画均为 823，元素 6 对应偏移分别为 13、43。必须有对手当拍的真实动画时钟，不能用本方 AIR 或帧末状态替代。 |
| 原生反证范围 | 复用 `fd902324d49f0dffdced7578800fca804f4efe2c` 的 order、patterns、frames-T 与源指纹。36 局 3725 条独立记录中，3075 条符合上述帧筛选，每条位点掩码均为 N。全部帧末 P2 状态均非 820/821。计入复用开场的控制器判定为 15524 次条件假、348 次拦截、0 次通过、0 次选中。这只说明该审计没有成功样本。 |
| 后续 -1 与控制权 | 源跳转没有显式 Ctrl，当前实验只允许显式 Ctrl 1 的两个 -2 选择。该包 -1 有 236 项，其中 11 项 ChangeState 非严格字面量，无法把它约化为实验夹具的读待选、改选与起招后缀。 |
| 目标正文和素材 | 目标头为 A/I/A，无显式 anim，三模式第一个目标诊断均为继承动画入口未证。6 项正文包含两次声音控制、残影、系统变量写与两次动画切换。首拍按水平速度选 41/42/43，各有一份 AIR。后续受垂直速度及动画存在性检查保护，44/45/46 无定义，不能直接列作必需缺件。还需证明空中物理、继承时钟、效果和落地衔接。 |
| 安装与运行 | 三模式四阶段均为 1 / 0 / 0 / 0。固定引擎无选中样本，活体实验无该包许可，保留拒绝。未改转换器、未让原包进入 BattleSimulation。 |

## 复跑

用 D 盘三个独立工作树。下列命令在候选目录运行，`$base` 为上述基线目录，`$old` 为 E20 `4e3d684e58e17c00830f6599ea54c7892ab9f1e8`，`$zips` 为本机五份授权 ZIP 路径数组。需有原生审计 `fd902324d49f0dffdced7578800fca804f4efe2c` 的 Git 对象。输出使用空的 build 子目录，避免复用旧日志。

```powershell
$here = (Get-Location).Path
$tools = "$here/tools/R19E/literal_dispatch"
$env:TEMP = (New-Item -ItemType Directory -Force build/tmp).FullName
$env:TMP = $env:TEMP
$env:PYTHONUTF8 = $env:PYTHONDONTWRITEBYTECODE = "1"
$env:DOTNET_TieredCompilation = $env:COMPlus_TieredCompilation = "0"
$env:NEWKOF_TERRY_AUDIT = $null
$env:PYTHONPATH = "$here/tools/MugenImporter"
dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false --filter FullyQualifiedName~R19LiteralLiveTests
foreach ($tree in $old,$here) {
    $env:PYTHONPATH = "$tree/tools/MugenImporter"
    python -B "$tools/snapshots.py" $tree
}
python -B tools/R19E/global_literal_audit.py --archives @zips
foreach ($tag in 'db','dc') {
    $tree = if ($tag -eq 'db') { $base } else { $here }
    $result = if ($tag -eq 'db') { 'build/livebase' } else { 'build/reg' }
    Push-Location $tree
    $env:PYTHONPATH = "$tree/tools/MugenImporter"
    python -B "$tools/regression.py" --out "$here/build/results" --capture $tag
    python -B -m unittest discover -s tools/R19E
    python -B -m unittest discover -s tools/R19F
    dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false --logger "trx;LogFileName=core.trx" --results-directory $result
    Pop-Location
}
python -B "$tools/regression.py" --live --baseline $base --out build/results
# 上述对照通过后，$terry 为五包中特瑞原包的路径
python -B "$tools/live_target.py" --archive $terry
```
