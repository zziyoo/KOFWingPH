# Q180-K　站防硬直结束时的同拍反击

**京能从 151 恢复，在同一个动作槽重新执行 −1 并出 200。** 原生有两种可达入口。古利查力度的 400 可以直接打在站防上，也可以先打在蹲防上，由京在震动结束前或结束当拍松下，转入站姿滑退。相同的 9 拍前走，在 [Q179 的 153](../integration-q179-k/README.md) 之后能命中，在 151 之后会落空。再多前走一拍，151 恢复时的反击也能命中。

唯一父提交为 `b6bcbec2ddb3ec7a70d6bc175044d352db7c415c`。新增 [ParseStandingReversalSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.Reversal.cs)，沿用此前的 14 份源产品与固定引擎的 `data/system.zss` 校验。检查点使用 `Q180/C/StandingReversal`，旧入口不写新字段。正式角色、名册和可见性均未改动，五包整包最终链接仍为 **0/5**。

## 双席原生观测

[原生采集器](../../tools/Q180/native_standing.py) 对 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 分别构建并从头跑两轮。以下拍号从 0 开始，供定位观察。两席互换角色，双方槽 1，种子 1，开局间距 120，京和古利查力度初始气量为 1000 和 0。沿用真实开场，京 2000 → 2010 召唤，子体 2020 命中后退场，双方恢复。494 拍重复输入，京低气量选 205，496 拍接触。535 拍起京向前走 0、9 或 10 拍，后续没有重置位置或气量。

- 古利查力度 589 拍按下，590 拍下加 X，从 10 选 400。京 591 拍按后，592 拍通过 120 → 130 以站姿防住。接触发生在动作槽结束后，此时 150 仍显示 AIR 130。593 拍进入 AIR 150。400 的 GuardFlag 为 MA，防御接触优先级 3，类型 2。593 拍只支付一次，古利查力度得 8 气至 171，京得 7 气至 23，无削血。
- 京 591 拍按下后则经 120 → 131 → 152，接触时 AIR 131，593 拍 AIR 151。598 拍松下时，姿态和物理先转 S，状态仍为 152。603 拍震动结束进入 151，动画切至 150。等到 603 拍才松下也能进入 151。两种入口保留各自的受击前状态、动画和受击框。
- 站防可从 593 拍起提前松后。蹲防可以先松下再松后，也能同时松开。后可以保持至 610 拍并在 611 拍松后出拳。进入 X 时方向键均已松开。原包京的指令中，带 X 的水平复合技需要前、后、前，而下、下后、后加 X 需要单独的下。本入口只接受单段的后或下后转后，禁止重按或单独按下，先前的前输入已经超过源指令窗口。原生采集逐个查询该根的已编译命令名，X 拍只有 `x` 与 `holdx` 有效。

| 单拍 X | 常规 −1 | 正状态与 +1 | 后续 |
|---|---|---|---|
| 609 | 151 时间 6，Ctrl 关，读 X 四次并判距一次 | 硬直尚未结束，下一拍重入时 X 已失效 | 不出拳，615 回 0 |
| 610 | 151 时间 7，Ctrl 关，读 X 四次并判距一次 | 经 130 到 140 时间 0，Ctrl 开。+1 重入 −1，读 X 两次并再次判距 | 200 时间 0 在该拍执行，拍末时间 1 |
| 611 | 140 时间 1，Ctrl 开，读 X 两次并判距一次 | 610 已空重入，611 常规 −1 直接选 200 | 之后的命中、支付与恢复都晚一拍 |

[防御接触](../../core/BattleCore/Combat/SourceActualNeutralProgram.Launch.cs) 将接收者姿态与攻击者的蹲姿分开。滑退按[原始防御时钟](../../core/BattleCore/Combat/SourceCommonGuardContactProgram.cs)与源姿态、速度和摩擦计算。站姿 −1 在 Ctrl 检查前就会读取 P2BodyDist X。新增 `LockedDistance` 保存控制尚未恢复的判距，恢复校验使用本次滑退前的位置重算。可出拳时的 `BodyDistance` 单独核验。两者都按本体和对手的源宽度计算。硬直中的判距不会发出 ChangeState。

固定 `system.zss` 第 23–37 行要求根角色、无暂停、自有状态、非递归、时间 0、空闲且有控制、前拍无控制且处于受击。610 拍在 140 的动作正文之后满足这些条件。重入只运行一次 −1，沿用本拍的同一份物理按键。选招时 +1 记录待执行的切换，控制与受击映射从 0/1 更新为 1/0，随后执行 200 的正文并关闭 Ctrl。611 拍才出拳时，常规 −1 已在 +1 前完成切换，映射为 0/0。

## 走位、碰撞与继续操作

| 535 拍起前走 | 400 前中心间距 | 恢复时中心间距 | 609 的判距 | 610 的两次判距 | 610 或 611 出拳的结果 |
|---|---:|---:|---:|---|---|
| 0 拍 | 71.924 | 96.836 | 未测 | 62、62 | 只测 610，落空 |
| 9 拍 | 46.314 | 71.226 | 35 | 37、37 | 均落空 |
| 10 拍 | 43.714 | 68.626 | 32 | 34、34 | 均命中 |

只在三组已证的入场间距附近接收这条低姿攻击链。表中间距由按键走出来，运行时没有从表中设置位置或推断命中。源 CMD 第 1101 行选 200，正文第 18 行建立 HitDef，首次攻击框在第二个 AIR 元素。前走 10 拍、610 拍按 X 时，612 拍古利查力度 12 回 0，当拍由[共同结算](../../core/BattleCore/Combat/SourceActualNeutralProgram.Mixed.cs)检测到重叠，宽高单精度位型为 `4017ed80 / 41900000`。613 拍京得 16 气，古利查力度扣 23 血并得 13 气，双方气量 39/184，生命 1000/904。京在 626 拍回 0，对手经 5000、5001 在 634 拍回 0。611 拍按 X 则 613 接触、614 支付、627 和 635 依次恢复。出拳落空时京在 618 或 619 拍回 0。

645 拍开始京再前走 15 拍，680 重新按 X 由源判距选 200 或 205，682 命中。735 古利查力度主动出 200，737 命中，763 双方均恢复。反击命中的路线累计六次接触，最终双方生命 970/881、气量 73/218。其余路线五次接触，生命 970/904、气量 57/205。

## 复跑

在仓库外按 [Q179 私有环境](../integration-q179-k/README.md#复跑) 准备授权归档目录 A、干净引擎目录 E、各版源产品和冻结对照目录 P。使用 Python、Go 与 .NET 8。两个原生输出目录均须为新目录。以下命令在仓库根目录执行。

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
    --session "$P/session0.json" --peer "$P/peer.json" --out "$P/low180-$seed.json"
  cmp "$P/low180-$seed.json" "$P/low$seed.json"
  python3 tools/Q180/native_standing.py --archives "$A" --engine "$E" --out "$P/native180-$seed"
  dotnet "$check" "$@" "$P/exit0.json" "$P/low180-$seed.json" --standing "$E/data/system.zss" \
    "$P/native180-$seed" > "$P/q180-$seed.txt"
  tail -1 "$P/q180-$seed.txt"
done
cmp "$P/q180-0.txt" "$P/q180-123.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --reversal "$E/data/system.zss" "$P/native179-0" > "$P/q179-on180.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --edges "$P/native178-0" > "$P/q178-on180.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" "$P/native177-0" > "$P/q177-on180.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/native176-0" > "$P/q176-on180.txt"
dotnet "$check" "$@" "$P/native175-0" > "$P/q175-on180.txt"
for version in 179 178 177 176 175
do
  cmp "$P/q$version-on180.txt" "$P/q$version-0.txt"
done
sha256sum "$P/q180-0.txt" "$P"/q17[5-9]-on180.txt
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 验收与边界

[RouteCheck](../../tools/Q175/RouteCheck/Program.cs) 通过 `BattleSimulation.ForActualMixedSession` 和公开开局构造器加载双方所有者。每拍向 `BattleSession.StepExact` 送入[独立生成的物理键](../../tools/Q175/RouteCheck/ReversalCase.cs)，另一份 Core 从步前检查点读档重算，核对源请求、结算顺序、事件、状态字节以及原状态未变。对照原生的状态、前态、时间、控制、动画元素、位置、速度、朝向、生命、气量、随机种子、目标、接触、推挤与声音。原生轨迹仅供比较。读档恢复仅在 Core 执行。

- **旧入口拒绝**。用父提交原 DLL 回放新输入。前走 10 拍时在 589 拍因蹲攻间距拒绝。其余直接站防在 591 拍拒绝，前走 9 拍再由蹲防松下的路线在 598 拍拒绝。新版保留旧入口，逐场断言相同的首次拒绝。
- **两次原生**。每轮 36 场共 33,840 拍，含 6 场边界对照。两份原生观测摘要均为 `a53150304dd47a051a7c80e1985f6e477e7af729bc40b7bff9221948e741d32c`。逐文件差异限于测试耗时和未进入的 3510 状态警告中两项参数的顺序。Q177 低姿产品用 Python 哈希种子 0 和 123 重建，SHA-256 均为 `6c40bef42c530036fdee7c122ce0888c0bfbbfc558e9f95d0a61842480389522`。Q80、Q105、Q137、Q174 的相关产品也用原始输入重建并与旧文件逐字节比较。
- **边界对照**。原生 608 拍按 X 时判距但不能出拳。592 拍接触当拍就松后会先到 140，再进入 150，仍能防住。604 拍才松下则已进入 153，610 拍仍可反击。这三种输入分别在 Core 的 608、592、603 拍拒绝，最后一种在震动结束时仍按着下。每种均有双席原生记录和 Core 对应步拒绝断言，不计入 Core 全程通过数。还拒绝方向重按、方向加拳、其他按键、再次出拳过早、外来模式及系统文件、错误的映射、读数、距离、起点、受击或重复支付收据。
- **两次 Core**。每轮 15 条输入、双席 30 场、28,200 拍，逐拍恢复 28,200 次。6 场提前按键未出拳，10 场出拳落空，14 场反击命中。其中 8 场在 +1 重入时出拳命中，6 场在下一拍出拳命中。134 次伤害支付包含每场的子体、近身拳和之后双方各一拳。原包缺失的 7000,11 保留为每场一次缺图请求。两轮输出逐字节一致，SHA-256 为 `80570b4732110c1927bc8b7e88c5a7ef2ee514942c9f3f9b06a88c6cf39da87d`。

```text
Q180 steps=28200 restores=28200 payments=134 blocks=30 pushes=32 missing=30 draws=739419 negatives=3628 phases=1244 keys=3000
```

保持每局 940 拍、六次接触的上限。未开放自由蹲走、任意指令缓冲、其他出招、借态或暂停中重入、墙边、KO、换局和第三角色。下一处可独立核验的缺口是接触当拍松后导致的 140 → 150 交接，需要保留实际防御结束动画、受击框和前态。这里仅有原生对照和 Core 拒绝。

## 历史门禁

用本次编译的 Core 重跑既有检查，旧路线沿用私有原生证据。下列输出与冻结文件逐字节相同。

| 入口 | 场数 | 拍数 | 输出 SHA-256 |
|---|---:|---:|---|
| Q179 | 18 | 16,920 | `a7ad981981edbb6e5a2e75e7757032658758b4b35390eceafcc6f661504e9b22` |
| Q178 | 30 | 28,200 | `3bbe4ff6604717f6d5c805db7ea4ade238d664a994fff3214c4d863d9a21bdc1` |
| Q177 | 16 | 15,040 | `2afac8029373ee18307b2b9a015617d3f70deb592fd0246077ede61a27fc6775` |
| Q176 | 14 | 13,160 | `25cd3b9711ae466d95fc2419fef12220220231068d86a639adcac59b86c2c94f` |
| Q175 | 18 | 16,920 | `437808a72c2d3631504ab35844536e9fd15781980e90a3403eae1077d129d411` |

另有 23 份旧输出与 Q179 逐字节一致，包括 Q174、Q173、Q172、Q171、Q170、Q169、Q168、Q138、Q137、Q133、Q129、Q127、Q124（本次 Terry 样本 0）、Q63、Q57 及八份兼容摘要。复跑方法见 [Q174](../integration-q174-k/README.md#私有环境复跑) 和 [Q173](../integration-q173-k/README.md#既有门禁)。Q174 的 3,040 拍输出 SHA-256 仍为 `1093e248768d07b623e0aa88fcc72cdf5d13fc85d5856d965c97812ec523a10f`，默认入口的 1,280 拍摘要仍为 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 通过 82 项。未跑全仓测试。构建仍有既存的 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。
