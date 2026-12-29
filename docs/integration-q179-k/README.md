# Q179-K　蹲防后首拍反击

京可以在蹲防解除的同一拍出 200。是否打中取决于双方实际间距。原间距和提前走 8 拍均落空，提前走 9 拍的双席对局均命中。提前一拍按 X 则硬直尚未解除，下一拍没有补出拳。

唯一父提交为 [Q178-K](../integration-q178-k/README.md) 的 `6b435729956c12282bf6c0a0088be98d79348194`。新增隐藏入口 [ParseGuardReversalSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.Reversal.cs) 复用原先 14 份源产品，另校验固定引擎的 `data/system.zss`。新检查点为 `Q179/C/GuardReversal`。旧入口没有新能力，旧存档省略新字段。正式名册和可见性不变，五包完整链接仍为 **0/5**。

## 原生时序

[采集器](../../tools/Q179/native_reversal.py) 分别构建两份 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，观察两个实际所有者。双方槽 1、种子 1、开局间距 120、京和古利查力度初始气量 1000 和 0。以下拍号从 0 开始，只用于描述测试。Core 运行时接收物理键，按实际受击时钟、控制、源指令与 AIR 推进。

- 两席均从真实开场经过京 2000 → 2010、子体 2020 命中及双方恢复。494 拍再次尝试，低气量回退到近身 205，496 拍接触。535 拍起京可再走 0、8 或 9 拍。期间没有重置站位或气量。
- 589 拍古利查力度按下，590 拍下加 X 选出 400。京在 591 拍按下后，592 拍 131 蹲防实际接触后进入 152，593 拍只结算一次防御，京气量 16 → 23，古利查力度 163 → 171，削血 0。震动结束后京在 603 拍进入 153。
- 609 拍按 X 的路线在该拍同时放开下、后。其他路线在 610 拍同时松开这两个方向。单拍 X 分别作用在下表所示阶段。原生 `PRE` 观察动作槽开始，`RUN` 在正常负状态后，`POST` 在正状态后。采集器还在 `+1` 前、实际 `RunState(-1)` 内及 `+1` 后观察控制标记和待执行的切换。

| X 拍 | 常规 −1 | 正状态与 +1 | 结果 |
|---|---|---|---|
| 609 | 153 时间 6，Ctrl 关，读 X 四次 | 仍为受击，610 拍重入时已无 X | 没有 200，615 拍回 0 |
| 610 | 153 时间 7，Ctrl 关，读 X 四次 | 153 → 131 → 130 → 140，Ctrl 开，重入再读 X 两次 | 同拍执行 200，前态 140 |
| 611 | 140 时间 1，Ctrl 开，读 X 两次 | 610 拍已空输入重入，611 拍正常 −1 直接选 200 | 正文始于 611 拍，无再次重入 |

`system.zss` 第 23–37 行限定自有根、无暂停、非借态、非嵌套、时间 0、Ctrl 开、空闲、前拍无控制并处于受击。防御接触发生在本拍状态调度之后，因此 592 拍的两个映射仍为 1/0，593–609 拍为 0/1。610 拍的嵌套 −1 只重查当前指令。它不重复 −3、−2、物理或取键。该拍选 200 时，原生在 `+1` 结束已记录 200 且仍有待执行的 ChangeState，映射写入的是交接时的 1/0。随后初始化 200，Ctrl 关，时间 0，拍末时间 1。611 拍正常选招时映射直接写入 0/0。

## 距离、碰撞与续战

| 535 拍起前走 | 进入蹲攻时中心间距 | 反击判距时中心间距 | 原生 P2BodyDist X | 610 拍出拳 | 611 拍出拳 |
|---|---:|---:|---:|---|---|
| 0 拍 | 71.924 | 94.862 | 60 | 落空 | 落空 |
| 8 拍 | 48.914 | 71.852 | 37 | 落空 | 落空 |
| 9 拍 | 46.314 | 69.252 | 35 | 612 接触，613 结算 | 613 接触，614 结算 |

三组距离均未触发京 CMD 第 1090 行的近身 205。第 1101 行选 200，其正文第 18 行 HitDef 在时间 0 设立，首个有效攻击框出现在两拍后的第二个 AIR 元素。**HitDef 生效和首次可碰撞必须分别计时。** 初次实现用 HitDef 时刻校验重叠窗口，误拒了实际可行的 12 → 0 交接。现用实际 AIR 攻击框推导最早接触时刻。

[动作调度](../../core/BattleCore/Combat/SourceActualNeutralProgram.Launch.cs) 保留按动作前状态排队的顺序。610 拍古利查力度先进入 12，京恢复并选择反击。京的攻击在下一拍获得攻击优先级。612 拍古利查力度由 12 回 0 时，两根已各执行一次，攻击和受击框由[共用混合结算](../../core/BattleCore/Combat/SourceActualNeutralProgram.Mixed.cs) 比较。受方的站立 AIR 时钟从实际回 0 的动作槽开始。检查点分别记录受击结束、按键、两次读键次数、实际判距、普通技起点与已结算历史。只有经校验的交接可在前一动作退役当拍接触。

9 拍前走并在 610 拍出拳的路线中，612 拍两席原生重叠宽高的单精度位型为 `3fdfaf00 / 41900000`，优先级 3，命中类型 1。京剩 8 拍停顿，受方进入 5000，震动 10，硬直计数 11。613 拍依实际行动顺序京得 16 气，古利查力度扣 23 血、得 13 气。双方气量 39/184，生命 1000/904，之后未重复支付。京于 626 拍回 0，古利查力度经 5001 于 634 拍回 0。611 拍才出拳则均晚一拍。出拳落空时京分别在 618 或 619 拍回 0。

各路线 645 拍开始再前走 15 拍，680 拍京重新判距选 200 或 205，682 拍命中。735 拍古利查力度主动出 200，737 拍命中。763 拍双方均恢复。反击命中的对局累计六次接触，最终双方生命 970/881、气量 73/218。其余场次为五次接触，生命 970/904、气量 57/205。

## 复跑

按 [Q178 私有环境](../integration-q178-k/README.md#复跑) 准备仓库外的私有目录 P、原始授权归档目录 A、干净引擎目录 E、对应旧产品和冻结输出。需 Go 构建环境、Python 及 .NET 8。从仓库根执行，两个原生输出目录都须是新目录。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
for seed in 0 123
do
  PYTHONHASHSEED="$seed" python3 tools/Q177/low_product.py --engine "$E" --archives "$A" \
    --session "$P/session0.json" --peer "$P/peer.json" --out "$P/low179-$seed.json"
  cmp "$P/low179-$seed.json" "$P/low$seed.json"
  python3 tools/Q179/native_reversal.py --archives "$A" --engine "$E" --out "$P/native179-$seed"
  dotnet "$check" "$@" "$P/exit0.json" "$P/low179-$seed.json" --reversal "$E/data/system.zss" \
    "$P/native179-$seed" > "$P/q179-$seed.txt"
  tail -1 "$P/q179-$seed.txt"
done
cmp "$P/q179-0.txt" "$P/q179-123.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --edges "$P/native178-0" > "$P/q178-on179.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" "$P/native177-0" > "$P/q177-on179.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/native176-0" > "$P/q176-on179.txt"
dotnet "$check" "$@" "$P/native175-0" > "$P/q175-on179.txt"
for version in 178 177 176 175
do
  cmp "$P/q$version-on179.txt" "$P/q$version-0.txt"
done
sha256sum "$P/q179-0.txt" "$P"/q17[5-8]-on179.txt
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 验收和未验证范围

[RouteCheck](../../tools/Q175/RouteCheck/Program.cs) 从 `BattleSimulation.ForActualMixedSession` 的公开开场构造器开始，由 [物理键测试](../../tools/Q175/RouteCheck/ReversalCase.cs) 向 `BattleSession.StepExact` 送入双席输入。原生观测仅供测试核对。每拍由另一份独立加载的 Core 读取步前检查点重算，核对状态字节、事件、源请求、结算顺序以及原状态未变。原生验证使用两次从头运行，没有调用原生存档恢复。

- **先复现旧拒绝**。直接加载冻结的父版 Core，原间距在 609、610 或 611 拍按 X 时拒绝，前走 8 或 9 拍则在 589 拍因未证实的蹲攻间距拒绝。新版仍用旧入口逐场断言相同的首次拒绝。
- **两轮原生**。每轮 18 场，每场 940 拍。两轮观测行 SHA-256 都为 `ad6f0b1ba50a91c0b6e7d20abf7c4cb5347f4d370b94bc7b7cf504e1df738bee`。逐文件核对差异只涉及测试耗时和未进入的 3510 状态警告参数顺序。Q177 产品用 Python 哈希种子 0、123 重建，Q80、Q105、Q137、Q174 也重建，均与冻结文件逐字节相同。
- **两轮 Core**。每轮 `steps=16920 restores=16920 payments=76 blocks=18 pushes=18 missing=18 draws=444569 negatives=2091 phases=750 keys=1800`。两轮输出逐字节相同，SHA-256 为 `a7ad981981edbb6e5a2e75e7757032658758b4b35390eceafcc6f661504e9b22`。每轮 6 次提前按键未出拳，8 次反击落空，4 次反击实际扣血，其中 2 次经 +1。76 次扣血包含每场的子体、近身拳以及之后双方各一拳。18 次缺图均保留原包缺失 7000,11 的请求。
- **对照与拒绝**。逐拍核对双方状态、前态、时间、姿态、位置、速度、朝向、动画及显示元素、变量、控制、血气、震动、目标、接触框、支付、效果与声音请求。逐拍按固定随机算法从相邻种子核对随机状态和推进量。另查按键、两次 −1 的 X 读数、+1 前后标记、源判距、出招与 HitDef 顺序。负例含系统文件变更、会话混用、提前松防、过早按键、组合键、重复按键、篡改碰撞或支付、伪造控制标记、按键读数、距离、起点及交接时间。部分负例会重算双方和局部校验值再测试源不变量。这些校验无法认证任意外部存档。
- **硬边界**。新入口只覆盖上表三个间距附近的窄数值范围、这段连续下后防、一起松键及上述单拍 X。超过这次重入窗口的自由输入、松开单个方向后再反击、其他回复动作和对手尚处于 12 时就出现攻击框的情形均未开放。其余已证实的防御变化仍可用 Q178 入口。保留每场 940 拍及六接触上限，命中路线实际拒绝第七次尝试。未验证墙角、换边、KO、换局、第三角色、素材绘制或音频混合。下一步可验证间断下键导致 151 站防硬直后，是否仍能通过同一套 +1 规则出招。
## 历史门禁

同一 Release Core 配合冻结检查器复跑。历史路线复用既有原生证据，本轮重新采集的是 Q179。下表四份输出逐字节一致。

| 入口 | 场数 | 拍数 | 输出 SHA-256 |
|---|---:|---:|---|
| Q178 | 30 | 28,200 | `3bbe4ff6604717f6d5c805db7ea4ade238d664a994fff3214c4d863d9a21bdc1` |
| Q177 | 16 | 15,040 | `2afac8029373ee18307b2b9a015617d3f70deb592fd0246077ede61a27fc6775` |
| Q176 | 14 | 13,160 | `25cd3b9711ae466d95fc2419fef12220220231068d86a639adcac59b86c2c94f` |
| Q175 | 18 | 16,920 | `437808a72c2d3631504ab35844536e9fd15781980e90a3403eae1077d129d411` |

另有 23 份旧输出与精确父版逐字节一致，覆盖 Q174、Q173、Q172、Q171、Q170、Q169、Q168、Q138、Q137、Q133、Q129、Q127、Q124（本次 Terry 样本为 0）、Q63、Q57 及八份兼容摘要文件。可按 [Q174 旧检查](../integration-q174-k/README.md#私有环境复跑) 和 [Q173 摘要表](../integration-q173-k/README.md#既有门禁) 复核。Q174 的 3,040 拍输出 SHA-256 是 `1093e248768d07b623e0aa88fcc72cdf5d13fc85d5856d965c97812ec523a10f`。默认 1,280 拍摘要仍为 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 通过 82 项。未跑全仓套件。构建保留既有的 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。
