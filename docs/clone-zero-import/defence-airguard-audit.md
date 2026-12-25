# 假零原版审计 · 生命分档和空中防御

**首击按碰撞时的防御结算。** 假零站立时即使只剩 925 点生命，56 点的近弱拳仍扣 56。进入受击态后才使用生命分档。连续两拳把 1050 打到 994、再到 940，第二拳扣 54。**普通跳跃、自身 HitPause 和对方造成的全局冻结期间都禁用空防。** 三者的清除和重写顺序不同。

本报告以 KOFWingPH 的 `codex/clone-zero-import` 分支 `1ad2c2611138bc5d16c8f8db3eaf4dc1a23ae77d` 为基线，仅核查原版。下文的引擎行号都指向 [Ikemen-GO 5dac5caf 原树](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src)，未计入插桩新增行。角色行号按授权包原文件的物理行计。

| 证据 | 内容和边界 |
|---|---|
| 角色与引擎源码 | [R17 清单](../r17/sources/clone-zero-2000.json)中的 45 个成员逐项核对通过。整包 SHA-256 为 `1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4`，按 R19T 规则重算的 `rawSourceHash` 与[既有记录](native-probe.json#L1-L12)一致。另供的 `czero.zip` 中 7 个脚本也逐个相符。 |
| 本轮实机 | [逐帧 CSV](defence-airguard-native.csv)和[场景索引、哈希、边界比较](defence-airguard-manifest.json)。指定提交的 Windows 引擎加 R19T 和独立观测补丁。单独的 `audit.def` 仅省去 `Zero2k0Boss.def` L16、L18–30 的 SFF、SND 和 ACT 引用。原 DEF 保留，CNS、CMD、AIR、BossAI 全部原字节。空白场景和对照角色由本次工具提供。 |
| 原包历史实机 | [12 个场景的归档帧](defence-airguard-frames.csv)取自基线 `native-probe.json`。旧版摘要只保留一部分采样，原始 NDJSON 未随仓库提供。它独立佐证状态与扣血，不能单独证明标志位或暂停中的重写。 |

**读帧约定。** f0 为各场景首个 `RoundState=2` 的 `before-command`，f 后是相对帧号。以下未注明时均指本轮测量。`st/mt/ctrl/back/nag/guard` 在本帧状态执行后、防御判定刚完成时取样。`life/hp/sh/pm/sm` 是帧首，`lifeEnd/stEnd` 是帧末。碰撞 `damage` 是写入待扣伤害的增量，`paid` 是当帧实际扣除。输入按物理方向，P2 面向左时 `right` 即后。区间均含两端。

## 1. State -2 的完整分档

**脚本。** `Zero2k0Boss.def` L9–15 的 St1 指向 `Zero2k0_-2.cns`，后者 L2 定义 State -2。`Zero2k0.cns` L2–7 给出生命 1500、攻击和防御基数均 100、倒地防御加成 75。下列 11 个控制器按源序执行。第一个 `trigger1=1` 总写 1，其后十个只判断绝对 `Life` 的闭区间，满足者覆盖前值。没有按百分比换算，也没有另外要求受击、可控、地面、模式或 `RoundState=2`。前面的开场切换 L18–49 和引擎是否运行该控制器仍有影响。L51–54 的回合条件只属于 `NoBarDisplay`。

**边界实测。** `edge_N` 令 P2 初始生命为 N+1。原创 P1 于 f5 按 `b` 一帧打 1 点，f6 入账，f7 用 N 写入。N 非零时 f14 按 `x` 一帧，以原始 56 点追击，f15 实扣。下表 `fd` 取 f7 的实测值，显示到小数点后九位。最后一列按区间低端、高端排列，已含生命上限。“静态 56 未封顶”列由模型计算，实扣列来自引擎。

| `Zero2k0_-2.cns` | 实际采用的 Life | value | H 态 fd | 静态 56 未封顶 | 实测生命 → 实扣 |
|---|---|---:|---:|---:|---|
| L86–89 | 无条件底值，0 或 ≥1000 保留 | 1.00 | 1 | 56 | 0 → 无追击，1000 → 56 |
| L91–94 | 888–999 | 0.96 | 1.041666746 | 54 | 888 → 54，999 → 54 |
| L96–99 | 777–887 | 0.92 | 1.086956501 | 52 | 777 → 52，887 → 52 |
| L101–104 | 666–776 | 0.88 | 1.136363626 | 49 | 666 → 49，776 → 49 |
| L106–109 | 555–665 | 0.84 | 1.190476179 | 47 | 555 → 47，665 → 47 |
| L111–114 | 444–554 | 0.80 | 1.25 | 45 | 444 → 45，554 → 45 |
| L116–119 | 333–443 | 0.68 | 1.470588207 | 38 | 333 → 38，443 → 38 |
| L121–124 | 222–332 | 0.64 | 1.5625 | 36 | 222 → 36，332 → 36 |
| L126–129 | 111–221 | 0.52 | 1.923076987 | 29 | 111 → 29，221 → 29 |
| L131–134 | 10–110 | 0.48 | 2.083333492 | 27 | 10 → 10，110 → 27 |
| L136–139 | 1–9 | 0.24 | 4.166666985 | 13 | 1 → 1，9 → 9 |

[基线能力表 L23](BLOCKED_CAPABILITIES.md#L23) 截至 L136，漏掉了末档的实际条件和值。原包还有两处同名控制器，分别是 `Zero2k0_common.cns` L1362–1371、L1482–1491 的 5001、5011 在 `HitOver` 时写 1 并恢复到 0、11。它们解释了 13 个控制器的总数和恢复帧的额外写入。

### 倍率和取整的源码依据

- `Zero2k0Boss.def` L4 的 MugenVersion 无值，未声明 IkemenVersion。[compiler.go L8540–8549](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L8540-L8549)、[common.go L931–965](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/common.go#L931-L965) 和 `char.go` L4086–4092 决定兼容分支。实机读到 `mugenVer=[0,5]`、`ikemenVer=[0,0,0]`。这些控制器都省略了 `onHit`、`mulType` 和 `ignorehitpause`。
- [bytecode.go L11746–11782](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L11746-L11782) 与 [char.go L12924–12938](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12924-L12938) 给出默认 `onHit=true, mulType=0`。`cd = float32(1 / float32(value))` 是保存的防御系数。此处只有 `MoveType=H` 才把 cd 计入 `fd`，其他状态按 1。`fd` 为防御基数乘有效系数、超暂停系数和倒地系数再除以 100，运算用 float32，最后转 float64。不能以旧摘要三位小数反算。
- [char.go L11903–11946](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L11903-L11946) 区分命中伤害和防御削血。[L8910–8938](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L8910-L8938) 的普通正伤害先算 `raw × (attack / fd)`。零伤害或零攻击倍率返回 0，正数不足 1 提至 1，启用上限时最多扣剩余生命，禁止击杀且生命为正时至少留 1。最后 `math.Round` 就近取整，正半数向上。原招 `HitDef` 内的 `Ceil` 属于更早的基础伤害计算，见 `Zero2k0.cns` L342–360、431–449、609–627。
- `char.go` L4026–4040 在新回合初始化 cd=1。退出 H 态通常重置额外防御，见 `char.go` L12581–12610。L12886–12891 在 5070 或 5100 首个有效时刻增加倒地防御。`special260_ko` 的 f38 实测 `fallDef=1.75`，此时生命为 0，`cd=1`。该 1.75 来自倒地，不能归到低生命分档。

### 碰撞、扣血和跨档是三个时间点

[system.go L2902–2926](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2902-L2926) 和 [char.go L14003–14026](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L14003-L14026) 给出一帧的顺序。先采输入并准备，执行负状态和当前状态，再消耗已有的 `ghv.damage`，更新 fd，碰撞产生下一笔待扣伤害，随后切受击态。`char.go` L12434–12469、L12549–12554、L13070–13112 分别对应状态、扣血和切态。`-2` 读到的是本次扣血前的生命。冻结、保持状态等例外要看实际执行路径。

`defense_5a_chain` 使用两名假零，P2 初始 1050，P1 在 f5–6、f14–15 分别按 `x`。以下是[新日志 L257–301](defence-airguard-native.csv#L257-L301) 的 P2 行。

| f | 本帧状态 → 帧末 | 帧首 → 帧末生命 | 按顺序写入的 value | fd | 证据 |
|---:|---|---|---|---:|---|
| 8 | 0 → 5000 | 1050 → 1050 | 1 | 1 | 205 首次碰撞，待扣 56 |
| 9 | 5000 | 1050 → 994 | 1 | 1 | 实扣 56，本帧 -2 已读过 1050 |
| 10 | 5001 | 994 → 994 | 1、0.96 | 1.041667 | 新档首次用于 fd |
| 17 | 5001 → 5000 | 994 → 994 | 1、0.96 | 1.041667 | 200 再碰撞，56 折为 54 |
| 18 | 5000 | 994 → 940 | 1、0.96 | 1.041667 | 实扣 54 |
| 29 | 0 | 940 → 940 | 1、0.96、当前状态写 1 | 1 | 5001 恢复时清回 1 |
| 30 | 0 | 940 → 940 | 1、0.96 | 1 | cd 回到 1.041667，非 H 态不计入 fd |

**相邻帧追击。** 原创对手在 f5 用 `x` 打 56，P2 初始 1050。第二击 `a` 的原始伤害为 13。[`cross_1` L5107–5113](defence-airguard-native.csv#L5107-L5113) 于 f6 追击，这时已经是 H 态，刚实扣 56，但 fd 仍为 1，追击扣 13，最终 981。[`cross_2` L5341–5349](defence-airguard-native.csv#L5341-L5349) 改到 f7 追击，fd 已切档，扣 12，最终 982。这组只改变一帧间距。

| 本轮场景和日志行 | 输入与初值 | 测量结果 |
|---|---|---|
| `hit_205` L23–49 | P2 925，P1 `x` f5–6 | f8 碰撞时 cd≈1.041667、fd=1，扣 56。f9 以旧生命选档，生命到 869。f10 才用 0.92。f20 当前状态写 1，f21 恢复低血 cd，fd 仍为 1。 |
| `counter_5c_near` L474–707 | P2 1050，`down+y` f4–5，P1 `y` f5–6 | f11 碰撞，f12 在 5010 扣 125 到 925，f13 新档生效。f74 从 5011 恢复到 11，当前状态写 1。 |
| `counter_2c` L708–941 | P2 1050，x 坐标 14，`y` f4–5，P1 `down+y` f5–6 | f18 碰撞，f19 在 5000 扣 125，f20 新档生效。f81 从 5001 恢复。410 的 HitDef 见 `Zero2k0.cns` L1646–1664。 |
| `special260_ko` L1644–1877 | P2 100，P1 `right+x` f5–6 | f24 站立时 cd≈2.083333、fd=1，原始 125 封顶 100。f25 以旧生命写 0.48 并扣到 0，f26 只写 1。260 见 `Zero2k0.cns` L1369–1386。 |
| `round_down` L4189、`round_half` L4405 | 前者同 `cross_2` 但追击推迟到 f14。后者 P2 1500，P1 `c` f5，攻击倍率 0.5 | 13 ÷ 1.041666746… ≈ 12.48，实扣 12。13 × 0.5 = 6.5，实扣 7。结合 56 → 54，能区分向上取整、截断与就近取整。 |
| `min_damage` L4657、`low_light` L4891 | P2 10，P1 `b` f5 打到 9，f14 分别按 `b` 或 `a` | fd≈4.166667 时原始 1 仍扣 1，原始 13 扣 3。由此可见末档在非致死伤害上也生效。 |

### 地面防御和削血

`Zero2k0_common.cns` L940–954、998–1002、1062–1076、1115–1119 的 150–153 都是 H 态。`Zero2k0_-2.cns` L665–670 另有 `var(13)` 模式下的防御回血，下面均在普通模式。仅有 `guard=1` 不会把非 H 态切到低血 fd。

- `block_215` L942–1175。P2 925，从 f10 持续 `right`，P1 在 f5–6 按 `y`。f11 防住，`result=2`、原始削血和实扣均 0。f12–41 的 150、f42–58 的 151 均有 fd≈1.041667，f59 进入 140 后 fd=1。指令排程至 f129，此轮实际采到 f116。
- [`chip_chain` L3943–3953](defence-airguard-native.csv#L3943-L3953)。P2 925，`right` f4–39，原创 P1 在 f8、f12 各按 `x` 一帧。两次均 `result=2`，第一次在 20，fd=1，削血 13。第二次在 150，`sh=1`，fd≈1.041667，削血 12。f9、f13 分别实扣，生命 925 → 912 → 900。
- [`chip_recovered` L3709–3729](defence-airguard-native.csv#L3709-L3729)。同样输入，只把第二击延到 f17，此时已回到 20，两次各扣 13，最终 899。初版场景用这个间隔验收防御硬直内追击，门禁指出第二击已恢复。该次失败记录未计入最终结果，修正后两种间隔分别采集。

## 2. NoAirGuard 的设置、清除和空防尝试

**源码。** `Zero2k0_-2.cns` L56–60 为 `AssertSpecial`、`trigger1=1`、`flag=NoAirGuard`、`ignorehitpause=1`。没有跳跃、生命、控制权或回合限制。L62–66 是另一条 `NoJuggleCheck`。`compiler_functions.go` L149–150、`bytecode.go` L5555–5572、`char.go` L5184–5194 将它作为角色本地标志设置。与全局 `GSF` 的清理无关。

[char.go L12358–12372](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12358-L12372) 在正常准备阶段只保留 `runfirst/runlast`，随后 -2 重写。第一次观测到的执行为 `hit_205` 绝对帧 0，`nagBefore=0`、`resets=0`、`airWrites=-2:1`、`nag=1`，开场尚未可控。绝对帧 1 已是清除后重写。见[新日志 L2–5](defence-airguard-native.csv#L2-L5)。普通帧防御判定看见的值连续为 1，帧内有一次短暂的 0。

[char.go L12472–12495](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12472-L12495) 先清 `SCF_guard`，检查可控或 52 且处于 I 态，或处于已有防御状态，再看后方向 `Bb>0` 或自动防御。空中分支还要求 `!ASF_noairguard`。这一步在全局冻结分支之外。L12832–12835 还可能给已有防御态补回 guard，所以同时记录 `guardUpdated`。碰撞处 [L11410–11446](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L11410-L11446) 再检查不可防、已有命中、攻击方向标志和致死削血等条件，L13100–13112 空防成功进入 154。假零自己的 `Zero2k0_common.cns` L1173–1181 会在 154 的 Time=0 返回 50，不能仅以没有持续的 154 作结论。

**为什么需要对照。** `compiler.go` L1438–1445 的 `M` 只含高、低两种地防，空防须带 `A`。原版 205、260、600 的 `guardflag` 分别为 M、H、H，见 `Zero2k0.cns` L440、1377、1903。`hitflag` 允许命中空中目标，不能替代 `guardflag`。本轮使用[原创攻击 L69–95](../../tools/CloneZero/probe/guard_control/control.cns#L69-L95)，`hitflag=MA`、`guardflag=MA`、非不可防、命中 56、削血 13。正对照是没有该标志的测试角色，固定高度 -45，与假零共用攻击和按键。二者碰撞均实际发生。

**普通垂直跳。** `high_jump` L1410–1643 只按 P1 `up` f5–12，无跑步或左右方向。`Zero2k0_common.cns` L209–214、235–286、499–502、545–548、562–566 定义起跳和落地。防御判断时 f5–9 为 40，f10–42 为可控的 50，f42 帧末进入 52，f47 已回到 0。普通帧每次都清除、重写，落地后也继续写。

**空防尝试。** 以下 P2 初始 925，`up` f5–12，除中立组外均从 f13 到 f48 持续 `right`。原创 P1 在 f18 按 `x` 一帧，落地组改在 f44。表中各次均 `guardA=1`、`unguardable=0`、`auto=0`。

| 新日志中的接触行 | P2 在防御判断处 | nag / guard | 实际碰撞 |
|---|---|---|---|
| `air_neutral` L3027 | 假零，50，A，可控，未按后 | 1 / 0 | 命中，5020，扣 56 |
| `air_back` L3261 | 假零，50，A，可控，后 6 帧 | 1 / 0 | 命中，5020，扣 56 |
| `air_control` L2617 | 对照，50，A，可控，后 6 帧 | 0 / 1 | 防住，154，削血 13 |
| `landing_guard` L3543–3547 | 假零，f42 空中，f43 落地 52，f44 站立 20 | 1 / 0 → 1 / 1 | 地面防住，150，削血 13 |

## 3. HitPause、Pause 与 SuperPause

下表描述这只 WinMUGEN 角色的实际路径。`hp` 表示本角色自己的 `hitPauseTime`，`sh` 为 `GetHitVar` 的受击震动计时。`frozen` 为角色级 `pauseBool`。若同时满足全局冻结和自己的 HitPause，以全局冻结行解释。

[清单中的 `cloneZeroFrames`](defence-airguard-manifest.json) 汇总 f0 起的 7,371 个假零本体帧，排除对照角色、Helper 和开场附录。按冻结、hp、sh、其余的优先级互斥计数，分别为 74、160、445、6,692 帧。7,371 帧在防御判定时全部 `nag=1`，空中 `guardUpdated=1` 共 0 帧。冻结组 0 帧重写，hp 组 160 帧仅重写禁空防，其余 7,137 帧均清除并重新执行两类控制器。

| 条件 | 准备时 NoAirGuard | -2 再写 NoAirGuard | -2 再写 DefenceMulSet | 实测可见值 |
|---|---|---|---|---|
| 正常运行，包括仅有 sh | 清掉 | 是 | 是 | 防御判定前 nag=1，cd 按生命重选 |
| hp > 0，未全局冻结 | 保留 | 是 | 否 | nag=1，cd 沿用，fd 仍受 H 限制 |
| 该角色被 Pause 或 SuperPause 冻结 | 保留 | 否 | 否 | nag 和 cd 沿用进入冻结前的值，未出现新写入 |
| 计时器仍有效，角色有可动时间且 hp=0 | 清掉 | 是 | 是 | 同正常运行 |
| 解除冻结的首个正常帧 | 清掉 | 是 | 是 | 同正常运行，无一帧空防窗口 |

**自己的 HitPause。** [bytecode.go L5056–5074](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L5056-L5074)、L5199–5207 和 `compiler.go` L7293–7296 给出默认跳过与 `ignorehitpause` 例外。[char.go L9530–9531](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L9530-L9531) 用自己的 hp 判断。受击方的 sh 来自 L11653、11674，L12581–12589 递减，L13070–13078 进入正常受击路径时自己的 hp 归零。L14223–14226、14306–14320 和 L13150–13153 解释为何本角色的攻击停顿 11 在下一帧首读到 10。

- `hit_600`、[`hit_600_back` L1910–1934](defence-airguard-native.csv#L1910-L1934)。P1、P2 均 925。P1 `up` f5–12、`x` f13–14，后者加 `left` f17–28。`Zero2k0.cns` L1894–1912 的 600 在 f16 命中。f17–26 攻击方停在空中 y=-50.05，hp 从 10 到 1，后方向从 1 到 10。每帧 `nagPrepared=1`、`resets=0`，仍见 `airWrites=-2:1`。没有防御倍率写入，cd≈1.041667、fd=1。f27 恢复清除与两种写入。攻击中 `ctrl=0`，这里证明的是标志持续，空防因果由上面的可控对照验证。
- 同次 f17，P2 的 hp=0、sh=11，正常清除并重写。`counter_5c_near` 的 f12 是 P1 hp=43、P2 hp=0 且 sh=44。`block_215` 的 f12 是 P1 hp=31、P2 hp=0 且 sh=30。不能把双方的停顿合并判断。

**全局暂停。** [system.go L2871–2902](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2871-L2902) 先减已有计时，再接收缓冲，SuperPause 优先。[char.go L12220–12236](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12220-L12236)、L12331–12372、L12434–12481 按各自 `sm/pm` 判断冻结，跳过清理和 -2，仍执行 guard 判定。L9404–9462、L12924–12938 控制可动时间和超暂停防御。`p2defmul` 缓冲只在已处于 H 时计入，随后清空。下面 SuperPause 均指定 1，未用实机外推非 1 的效果。**[L11886–11891](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L11886-L11891) 会在暂停中命中后按 sh 给受击方可动时间**，因此全局计时尚未结束时角色就可能恢复执行。

### 原角色自己的暂停

| 场景和按键 | 源码 | 观测 |
|---|---|---|
| `guard_cancel_pause` L2112–2345。双方 925，P2 能量 1000。P1 `y` f5–6，P2 `right` f10–21，叠加 `y+b` f14–15 | `Zero2k0.cmd` L353–359、815–823。`Zero2k0.cns` L1194、1231–1235 是 255 的 Time=0 Pause，时间和可动时间均为 10。控制器标签虽写 -2，归属由 Statedef 决定，见 `compiler.go` L7189–7255 | f14 P2 进 255，f15–24 计时 10→1。P2 可以行动。P1 在 f15–22 冻结，hp 停在 28，既不重写 nag 也不写倍率。f22 收到 0 伤害反击进入 231。f23 尚余 2，P1 的 pm=11、hp=0，恢复写入，H 态 fd≈1.041667。 |
| `mode_superpause` L2346–2579。P1 能量 3000，`x+a+y` f5–6。P2 925，x 坐标 70，`up` f10–17，`right` f18–57 | `Zero2k0.cmd` L327–330、731–739。`Zero2k0.cns` L2937–2944、2977–2984 的 900 在 AnimElem=11 发出 SuperPause，时间和可动时间均为 18 | P1 在计时期间可动。P2 f25–42 冻结于 50、tm=10、y=-63.25，后方向从 8 到 25，ctrl=1。无清除、无两类写入，nag=1、guard=0、cd≈1.041667、fd=1。f43 重新清除和写入。 |

### 可控暂停对照

[原创对手 CMD L31–54](../../tools/CloneZero/probe/guard_control/control.cmd#L31-L54) 以 `y` 调 Pause，`z` 调 SuperPause，两者时间和自身可动时间均为 8。下列每组都实际跑了两种，具体场景名以后缀 `_pause` 或 `_superpause` 区分。先看角色是否冻结，再看该帧是否有写入。

| 场景前缀和输入 | 两种计时器下的共同结果 |
|---|---|
| `air_hold`。P2 同 `air_back`，P1 f15 发暂停，不攻击 | f16–23 P2 冻结在 50、tm=6、y=-44.55。ctrl=1，后方向 4→11，nag=1、guard=0。f24 正常清除、重写。 |
| `air_contact` 与 `air_control`。上述输入再加 P1 f18 `x` | f18 剩 6，冻结中后方向 6 帧。假零两次都被命中，进入 5020，56 点。正对照两次都防住，进入 154，13 点。接触行分别为 L6245、7591 和 L5601、6947。假零 f19–22 获 4 帧可动，f19 扣到 869，f20 切到 0.92，f23 再冻 1 帧，f24 解除。 |
| `hurt`。P2 1050，P1 f5 `x`，f8 发暂停，f20 再 `x` | f6 扣到 994，f7 切入 0.96。f9–16 冻在 5000、sh=1、fd≈1.041667，停止重写。f17 恢复，f20 追击折为 54，f21 实扣。 |
| `hurt_contact`。只把上组第二击提前至 f11 | f11 冻结中仍使用已生效的 fd≈1.041667，56 折为 54，见 L6699、8045。f12–15 获 4 帧可动，f12 扣到 940，f16 再冻 1 帧。 |

## 4. 历史原包记录如何对照

[归档 CSV](defence-airguard-frames.csv) 有 572 行数据。469 行带 `samples`，其余 103 行只展开有证据的状态区间、转换或事件。`sources` 中 R 表示状态区间，S 为帧首采样，P 为保留的 `perFrame`，1、2 是对应玩家的状态转换，D 是生命变化，G 为防御事件。空白为未记录，`p1Plan/p2Plan` 按原排程展开，旧资料没有逐键采样事件。所有旧例的 f0 都是绝对帧 123。

旧工具 [native_compare.py L527–534](../../tools/CloneZero/native_compare.py#L527-L534)、[L642–697](../../tools/CloneZero/native_compare.py#L642-L697) 只用 `before-command` 归纳伤害。其 `sourceFrame` 是可见掉血的前一行，**不能直接当成碰撞帧**。例如双拳历史 f9、f18 为受击状态首次可见，f10、f19 为生命下降首次可见。新探针直接读到碰撞 f8、f17 和入账 f9、f18。L723–731 的 `p2DefenseAfter` 另取稍晚的帧，可能错过 KO 时只持续一帧的 fd。

| 旧 CSV 行 | 场景及 `native-probe.json` 起始行 | 旧资料直接支持的事实 |
|---|---|---|
| 2–54 | `hit_205` L94471、`defense_5a_chain` L82843 | 原包满血 f10 从 1500 降到 1444。双拳 1050 → 994 → 940，f11 可见 fd=1.042，f30 恢复为 1。 |
| 55–215 | `counter_5c_near` L76084、`counter_2c` L69706 | P2 从 1050 到 925，分别在 f13、f20 看到扣血，f14、f21 看到 fd=1.042。近身组 f75 cd=fd=1，f76 cd=1.042、fd=1。 |
| 216–381 | `block_205` L8340、`block_215` L14624、`special265_from_5c_block` L207912 | P2 `right` 分别从 f7、f10、f10 起。第三例 P1 `y` f5–6、`right+x` f13–14，f12 和 f57 都进入 150。三例均无扣血，无法据此确定非零削血的取整。 |
| 382–470 | `high_jump` L92314、`hit_600` L113892 | 跳跃在 f11 可见 50，f43 可见 52。跳攻 f17–26 的攻击方 hp 从 10 到 1。 |
| 471–530 | `air_normal_cancel_gate` L14、`special260_air_hit` L129275 | P2 仅 `up` f5 或 f19–26，分别 f12、f25 进入 5020。未按后，不能当空防失败对照。 |
| 531–573 | `special260_ko` L173033 | f25 生命 100、cd=2.083、fd=1。f26 生命 0、fd=2.083，f27 fd=1，f39 fd=1.75。 |

## 5. 数据字典与复现

**记录范围。** 55 个有效场景，每场 240 个连续引擎帧，种子 1337。P1 初始 x 坐标为 -70，P2 默认 x 坐标为 -30，双方 y=0，生命和能量覆盖值见[清单](defence-airguard-manifest.json)。R19T 在首个 RS2 帧设置初始生命，禁用 -3 的 AI 执行，按采样点注入输入，未强制切换角色状态。观测补丁不改变战斗决策。三组纯对照的 f0=35，其他场景 f0=123。新 CSV 保存 f0 至绝对帧 239 的全部双方记录，另保留 `hit_205` 绝对帧 0、1。共 13,402 个角色帧，行号含标题。原始 NDJSON、控制台输出和编译产物留在本地 `build/`，清单保存每份原始记录的 SHA-256。

- [观测补丁 L7–55](../../tools/CloneZero/probe/defence_airguard.patch#L7-L55) 记录角色写入、实际清除、guard 判断、碰撞、入账和按键。`input` 是在输入函数中实际返回的按键集合，逐帧与排程核对。`-` 表示中立，`rightby` 表示 `right+b+y`。`back` 由引擎方向缓冲读取，正值为按住帧数。布尔量 1 为真，0 为假。
- `nagBefore/nagPrepared/nag` 分别在输入前、准备后、guard 判断后。`resets` 仅统计从置位到清除。`airWrites/defWrites` 按执行顺序记录`阶段号:值`，`-2` 为负状态，`0` 为当前状态，竖线分隔同帧多次写入，空白表示没有写入。`mulType` 取最后一次写入，`onHit` 为保存的延迟生效开关。`guardUpdated/cd/fd/fallDef/superDef` 在 charUpdate 后采样。
- `guardA/unguardable/canGuard` 读取攻击和碰撞条件。`result` 的 1 为命中，2 为防住。`raw` 取该结果对应的原始伤害或削血，`fdAtContact` 为结算当刻的完整防御值。没有接触时这些字段留空，零伤害接触则明确为 0。`paid` 取实际生命变化事件，未入账时留空。
- [采集工具](../../tools/CloneZero/defence_native.py)按场景检查接触、冻结、解除、追击和空中后方向等前提。[导出工具](../../tools/CloneZero/defence_export.py)重新打开原始数据，核对哈希、双方根角色、时序、输入、版本、阶段和场景覆盖。只接受同一引擎及对照文件的成功记录。清单 `edges` 同时列实测和静态值，22 个边界比较均相符。

**本轮环境。** Win64，Go 1.27.5，预装的 LLVM-MinGW UCRT，SDL2 2.32.10，FFmpeg 7.1.1 shared，libxmp 4.7.4。`Ikemen_CZ.exe` SHA-256 为 `49440c66a9398ce278fd8a56eaf26b2e1de35c02443a091ad9cb46a1e63a70ef`。本轮采用空白界面、空白舞台和引擎自带调试字体，禁声，隐藏窗口。缺少精灵的警告符合无素材入口，角色 AIR 碰撞实测可用。原脚本部分非本轮招式存在参数警告，未改动。仅对本报告所列输入与机制作判断，不据此验收画面、声音、AI、其他超杀或移植进度。

**复现命令。** 从项目根目录运行，使用 Python 3.11 或更新版本。`build/ikemen-clean` 代表指定提交的干净、LF 换行的临时检出，保留上游 `data`、`external`、`font`、`src`。编译段需已配好 Go、CGO、pkg-config 和对应开发库。Windows 运行时 DLL 放在该临时目录的 `lib` 内。输出使用新目录以免覆盖先前证据。

```powershell
$package = 'V1.3克隆Zero（2000版）.zip'
python -B tools/CloneZero/defence_evidence.py --package $package
python -B tools/CloneZero/defence_evidence.py --source $package
python -B tools/CloneZero/defence_evidence.py --baseline build/old-frames.csv
python -B tools/CloneZero/defence_native.py --plan --source $package
python -B tools/CloneZero/defence_native.py --prepare build/ikemen-clean
Push-Location build/ikemen-clean
go build -mod=readonly -trimpath -buildvcs=false -ldflags '-s -w -X main.Version=5dac5ca-cz' -o Ikemen_CZ.exe ./src
Pop-Location
$env:Path = (Resolve-Path build/ikemen-clean/lib).Path + ';' + $env:Path
python -B tools/CloneZero/defence_native.py --run build/ikemen-clean --assetless --source $package --output build/audit-run
python -B tools/CloneZero/defence_export.py --source $package --output build/audit-export build/audit-run
```

可用 `--only air_control air_neutral air_back` 缩小单次采集。导出全表需要完整矩阵，可传多个互补的目录。本轮导出用 `build/cz-data` 和 `build/cz-extra`，无效记录由覆盖检查排除。旧摘要与新日志的输入证据级别不同，请分别引用。
