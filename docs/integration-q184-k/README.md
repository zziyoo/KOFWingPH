# Q184-K　首次接触防住后再按后

京在古利查力度 400 首次接触的第 592 拍按后，从 120 直接进 150。**双后的最后有效拍是 602，603 起可把重按识别为新的首步。** 这个边界由第一次按下决定。即使持续按后到 601、602 或更晚才松开，长按也不会重启计时。

独立父提交为 [Q183-K](../integration-q183-k/README.md) 的 `772e1f7cff6c2321c3809e9eb4afe853b60c08e8`。新入口 [ParseGuardRetakeSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.GuardRetake.cs) 沿用 14 份源产品和固定 `system.zss`。新检查点为 `Q184/C/GuardRetake`。旧入口保持原来的拒绝规则，新字段在旧协议中省略。主分支、资源、正式名册和角色可见性均未改变，五包完整链接仍为 **0/5**。

## 原生命令与控制器

[原生采集器](../../tools/Q184/native_retake.py) 在固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 上使用授权的京、古利查力度原包。实测左右席互换，双方槽 1，种子 1，初始气量 1000 和 0。沿用真实开场、Helper 2020 命中、双方恢复、低气量回退至 205，再以双方的物理按键走位。古利查力度 589 拍按下、590 拍下加 X 选 400，京 592 拍首次按后。拍号从 0 开始，用于定位实测。

1. 京原 CMD 第 105–107 行定义双后，时间 10。第 1080–1086 行的后撤步选择在两条站轻拳之前，需要站姿和控制权。探针在执行 −1 的字节码命令读取处记录 BB、X 的顺序、布尔值、状态和控制。测试只给双方物理输入，原生输出只用于断言。
2. 固定 `src/input.go` 第 2412–2457 行把连续相同方向展开成首按、严格松开、严格重按。第 2566–2593、2662–2708 行先推进计时与匹配，再清理到期命令。差 10 拍的第二次按下仍能匹配。如果到最后一拍仍未重按，旧前缀被清除，持续按住也不会重新产生首步。
3. 在 601 或 602 拍匹配的 BB 有一拍缓冲。原生先在 150 读到 BB 为真，控制为关，再检查 X。后撤步 105 没有执行，下一拍 BB 已清掉。Core 对这些命令明确拒绝。不能从结果仍为 150 推断从未读到 BB。
4. `src/input.go` 第 1868–1939 行的严格输入检查还覆盖按钮边沿。以 603 再按、610 松后按 X 为例，609 拍新指令计数 6，610 拍计数 7、两个步骤标志都已清除，611 拍计数清零。604 先松后、610 再按 X 时也观察到同样的中断顺序。

| 592 首按后的操作 | 原生观测 | Core |
|---|---|---|
| 593 松，601 或 602 再按 | 差 9 或 10，BB 成立 | 拒绝 |
| 597 或 601 松，602 再按 | 长按后仍在原窗口，BB 成立 | 拒绝 |
| 593、597 或 602 松，603 再按 | 第 602 拍旧前缀到期，603 为新的首步 | 通过 |
| 593 松、604 再按，或 603 松、604 再按 | 旧窗口已过，后一例松开只持续一拍 | 通过 |
| 603 再按、604 松，或 603 松、608 再按、609 松 | 完整保留两段方向边沿，610 可反击 | 通过 |
| 一直按到 610 松后出拳 | 无第二次按下，BB 未成立 | 保留旧路径 |
| 对手先退 9 拍，京 592 按后、593 松 | 无重叠，京 598 回 0，对手 603 回 0 | 保留空挥，不建立接触时钟 |

## Core 输入与恢复

[SourceDoubleTapClock](../../core/BattleCore/Input/SourceDoubleTapClock.cs) 是按输入拍推进的不可变组件。调用方提供原命令窗口、方向是否按下和其他键边沿。组件记录上次采样拍、当前前缀起点、物理保持和命令计数，能独立报告完成、过期和被打断。组件不读取角色名、状态号、碰撞、对局帧号常量或原生轨迹。[独立测试](../../tools/Q175/RouteCheck/TapChecks.cs) 另以三拍窗口和不同起点检查计时，覆盖重放同一拍、跳拍、无效窗口和未经准入的混合输入。

[混合宿主](../../core/BattleCore/Simulation/BattleSimulation.ActualNeutral.cs) 先检查原来的方向历史。只有已证明的 120 站防接触、一次松开、尚未重按、有效硬直和新首步均成立，才允许越过原有的保守间隔。首次按后来自双方真实输入。接触按原始 AIR 和可防属性成立后，受方时钟随同一笔接触记录进入检查点，按每次动作的按键推进。重载时根据最初按下、松开间隔、最后松开与 X 边沿独立重建并核对，连同双方的姿态、攻击者定格、震动与滑移一并验证。旧的 140 交接仍使用 Q183 原条件。

- 592 拍站防命中时前态和动画均为 120。593 拍削血 0，京得 7 气至 23，对手得 8 气至 171。602 拍仍在 150 时间 10，603 拍转 151。重按不会再付款。
- 609 按 X 仍锁定。610 恢复时 −1 先在 151 读取 BB 和 X，随后 +1 在有控制权的 140 重新执行 −1，BB 为假，再由真实 CMD 选择 200。611 按 X 则由正常 −1 选择。前走 10 拍的反击分别在 612 或 613 命中，下一拍京得 16 气、对手扣 23 血并得 13 气。前走 0 或 9 拍时 200 落空。
- 636 拍双方都已恢复。645 京再次走近，680 和 735 双方分别出拳，682、737 命中。763 拍两人均已回 0。反击命中的场次共六次接触，末拍生命为 970/881，气量为 73/218。

## 验证与边界

- 冻结 Q183 的实际入口在两席各 11 条真实重按路线复现拒绝。603 拍的间隔被方向保护拒绝，593 松后等到 604 再按还会被旧站防规则拒绝。新入口覆盖这些操作。原有持续按住和超距落空各两席保持通过。
- 两轮原生分别构建并从开场运行，各 17 条输入、双席 34 场、31,960 拍，含 8 场 BB 边界。两轮各 402,161 行观测逐行相等，SHA-256 为 `4a6c52901b248fcda43dd98107983ad96222c25ea16f9095ae28bf81cc72f38b`。去除新增的 SCAN 后，与 Q183 重叠的六场观测逐行一致。Q177 产品在 Python 哈希种子 0 和 123 下重新生成，与冻结产品逐字节一致。
- [RouteCheck](../../tools/Q175/RouteCheck/Program.cs) 使用[物理输入](../../tools/Q175/RouteCheck/ContactCase.cs) 和实际 `BattleSimulation.ForActualMixedSession`、`BattleSession.StepExact`。每一步在独立实例中读取步前检查点复算。核对状态字节、双方根与 AIR 时钟、坐标、变量、共享随机推进、声音和资源请求、事件及结算写入。测试只对 Core 做恢复，原生从头独立执行。四种会完成 BB 的输入各测两席，单独核对计时组件与原生命令缓冲，实际对战入口在第二次按下时拒绝。
- 两轮 Core 各 13 条输入、双席 26 场、24,440 拍，每拍一次恢复。400 站防 24 场，超距落空 2 场。防住后 18 场反击命中，4 场反击落空，2 场提前按 X 未出拳。122 次伤害支付包含 Helper 和正常对攻。26 次原包 7000,11 缺图请求仍可观测。两轮输出逐字节一致，SHA-256 为 `c37aa37cdfb42ca5f91b8deb098486de02bbe275d37f0723f2f5631ed60f7ae8`。

```text
Q184 steps=24440 restores=24440 payments=122 blocks=24 pushes=10 missing=26 draws=639531 negatives=5209 phases=1018 keys=2600 taps=480
```

负例覆盖错误入口与混用两席能力、时钟丢失或伪造、时间跳变、篡改按下与松开间隔、重按落在 BB 窗口内、第三次按后、超距无接触后的重按、混合方向和按钮、接触几何与支付改写。原有 940 拍、六次接触限制保持。

另外单独对 Core 做了双席边界检查。按 `expired` 走至 593 松后，取消原定的 X，改在 608、609、610 或 611 各单独试按后。608 采样前硬直计数为 1，可按。609 至 611 计数分别为 0、−1、无活动防御，入口均拒绝。这三拍重按未取得新的原生准入证据。下一步可以采集防御结束时持续按后与重按的控制转移，区分防御、走动和后撤步。目前不执行 BB，不支持任意重复按键、换边、墙边、KO 或换局。

## 复跑

从仓库根运行。按 [Q183 私有环境说明](../integration-q183-k/README.md#复跑) 准备 Go、Python、.NET 8，以及干净引擎 E、授权原包目录 A、仓库外私有目录 P。P 中保留各阶段产品、原生基线和原输出。两份新原生目录必须尚不存在。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
python3 tools/Q184/native_retake.py --archives "$A" --engine "$E" --out "$P/native184-0"
python3 tools/Q184/native_retake.py --archives "$A" --engine "$E" --out "$P/native184-123" \
  --repeat "$P/native184-0" --previous "$P/native183-0"
for seed in 0 123
do
  PYTHONHASHSEED="$seed" python3 tools/Q177/low_product.py --engine "$E" --archives "$A" \
    --session "$P/session0.json" --peer "$P/peer.json" --out "$P/low184-$seed.json"
  cmp "$P/low184-$seed.json" "$P/low0.json"
  dotnet "$check" "$@" "$P/exit0.json" "$P/low184-$seed.json" --guard-retake "$E/data/system.zss" \
    "$P/native184-$seed" > "$P/q184-$seed.txt"
  tail -1 "$P/q184-$seed.txt"
done
cmp "$P/q184-0.txt" "$P/q184-123.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-start "$E/data/system.zss" "$P/native183-0" > "$P/q183-on184.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --contact-release "$E/data/system.zss" "$P/native181-0" > "$P/q181-on184.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --standing "$E/data/system.zss" "$P/native180-0" > "$P/q180-on184.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --reversal "$E/data/system.zss" "$P/native179-0" > "$P/q179-on184.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --edges "$P/native178-0" > "$P/q178-on184.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" "$P/native177-0" > "$P/q177-on184.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/native176-0" > "$P/q176-on184.txt"
dotnet "$check" "$@" "$P/native175-0" > "$P/q175-on184.txt"
for version in 183 181 180 179 178 177 176 175
do
  cmp "$P/q$version-on184.txt" "$P/q$version-0.txt"
done
sha256sum "$P/q184-0.txt" "$P"/q1??-on184.txt
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 冻结门禁

以本次构建的 Core 重跑旧入口。历史原生轨迹沿用私有冻结版本。Q182-T 是独立采集任务，不在这组对战门禁内，下列输出和对应基线逐字节相同。

| 入口 | 场数 | 拍数 | 输出 SHA-256 |
|---|---:|---:|---|
| Q183 | 28 | 26,320 | `dafd6ff7a9b06e2bce95592d5170da3582bb91119beef0457922cbcc70ee3fc4` |
| Q181 | 26 | 24,440 | `d4f54971a7af7e70c5ac24e38682b5caeb8d82cdf08553196a2f6018faa5656b` |
| Q180 | 30 | 28,200 | `80570b4732110c1927bc8b7e88c5a7ef2ee514942c9f3f9b06a88c6cf39da87d` |
| Q179 | 18 | 16,920 | `a7ad981981edbb6e5a2e75e7757032658758b4b35390eceafcc6f661504e9b22` |
| Q178 | 30 | 28,200 | `3bbe4ff6604717f6d5c805db7ea4ade238d664a994fff3214c4d863d9a21bdc1` |
| Q177 | 16 | 15,040 | `2afac8029373ee18307b2b9a015617d3f70deb592fd0246077ede61a27fc6775` |
| Q176 | 14 | 13,160 | `25cd3b9711ae466d95fc2419fef12220220231068d86a639adcac59b86c2c94f` |
| Q175 | 18 | 16,920 | `437808a72c2d3631504ab35844536e9fd15781980e90a3403eae1077d129d411` |

另有 23 份历史输出逐字节一致，覆盖 Q174、Q173、Q172、Q171、Q170、Q169、Q168、Q138、Q137、Q133、Q129、Q127、Q124（Terry 样本 0）、Q63、Q57 和八份兼容摘要。复跑命令见 [Q174](../integration-q174-k/README.md#私有环境复跑) 与 [Q173](../integration-q173-k/README.md#私有环境复跑)。Q174 的 3,040 拍输出 SHA-256 为 `1093e248768d07b623e0aa88fcc72cdf5d13fc85d5856d965c97812ec523a10f`，默认 1,280 拍摘要为 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 通过 82 项。未运行全仓套件。构建保留原有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。
