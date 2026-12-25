# 固定版调度和变量语义

[审计结论](README.md) · [逐状态路径](ROUTES.md) · [复跑与读表](METHOD.md) · [原创夹具](../../tools/R19E/root_schedule/fixture/)

以下源码行号均指 [Ikemen-GO 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0)。实测来自同一提交加观测点的独立构建。所有对局都有引擎自带公共脚本。换用其他系统脚本、版本或运行时不能直接套用恢复帧结论。

## 一帧内各阶段

| 时机 | 静态核查 | 对照证据 |
|---|---|---|
| 帧入口 | [system.go 2829–2926](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2829-L2926) 推进回合。角色动作、角色更新、碰撞与全局 tick 有不同门槛。[char.go 14003–14027](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L14003-L14027) 先排序，再统一采样命令、准备、依次执行、收尾。新 Helper 可加入本次动作循环 | 控制器看到的接触、停顿与帧末值分列。`T-buffer` 的跨对象写入必须按事件序号看 |
| 命令 | [char.go 13861–13944](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L13861-L13944) 处理朝向和输入等待、复位、HP 与暂停结束缓冲。普通本地输入的采样点在 [input.go 2806–2830](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/input.go#L2806-L2830) | `*-pause` 的 t10 即便冻结也有 `x` 缓冲。`*-late` 的 t14 有 2 帧预算 |
| 准备动作 | [char.go 12220–12278](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12220-L12278) 根据 SuperPause、Pause 和可动余量形成 `pauseBool`，处理防御、跳跃、蹲下、起身和行走等内建入口 | `T-down` t15 的 11→12 在负状态之前，`T-dash` t12 的 20 也是过渡状态 |
| 负状态 | [char.go 12434–12469](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12434-L12469) 先运行存在的 −4。未整人冻结时依次检查 −3、−2、−1。−3 要求当前状态代码属自己且为玩家类型或 keyctrl[2]，−2 要求玩家类型或 keyctrl[1]，−1 要求自有代码且 keyctrl[0]。每一层重新读归属 | `F-foreign`、`Z-foreign` 在对方代码 780 中只有 −2 通过。`F-own` 同一时刻三层都通过。`Ctrl=0` 不会直接禁掉整层 −1 |
| 选态和初始化 | [char.go 6817–6826、6890–6927](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6817-L6927) 先改编号、前态和时间并挂起初始化。[6958–7010](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6958-L7010) 在允许时初始化。当前态内可立即继续执行新态。显式 ctrl 在选态前就能改变 | `F-order` t8 先选 703，−1 看到编号 703、Time=0、待初始化，再选 704。只有 704 初始化。`T-air-x` t49 的 52 已初始化并执行，同帧又进入 53 |
| 末段与重入 | [char.go 12472–12533](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12472-L12533) 复查防御，运行 +1（内部键 −10），有挂起变化时还可能再次运行当前块，再处理物理落地和 Time。−4 和 +1 的调用在 `!pauseBool` 外，各自仍有条件 | `F-clock` 整人冻结时路径仅 `-4\|-10`。`F-order` t18 出现两次待初始化的 705 块调用。进入块不保证控制器已经运行 |
| 反击 | [data/system.zss 23–36](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/data/system.zss#L23-L36) 在非 Helper、PauseTime 为 0、非借态、非 RunState、Time=0、可控、MoveType=I、此前失控并被击中的条件下再次调用 −1，然后刷新标记。[char.go 7039–7073](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L7039-L7073) 保存并恢复嵌套执行上下文 | 五个 `*-hurt` 在 t29 都有两次 −1，中间经过 5001→0 和 +1。`F-foreign` t17 是在 +1 中才有该帧第一次 −1 |

**选态会截断本块的后续控制器。** [bytecode.go 5192–5215](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L5192-L5215) 和 [16932–16981](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L16932-L16981) 区分 StateDef 初始化、当前态持久计数和负状态块。截断的边界是本次块执行，后续阶段仍按各自门槛运行。`F-order` t15 同时匹配两个命令，先选 701，后面的 702 未被访问。t32 单独按 `y` 可选 702。`T-repeat` 同编号再次选态也会重启时间线。

## 编译顺序和表达式

* [compiler.go 8551–8563、8736–8767](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L8551-L8563) 与 [common.go 1768–1779](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/common.go#L1768-L1779) 给出文件键的自然排序。依次装入 ST 系列、CMD、STCOMMON、公共状态。实际顺序在 [sources.csv](evidence/sources.csv)。[compiler.go 7141–7170](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L7141-L7170) 在文件缺失时尝试附加 `.zss`。
* [compiler.go 7208–7235、7465–7501](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L7208-L7235) 对文件内重号、已有负态、常真块展开与最终替换分开处理。MUGEN 角色文件使用 `negoverride=true`。古力查力度的 ST、ST1 是同一成员，编译调用两次，接受的 −2 和 −3 各一份。[order.csv](evidence/order.csv) 按最终接受的 CNS 控制器排序，不按标题里手写的状态号归类。
* [compiler.go 7279–7297、7348–7457](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L7279-L7297) 分开处理 TriggerAll、同号组内条件和不同编号组。按编译后的失败/成功跳转判断哪些条件求值。负状态不会按非负状态的 `persistent` 参数建间隔语义。[bytecode.go 2237–2247](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L2237-L2247) 执行跳转。不能把整段条件无条件并行求值，也不能把最后失败当成可回滚事务。
* `F-order` t15 的 [clock.cmd 40–45](../../tools/R19E/root_schedule/fixture/clock.cmd#L40-L45) 在 TriggerAll 内写 v4，随后站姿不满足空中条件。v4 仍为 1，控制器正文的 v8 未写。后续第一条普通攻击命中。`F-own` 即使处于受击状态，t11 的相同条件也会产生写入。
* [bytecode.go 2524–2550](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L2524-L2550) 按命令名查列表，重定向和状态归属会影响查找。[char.go 5686–5704](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L5686-L5704) 检查 keyctrl 和同名命令组中任意正缓冲。`cmd` 真不推出所有 TriggerAll 成立。

假零与卢卡尔的 ST 和 ST0 在 [common.go 1739–1779](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/common.go#L1739-L1779) 得到相同数值排序键。两种实际文件次序都保留在 [runs.csv](evidence/runs.csv) 的 `load` 列。逐局比较 `compiled`，对状态号排序后保留每个被接受的 CNS 头及块内原顺序。该摘要只能证明本批记录的 CNS 坐标一致，无法给其他重名文件指定稳定优先级。

还要合并公共 ZSS。[compiler.go 8422–8440](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L8422-L8440) 可将新负态接到原块后。公共 −2 包括 `dizzy.zss:184`、`guardbreak.zss:144`、[tag.zss 239–243](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/data/tag.zss#L239-L243)。例如古力查力度的五个自带 −2 控制器都没有打开忽略标志，实测合并块的外层标志为 1。帧表 `ihp` 来自合并后的块，判定掩码只给包内已定位的 CNS 位点。

## 三种时钟

| 条件 | 静态规则 | 实测 |
|---|---|---|
| 整人 Pause / SuperPause | 准备阶段比较对应可动时间。`ignorehitpause=1` 也不能自行越过整层冻结 | `F-clock` t9–15、t23–29 根状态时间及两种计数都停。`F-allow` 自身发起 Pause 并给 3 帧可动，t9–11 可执行，t12–15 冻结 |
| 攻击方 HitPause | [bytecode.go 5059–5095](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L5059-L5095) 先处理同索引抑制和忽略标志，再推进 persistent 计数和条件。外层状态块本身也会被检查。普通 Time、移动和接触时间见 [char.go 12509–12533](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12509-L12533) | `F-clock` t37–42 停在 Time=1。t42 帧末 v0/v1=29/23，两个 persistent=2 的 v10/v11=1/4。`F-order` t18 选 705，t19–21 的 ST@39 和 CMD@47 因索引相同被抑制，t22 才初始化 705 |
| 受击震动 | [char.go 12581–12589](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12581-L12589) 处理 HitShakeTime，攻击方 HitPause 设置和递减见 [14302–14321](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L14302-L14321) 与 [13150–13164](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L13150-L13164) | 五个 `*-hurt` 的 P1 出现震动且动作准备时 hp 保持零。t11 点按仍被采样，受击中没有直接变成普通攻击 |

[char.go 13914–13941](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L13914-L13941) 和 [input.go 2543–2559、2703–2708、2995–3016](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/input.go#L2543-L2559) 共同决定缓冲。引擎在 HitPause 且选项开启时，或不能行动且进入暂停尾窗时，给命令额外预算。旧版 MUGEN 的兼容额外一帧只用于前一种情况。每条命令还可关闭缓冲。时间未冻结且余量为正才递减，完成命令按最大值刷新，并处理同名组。

实测本组 `x` 的基础缓冲为 1。P2 在 t8 发起 7 帧 Pause，尾窗 2 帧。五人 t10 点按只得到 1，t16 恢复时都未攻击。t14 点按得到 2，t15 仍是 2，t16 为 1 并出招。`*-pause` 还在 t30 发起 SuperPause，t36 点按，t38 出招。`Z-cancel` 在 HitPause 中 t15 的 `x` 预算为 3。`F-order` 同期的 1.0 角色 t18 新 `interrupt` 预算为 2。这些差异依赖实际版本、命令定义和剩余时间。

## 变量的生命周期

1. [char.go 8246–8305](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L8246-L8305) 建立独立的 var、fvar、sysvar、sysfvar 映射。非负未建槽读整数 0 或浮点 0，负下标返回未定义。不能把缺键、已写 0 和未定义合并成同一种证据。`~` 表示本次读缺键。
2. [bytecode.go 10307–10336](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L10307-L10336) 在求值角色上算索引和值，[char.go 8307–8440](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L8307-L8440) 另选当前、父或根存储。整数为 int32，浮点为 float32。`VarAdd` 对缺键以增量建值。赋值表达式的读写入口见 [bytecode.go 2739–2791](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L2739-L2791)。普通选态不会重新建库。
3. [char.go 8444–8504](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L8444-L8504) 的区间为闭区间，写零会删除范围内的已有键。反向区间不写。[bytecode.go 11920–11943](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L11920-L11943) 的脚本 VarRangeSet 默认 0 至 59，这不构成变量索引全局上限。
4. [system.go 2527–2548](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2527-L2548) 在换回合时清除低于各持久索引的普通整数和浮点槽。还要区分重载恢复和随后运行的 5900。`F-round` 第二回合清除后保留 v4=1、v10=7、v11=10、f2=9，低位 v0–v3 和 f1 被删除。[reset.csv](evidence/reset.csv) 分开记录引擎操作前后和角色运行后。
5. [char.go 4412–4421](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L4412-L4421) 只向 [common.go 1102–1115](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/common.go#L1102-L1115) 传一个整数目的地。京的 CNS 第 19 行有两个逗号分隔值，本版实测整数索引为 5。没有第二段独立的持久范围。

## 五个原包的调用与停顿对照

以下每格从左到右都是 −3 / −2 / −1。前两列按角色自带 CNS 位点统计，不包括随后追加的公共 ZSS。`ihp` 来自合并后的状态块。调用次数包含开场、收尾、借态和恢复重入，外层 HitPause 拦下的调用也计入。[声明与行号](evidence/negative.csv) · [顺序及计数](evidence/order.csv) · [逐次判定字典](evidence/patterns.csv)

| 角色 | 接受位点 | 声明忽略 HitPause | 有 persistent=0 | 实际调用次数 | 至少通过一次的位点 | 其中在停顿中通过的位点 |
|---|---|---|---|---|---|---|
| 特瑞 | 15/193/236 | 10/61/7 | 0/5/4 | 15872/15872/15877 | 2/72/21 | 1/13/1 |
| 假零 | 117/88/42 | 117/61/0 | 0/0/0 | 6420/6429/6427 | 0/23/7 | 0/8/0 |
| 草薙京 | 40/50/56 | 0/16/0 | 0/2/0 | 6615/6615/6620 | 2/22/7 | 0/5/0 |
| 卢卡尔 | 166/249/57 | 1/200/0 | 0/10/0 | 9150/9150/9158 | 1/116/4 | 0/70/0 |
| 古力查力度 | 20/5/95 | 2/0/0 | 2/0/0 | 6258/6258/6264 | 10/0/5 | 0/0/0 |

假零差额可逐帧解释。`Z-foreign` t9–17 共 9 帧进入负状态时处于对手代码，−3 没有调用。t17 归还后在 +1 中重入 −1。本批另有 6 帧出现两次 −1。因此 −1 计数为 6420+1+6。

| 实测 t15 | hp | 合并块 ihp | −3 | −2 | −1 |
|---|---:|---|---|---|---|
| `T-near` | 8 | `111` | 1Y 9N 5H | 12Y 49N 121H 11未访问 | 1Y 6N 229H |
| `Z-cancel` | 7 | `110` | 117N | 7Y 54N 26H 1未访问 | 全部未访问 |
| `K-contact4` | 4 | `010` | 全部未访问 | 4Y 12N 34H | 全部未访问 |
| `R-cancel` | 7 | `110` | 1N 165H | 64Y 136N 42H 7未访问 | 全部未访问 |
| `D-cancel` | 5 | `110` | 2N 18H | 5H | 全部未访问 |

Y 是条件成立，N 是条件未过，H 是被 HitPause 拦住。`D-cancel` 的 −2 合并块可进，但五个自带位点全被拦住。`Z-cancel` 的 −3 则是 117 个条件各自都没有通过。两者都没选态，解释不同。`T-near` 的 −1 仍有 `CMD@1961` 写值。不能把整层停顿建模成统一的跳过开关。

**对照限制。** “通过”包含直接展开的控制器，表示已走到相应调用位置。声音、显示或其他外部效果是否完成，仍要看各自执行体。在本批原包的三个负态中，实际选态的 40 个位点有 39 个属于 −1，另一个是 `T-round` 中 −3 的 `ST4@1984`。−2 中允许选态的静态结构与原创夹具的成功样本都保留，五人此次没有 −2 实际选态。
