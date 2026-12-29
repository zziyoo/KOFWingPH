# Q183-K　首次按后与接触同拍

京在古利查力度 400 首个攻击判定出现时才按后，原生可以站防。京先完成 0 的正文，再由防御检查转 120，碰撞使其直接进入 150。晚一拍按后和始终不按后均扣 25 血。另一个容易混淆的边界是双后命令。591 拍首次按后，602 拍再按时旧命令已经过期。592 拍首次按后，602 拍再按则完成双后。

独立父提交为 [Q181-K](../integration-q181-k/README.md) 的 `e2434433f66ab1dfdac90fa6b555b10899fe2333`。通过 [ParseGuardStartSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.ContactRelease.cs) 显式选择新入口。沿用 14 份源产品、相同角色所有者与固定 `system.zss`，检查点标识为 `Q183/C/GuardStart`。新字段在旧格式中默认省略。原来的站防释放入口和双击保护仍保留。正式名册、角色隐藏、资源与基础规则均未改，完整角色最终链接仍为 **0/5**。

## 原生与源规则

固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。授权京与古利查力度各占一次左右席，双方槽 1，种子 1，初始间距 120，气量 1000 和 0。两边均从开场步进。京先召唤 Helper，248 拍由 2020 命中。恢复后 494 拍同一指令气量不足，近身 205 在 496 拍命中。535 拍起京分别前走 0、9、10 拍，超距路线由对手后走 9 拍形成。古利查力度 589 拍按下，590 拍下加 X 选 400。拍号从 0 起，只用于对照按键与观测。运行时根据源 HitDef 的触发元素、AIR 各元素时长和当前姿态判定首次接触。

[原生探针](../../tools/Q183/native_start.py) 在原来的 [Q181 观测点](../../tools/Q181/native_contact.py) 增加物理后方向缓冲、BB 命令时长、计数、已完成步骤和命令缓冲。下表的前态和动画均取自 592 拍末。

| 京的按键 | 正文结束 → 防御检查后 | 接触结果 | 下一拍 |
|---|---|---|---|
| 591 按后，593 松 | 130 → 130 | 150，前态和动画 130 | 150 开始震动 |
| 592 首按后，593 松或保持至 610 松 | 0 → 120 | 150，前态和动画 120 | 改用 AIR 150 |
| 591 按后，592 松 | 140 → 140 | 150，前态和动画 140 | 改用 AIR 150 |
| 593 首按一拍，或始终不按后 | 0 → 0 | 5000，前态和动画 0 | 改用 AIR 5010，京扣 25 血、得 15 气，对手得 17 气 |
| 超距，592 按后，593 松 | 0 → 120 | 无重叠，120 时间 1 | 经 130 进 140，598 京回 0，603 对手回 0，无接触付款 |

1. 固定 `src/char.go` 第 12453–12500 行依次执行负状态、正状态、防御检查和 +1。首次同拍按后，京的常规 −1 已看到后键，0 的正文仍执行。防御距离、控制、站姿和手动后键条件满足后才进入 120。`data/common1.cns.zss` 第 271–287 行设置站姿动画 120。+1 和退出观测点均看到 120，时间 0，退出时 AnimTime 为 −1。此次没有在碰撞前转到 130。
2. `src/char.go` 第 12832–12835、11412–11444、13100–13106 行涉及更新防御标志、检查可防属性和站防命中转移。手动站防按住时，动作与更新后的防御标志均为真。实际触碰仍需原 AIR 框相交。前走 10 拍时 120 的重叠宽高单精度位型是 `4206db18 / 41a00000`，同样走位下未防御的 0 是 `4202db18 / 41a00000`。[碰撞代码](../../core/BattleCore/Combat/SourceActualNeutralProgram.Launch.cs) 直接选当前动作框，站防接触类型 2，普通命中类型 1，优先级 3。
3. [防御时钟](../../core/BattleCore/Combat/SourceCommonGuardContactProgram.cs) 按已核实的交接保留 120、130 或 140 到 150 时间 0。593 拍双方只结算一次，防住时削血 0，京得 7 气至 23，对手得 8 气至 171。602 拍仍处于 150 时间 10。603 拍转入 151，局部初速 −5.5，摩擦系数 0.85，拍末速度位型 `c095999a`。609 拍末为 `bfe1afb2`。直接命中时 603 拍进 5001，614 拍回 0，593 拍的后键有物理历史且不能改变已经成立的受击。
4. `data/system.zss` 第 23–36 行负责恢复控制时的 +1 重入。609 拍 X 未出拳，610 拍 X 由 +1 再评估 −1，611 拍 X 由常规 −1 选 200。前走 10 拍时分别于 612 或 613 命中，下一拍京得 16 气，对手扣 23 血并得 13 气。前走 0 或 9 拍的反击落空。636 拍双方均可操作。645 京再前走，680 京、735 古利查力度分别出拳，682、737 命中，763 双方回 0。

## 双后窗口

`src/input.go` 第 2566–2593、2671–2708 行先推进计数，再判本拍步骤，最后才处理到期。京的原始 BB 上限为 10。计时从首个有效按下算起。观测命令是否成立同时核对按键查询和剩余缓冲，避免只读取清理后的布尔标志。

| 首按、松开、重按 | 原生 | Core |
|---|---|---|
| 591、592、601 | 差 10，BB 成立，剩余缓冲 1 | 仍拒绝 |
| 591、592、602 | 600 计数 9，601 清空，602 新首步，BB 未成立 | 在 140 交接的这次硬直中接收 |
| 591、592、603 | 旧窗口已结束 | 原有合法路径 |
| 592、593、602 | 差 10，BB 成立，剩余缓冲 1 | 仍拒绝 |

新入口只在首次后键恰好持续一拍、接触时松开、从 140 转入站防受击且仍在同一硬直、没有重按历史时，允许从已证首步起算的第一个过期边界。输入采样与存档重算共用这条规则。其余双击、120 受击期间任意重按、空挥后继续按后、受击中连续按后均未开放。原生 BB 对照只用于证明拒绝边界，未把双后动作接入 Core。

## 验证

- 冻结 Q181 DLL 在 591 拍拒绝尚未按后而等待接触的操作，在 602 拍拒绝过期边界。两席均复现。新增负例还查出第 594 拍更改受击前态并重算摘要后曾可通过。现对 150、5000 核对接触来路，对 151、5001 核对实际震动态，同时覆盖 594 和 604 拍的篡改。
- 原生独立构建两次，各 16 条输入、双席 32 场、30,080 拍。每轮含 4 场 BB 拒绝对照。两轮归一化的 373,301 行逐行相同，SHA-256 均为 `21c6082fd80d405156b14d5f9ce68536d05a4fdafed3404e49652fea8f4e8c9e`。与 Q181 相同的 5 组双席输入去除新增 TAP 后，10 场原有观测逐行一致。Q177 产品以 Python 哈希种子 0、123 重新生成并与原产品逐字节一致。
- [RouteCheck](../../tools/Q175/RouteCheck/Program.cs) 根据[物理按键](../../tools/Q175/RouteCheck/ContactCase.cs) 调用 `BattleSimulation.ForActualMixedSession`、`BattleSession.StepExact`。每拍在独立实例中从步前检查点重算，并核对状态、事件、请求、结算写入和输入历史。原生日志只在测试侧比较。原生均从头运行，存档恢复仅在 Core 执行。
- 两轮 Core 各 14 条输入、双席 28 场、26,320 拍，每拍一次恢复。400 防住 22 场、直接命中 4 场、落空 2 场。22 场防住中，反击命中 14 场、反击落空 6 场、提前按 X 未出拳 2 场。130 次伤害支付含 Helper、近身拳和后续双方攻击。32 次原包 7000,11 缺图请求如实保留。两轮输出逐字节一致，SHA-256 为 `dafd6ff7a9b06e2bce95592d5170da3582bb91119beef0457922cbcc70ee3fc4`。

```text
Q183 steps=26320 restores=26320 payments=130 blocks=22 pushes=26 missing=32 draws=689868 negatives=4456 phases=948 keys=2800
```

每局上限仍为 940 拍、六次接触。检查包括提前、同拍、延后和未按后，两个能完成 BB 的重按边界，错配源产品、错用旧入口、改写防御资格、前态、AIR 时钟、方向间隔、支付和接触几何。到达六次接触后拒绝第七次尝试，所有场次拒绝第 940 拍的新输入。未验证任意距离、其他招式的同拍交接、自由蹲走、换边、墙边、KO 或换局。下一步可以从同拍进入 120 后松后、在硬直内按双后窗口之外的时刻重按开始，先确认原生是否只有后方向输入及是否仍有相同的控制恢复。

## 复跑

从仓库根运行。按 [Q181 私有环境说明](../integration-q181-k/README.md#复跑) 准备 Go、Python、.NET 8，以及干净引擎 E、授权原包目录 A、仓库外私有目录 P。P 中保留各阶段产品、原生基线和原输出。两份新原生目录必须尚不存在。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
python3 tools/Q183/native_start.py --archives "$A" --engine "$E" --out "$P/native183-0"
python3 tools/Q183/native_start.py --archives "$A" --engine "$E" --out "$P/native183-123" \
  --repeat "$P/native183-0" --previous "$P/native181-0"
for seed in 0 123
do
  PYTHONHASHSEED="$seed" python3 tools/Q177/low_product.py --engine "$E" --archives "$A" \
    --session "$P/session0.json" --peer "$P/peer.json" --out "$P/low183-$seed.json"
  cmp "$P/low183-$seed.json" "$P/low0.json"
  dotnet "$check" "$@" "$P/exit0.json" "$P/low183-$seed.json" --guard-start "$E/data/system.zss" \
    "$P/native183-$seed" > "$P/q183-$seed.txt"
  tail -1 "$P/q183-$seed.txt"
done
cmp "$P/q183-0.txt" "$P/q183-123.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --contact-release "$E/data/system.zss" "$P/native181-0" > "$P/q181-on183.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --standing "$E/data/system.zss" "$P/native180-0" > "$P/q180-on183.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --reversal "$E/data/system.zss" "$P/native179-0" > "$P/q179-on183.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --edges "$P/native178-0" > "$P/q178-on183.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" "$P/native177-0" > "$P/q177-on183.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/native176-0" > "$P/q176-on183.txt"
dotnet "$check" "$@" "$P/native175-0" > "$P/q175-on183.txt"
for version in 181 180 179 178 177 176 175
do
  cmp "$P/q$version-on183.txt" "$P/q$version-0.txt"
done
sha256sum "$P/q183-0.txt" "$P"/q1??-on183.txt
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 冻结门禁

以本次构建的 Core 重跑旧入口。历史原生轨迹沿用私有冻结版本，下列输出和对应基线逐字节相同。

| 入口 | 场数 | 拍数 | 输出 SHA-256 |
|---|---:|---:|---|
| Q181 | 26 | 24,440 | `d4f54971a7af7e70c5ac24e38682b5caeb8d82cdf08553196a2f6018faa5656b` |
| Q180 | 30 | 28,200 | `80570b4732110c1927bc8b7e88c5a7ef2ee514942c9f3f9b06a88c6cf39da87d` |
| Q179 | 18 | 16,920 | `a7ad981981edbb6e5a2e75e7757032658758b4b35390eceafcc6f661504e9b22` |
| Q178 | 30 | 28,200 | `3bbe4ff6604717f6d5c805db7ea4ade238d664a994fff3214c4d863d9a21bdc1` |
| Q177 | 16 | 15,040 | `2afac8029373ee18307b2b9a015617d3f70deb592fd0246077ede61a27fc6775` |
| Q176 | 14 | 13,160 | `25cd3b9711ae466d95fc2419fef12220220231068d86a639adcac59b86c2c94f` |
| Q175 | 18 | 16,920 | `437808a72c2d3631504ab35844536e9fd15781980e90a3403eae1077d129d411` |

另有 23 份历史输出逐字节一致，覆盖 Q174、Q173、Q172、Q171、Q170、Q169、Q168、Q138、Q137、Q133、Q129、Q127、Q124（Terry 样本 0）、Q63、Q57 和八份兼容摘要。复跑命令见 [Q174](../integration-q174-k/README.md#私有环境复跑) 与 [Q173](../integration-q173-k/README.md#私有环境复跑)。Q174 的 3,040 拍输出 SHA-256 为 `1093e248768d07b623e0aa88fcc72cdf5d13fc85d5856d965c97812ec523a10f`，默认 1,280 拍摘要为 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 通过 82 项。未运行全仓套件。构建保留原有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。
