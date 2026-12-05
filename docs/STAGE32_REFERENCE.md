# 阶段 32：强 Rising Tackle 依赖审计

2026-12-01，基线 `b565d5f294ffe36d69c24519016752100a27d709`。阶段 31 正式 PASS 保持不变。阶段 32 尚未 PASS，本轮没有生成或安装强版本体配置。

## 编号与来源

用户确认按固定原包的实际编号 **1210 → 1215** 继续。原包没有 State 1201；AIR 中的 Action 1201 是另一动作资源，不能据此虚构对应强版 State。

ZIP SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`；IKEMEN GO 源提交 `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`；本轮复用阶段 31 只读探针 EXE `cc101cd82e6cb3c31b37b15ae7ba1104e5758fe835d6ce6c31da4bb4c62a7c9b`，种子 1337。每场均运行至 F155，保留 stdout、stderr、JSONL 和元数据，不修改原角色或探针。

父配置核验为 `data/imported-characters/terry98-stage31-recovery-r2`。六份 SHA-256 固定在 `tools/Stage32Validation/strong_tackle_audit.py:PARENT`，与阶段 31 救援生成记录一致。默认 fighter 为 `52a4b108a32ded9497d8f6384fc3fa6e03b382b178f8f00954a6c12729f61586`。没有使用阶段 30 或阶段 31 旧失败候选。

## 静态事实

源行号通过既有 `script_sections` 读取，保留 CRLF 源行，避免 Latin-1 注释中的 NEL 字节制造错行。机器可读完整审计为 `local-mugen/stage32-dependency-audit-r3.json`，包括控制器的全部重复触发项、三个 Action 的时长和碰撞框、Manifest 素材索引、CMD 和 Helper 条件。

- `Terry.cmd:151–154`：默认强版物理指令 `~F,D,DF,y`，time=14。默认入口 `1097–1110` 指向 1210，需 var(10)=0、非空中及实际权限。弱版入口在其前；两者均早于默认 Wave 入口。强版接受根命令或 Helper 99999 的 var(15)>0。
- `Helper.cns:2091–2099`：独立 var(15)=12，持 y 每 tick 减 1，松开减 4；控制器没有 ignorehitpause。不可与弱版 var(14) 共用锁存。全局 Pause 和根/Helper 相位沿用既有机制，但本轮未做强版专项动态验收。
- `Terry-S.cns:1323`：State 1210 默认 Action 1210，var(10)=1 时改用 1211；二者各 52 tick。1210 元素时长为 `2,3,4,1,2,2,2,2,2,2,2,2,2,2,5,6,11`；1211 末三元素为 `4,5,13`，前面相同。1211 在第二元素没有默认 1210 的反制框，ReversalDef 也显式要求 Anim=1210。
- `1354–1365`：全身 NotHitBy 为有效 tick 0–4，反制为 2–4，二者重叠；不是弱版仅 0–1 无敌。反制要求对方 MoveType 非 H，属性 SCA/AA/AP、numhits=0，停顿 11/11。
- `1380–1405`：tick 0/2/5 各前移 8；tick 9 腾空，前速 6、上速 10.5；随后前速乘 0.9、重力 0.5。弱版为前速 1、上速 8。tick 30 起 MoveType=I，52 tick 后按 AnimTime 转 1215，不按物理落地触发迁移。
- `1599`：1215 独立 Action 1215，时长 2+14=16；入口归零 Y 和速度，AnimTime=0 回 0/ctrl=1。弱版为 41+14=55 tick，强版自然总长 52+16=68 tick。
- `1407–1498`：七次 MoveHitReset，元素 3/4/6/8/10/12/14；两个活动 HitDef 共用 ID=50。首段可配置窗口 5–8，后段正常控制器窗口 9、12–13、16–17、20–21、24–25。首段 M，后段 MA。首段 HitPause 11/13、格挡 11/11，后段 3/5、格挡 3/3；反应速度和 fall/recover 600 沿用弱版相应参数。
- 强版伤害为 `floor(((10-var(21))/var(23))*fvar(7))`，削血为 `floor(fvar(7))`，没有弱版 4/7 的普通/反击基数切换。非反击接触使 var(23) 按原版时钟增长；格挡也属于 MoveContact。已有 ContactDivisor 可表达除数本身，但不能独立表达下述 HitDef 参数保留。

默认与模式 2 不共享入口。模式 2 为 var(10)=2，不满足上述两条强版入口；另有 var(10)=1 的裏模式指令、Helper var(17) 和 Action 1211 分支，仅做静态记录。模式 2 原有 1050 输入候选不因此放开。没有发现默认强版本体新增必须先实现的 MAX、晕眩或独有击飞系统；源代码中的共同系统计数仍遵循此前阶段的支持边界，不能把它们当作本次已新增支持。

## 入边与出边

State −2 共用权限及 CMD 对强版的实际引用独立核对：200/205 为旧 tick 4–6，215 为 4–12，235 为 5–8，245 为 4–8，250 为 24–25，400 为 4，410 为 6–12，440 为 11–17；430 没有中途 special 取消许可。300 要求第六元素内的接触/反制确认，310 接受 MoveContact=1 或 MoveReversed=1。CMD 另有 1500/1510 的特定窗口，属于当前未支持招式的依赖边界，不谎称已验证这些本体。

1210 没有 var(1)=1/2 的接触后 special 出边授权；1215 在 AnimTime=0 才取得 var(2)=2 的自然恢复许可。反制成功本身不能虚构 1210 的提前取消。此处为静态许可审计，全部入边边界、命中/格挡/冻结及攻击实例重建尚未进行 NewKOF 验收。

## 必须先解决的共享内核依赖

源 `Terry-S.cns:1465` 保留恒假条件 `AnimElemTime(14)>=0 && AnimElemTime(14)<0`。不能修正原脚本，也不能简单删掉元素 14 的攻击资格：该元素仍有 Clsn1，且先前的 HitDef 可以继续生效。反过来，已经接触过的 HitDef 也不能仅因 MoveHitReset 就被视作新 HitDef 重新发放一次命中。原引擎 `bytecode.go` 的 MoveHitReset 调用 clearMoveHit；HitDef/目标去重资格是另一个生命周期。

**最小可观察复现**：`default-standing-heavy-kick-1210-latched-late-contact`，距离 125；P1 F2 前、F3 下、F4 前下、F5 y；P2 F21–40 持上。

- F29 的第 12 元素窗口建立 raw HitDef=96，当时 var21=0、var23=1。
- F33 在第 14 元素首次命中。此时 var21=1、var23=1，但 HitDef 仍是 96，没有重新运行恒假分支；F34 实扣 77。
- 当前 `BattleSimulation.ResolveAttack` 在接触时把当前 DamageScript 交给 `DynamicDamageRules.Compute`。以同一原版接触时操作数实际调用该 C# API，得到 69；使用激活时操作数得到 77。新增 `Stage32DependencyTests` 固定这个差异。此测试是依赖诊断，通过不代表强版本体接入通过。

因此，既有静态攻击窗 + contactGroup + 当前帧 DynamicDamage 的组合不能完整表达强版。需要一个通用的持久 HitDef 激活、参数快照、重置确认与目标去重生命周期，快照纳入权威状态并经过冻结、反制、新实例、序列化及历史合同验证；不能在 BattleSimulation/FighterStateMachine 内以 Terry/1210 分支代替。单独增加固定伤害、把最后框删掉、把它算成第七个新 HitDef 或套弱版五组均会改原版规则。

本轮没有证明这需要完整 MUGEN 解释器，也没有将其伪称 MAX 等大型系统缺失。已证明的是现有配置能力不足、需要共享权威行为扩展；扩展的最小安全设计及完整实现尚未完成。阶段 32 停留在依赖审计进度，不能正式封版。

## 本轮动态样本与边界

共 13 场新原版运行，全部通过哈希、种子、物理输入、完成标记及 F0–155 连续轨迹校验：首批空挥、地面命中、站防、持后小跳、310 交互和模式 2；距离 115/125/130/135 四个空挥对照；小跳晚接触负例、高跳 F22 负例及高跳 F21 正例。具体输入在 `tools/Stage32Validation/Cases.json`。

默认命中接触 F10/25/31/38/45/52，次帧扣血 69/29/15/15/15/7。站防在 F10 接触、F11 扣 7。持后小跳五次 Hit，未出现 Blocked。空挥 F5 进入 1210，F57 转 1215，F73 回 0。模式 2 的相同 y 输入进 210，不进 1210。310 交互探针出现额外 11 tick 的推进延迟，旧只读探针没有为 1210 开启强版反制字段，不能把推测的反制事件当完整强版反制取证。

本轮没有 NewKOF 强版 Vulkan、实时 30/60 FPS、同种子图形复跑、完整取消矩阵或 14–26 冻结回放结果。原版探针不是 NewKOF Vulkan 门禁。复现及证据索引见 [验证入口](../tools/Stage32Validation/README.md)。

## 2026-12-02 接续实施顺序

保留当前工作区直接接续，不建立会丢失既有修改的新工作树。先以真实 BattleSimulation 晚接触用例暴露缺口，再拆分 DynamicDamageRules 的表达式原始载荷求值和接触倍率结算；AttackDefinition 可选执行时刻/显式 HitDef 身份，FighterState 携带不可变、结构相等的实例载荷。旧配置不启用。专项覆盖刷新、共框、身份隔离、反击、削血、冻结、退出、恢复及版本拒绝后，才能开始 1210/1215 配置与强版输入许可。随后依次直接阶段31回归、构建/小规模Vulkan、最终32A–32G，冻结回放仅在候选稳定后集中运行。

重点审查：执行时刻采用 MoveElapsedFrames，不能由全局帧推算；重复框不能造成重复执行；载荷更新不能隐式重置 contactGroup；动作打断后必须清理；缺少有效载荷时不能回落接触时求值。保留当前分席RNG推进，不复制整个 DamageScriptState。

## 2026-12-02：持久载荷 WIP 与下一底层阻塞

本次已经在真实 BattleSimulation 路径实现可选 `retainedHitDef`（identity/ticks/onlyWhileUnconfirmed）及 `contactResetTicks`，不是验证器缓存。动态普通伤害、动态削血分别求值为原始整数载荷；固定伤害可在执行时按目标攻击状态选择普通/反击基数。当前实现不缓存 DamageScriptState，不修改分席随机数推进。旧配置缺省仍走原接触时伤害路径。

同一攻击实例的载荷以 MoveId/MoveStartedFrame/显式 identity 归属；相同 identity 的多个框共享求值，配置冲突拒绝。identity 表示配置中的控制器/资格区段身份，不能直接使用原版 ID=50 代替；同源控制器的不同区段可显式使用不同 identity 和 contactGroup，末段持续窗口必须沿用第六组，不能创建第七组。刷新载荷本身不改目标已消耗 contactGroup。

执行用有效 MoveElapsedFrames；冻结不重复执行；全局Pause直接保留状态。contactResetTicks 独立清除命中、防御和被反制确认，不清除命中资格与载荷；反制将载荷标记 Disabled，重置确认不会复活它，控制器重新执行才能重新启用。onlyWhileUnconfirmed 读取当前实例的招式级确认，与目标去重独立。取消、打断和自然退出统一清理失效载荷；实例内运动与阶段变换保留载荷。快照/CoreVersion为18，载荷防御复制且结构相等，旧版本不能携带新载荷；恢复时拒绝未知identity、非法执行tick、缺失表达式或与固定伤害不符的载荷。目前沿用项目的内存快照API，没有新增磁盘序列化器。

### 原版 77／69 的精确复算

固定探针在 F29 控制器 tick24（after-collision time25）写出96；源触发窗口24–25且未接触，F30 tick25仍执行并写出相同96。原版旧采集没有控制器专用事件钩子，重复执行依据原脚本触发条件与 before/after 轨迹共同判定，不把仅有数值未变冒充独立事件记录。F33 controller tick28 为第14元素（JSON elem=13，零起始），恒假分支不执行；仍沿用第12元素窗口的 HitDef。F34才扣血77。

生成/最后执行时 var(6)=0、var(21)=0、var(23)=1、fvar(7)=9.615，普通/反击基数均为10。表达式 floor(((10−0)/1)×9.615)=96，削血 floor(1×9.615)=9。接触时 var(21)=1，其余上述参与值不变；重新求值得 floor(9×9.615)=86。这是第一处分歧。目标首次受击前不是受击状态，防御倍率1；攻击倍率0.8，原版按最近整数结算 round(96×0.8)=77，接触时重算则 round(86×0.8)=69。受击倍率0.97不参与这次首击。专项以真实结算事件断言77/69，NewKOF一般对局仍按自身分席RNG产生载荷，未强制两种随机流HP相等。

### 尚未解决的 1210 飞行终点合同

本次复读签名空挥 `stage32-native-pilot-r1/results/default-standing-heavy-kick-1210-whiff.jsonl`：F55 State1210/time51，高度10.5；F56 State1210/time52，高度0、StateType=A、下落速度10.5；F57才进1215并将速度清零。对应有效tick50/51/52。当前 MoveAirMotion(9,52,6,10.5,0.5,0.9) 因 `2*upward <= gravity*freeTicks` 拒绝合法终点等号；FighterState 也拒绝 IsInMove/Y=0/AuthoredAirMotion=true，IsAirborne 尚按高度判断。仅放宽构造器会留下空中资格和校验矛盾，不能提前一tick落地或缩短1210。

新增 `NativeStrongFlightGroundTouchRemainsAnExplicitDependency` 固定这两个拒绝边界，是依赖诊断通过，**不是运动已修复或1210已接入**。下一步须通用表达“脚本空中状态在地面坐标的最后tick”，验证受击/防御/落地/打断与阶段31兼容，再生成强版本体。当前没有生成1210/1215配置，没有完成强版Helper专用动态取证、取消矩阵或32A–32G。

## 2026-12-03：1210 空中终点合同（已修复）与强版本体

### 原版最后三个空中 tick 的精确复读

帧号修正：`default-standing-heavy-kick-1210-whiff` 的 State1210 首帧是 **F6**（`time=1`、`animTime=-51`），因此 0 起始有效 tick = `F − 6`。上一节把 F56/F57 与 time51/time52 对应错了一帧，物理结论不变，下表以实际采样为准。

| 帧 | State | time | animTime | tick | posY | velY | 下降速度 | StateType | MoveType | ctrl | Clsn1 | Clsn2 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| F55 | 1210 | 50 | -2 | 49 | -20.5 | 9.5 | 是 | A | I | false | 无 | [-20,-100,19,-37] |
| F56 | 1210 | 51 | -1 | 50 | -10.5 | 10 | 是 | A | I | false | 无 | 同上 |
| F57 | 1210 | 52 | **0** | **51** | **0** | **10.5** | **是** | **A** | I | false | 无 | 同上 |
| F58 | 1215 | 1 | -15 | 52（落地动作首 tick） | 0 | 0 | 否 | S | I | false | 无 | [-20,-80,19,-1],[-8,-92,15,-69] |

结论（逐项对应任务要求）：

- 原版**只允许**最后一个空中 tick 恰好 Y=0；更早的空中 tick 高度严格为正（抛物线顶点在 tick 30 附近，高度 115.5）。不存在负高度样本。
- 该 tick **保留下降速度 10.5**，StateType 仍为 A、ctrl=false、MoveType=I，Clsn1 为空（元素 16 无攻击框），受击框仍为脚底 [-20,-100,19,-37]。
- 落地转换**由脚本完成**：`State 1210` 的 `ChangeState 1215` 触发条件是 `AnimTime = 0`（`Terry-S.cns:1593–1597`），1215 首帧 `PosSet y=0` + `VelSet 0,0`。因此“到达 Y=0”本身不触发落地，只有在 Y=0 的那个 tick 结束、AnimTime 归零后才进入 1215。
- HitPause / 全局 Pause：命中停顿冻结动作时钟与积分，边界 tick 不会被跳过（本轮专项以冻结 2 帧实测保持 Y=0/vy=-10.5）；全局 Pause 同理保持运动与动作时钟。
- 1111 分支（`var(10)=1`）改用 Action 1211，末三元素 `4,5,13`；1211 的末尾同样在 1210 之后，不属于本轮默认模式范围。

### 共享运动合同的三处修正（P0）

1. `MoveAirMotion` 构造校验：`2u̇ ≤ g·n` → `2u̇ < g·n`。起飞后第 n 个自由 tick 的位移总和为 `(n+1)·u − g·n(n+1)/2`，只有严格小于才是“落地帧前穿地”；等号即最后一个空中 tick 恰好 Y=0。等号序列在定点整数下精确为 0，不需要钳制或人造正高度。
2. `FighterState`：`IsAirborne` 改为 `IsAirborneLike() || (IsInMove && (PositionY > 0 || AuthoredAirMotion))`；`Validate()` 新增“招式内脚本空中运动”分支（允许 Y=0、允许负垂直速度，禁止负高度、跳跃类型与地面摩擦），并把 `AirHitstun` 的地面坐标拒绝条件从 `VelocityY ≤ 0` 收紧为 `VelocityY == 0`（仍在下降表示已到地面坐标，下一帧空中积分立即落地；零垂直速度仍是“地面受击误入空中受击”的唯一特征）。
3. `BattleSimulation`：`ApplySeparation` 的候选空中判定加入 `AuthoredAirMotion`（Y=0 的边界 tick 不参与地面推挤、允许越身）；`IsWithinThrowReach` 与 `BattleState` 的待决投技检查改用逻辑空中资格（边界 tick 不可投）；帧末归一化统一清除离开招式的脚本空中标记。

没有放宽普通跳跃的不变式：`AuthoredAirMotion` 只在招式实例内由配置的 `airMotion` 写入，普通跳跃/小跳/击飞不携带该标记，仍要求 `Airborne`/`AirBlockstun` 的 `Y > 0`；边界 tick 的越身与不推挤只对带标记的招式生效。

### 强版 1210/1215 本体（P1）

生成器 `tools/Stage32Validation/build_strong_tackle.py` 从签名空挥/命中轨迹、固定 AIR 和父级 `terry98-stage31-recovery-r2` 生成 `data/imported-characters/terry98-stage32-tackle-r1`（默认与模式 2）。默认模式新增招式 `TerryRisingTackle1210`：

- 时间线：`startup 5 / active 25 / recovery 38 = 68`，`airMotion(9, 52, 6, 10.5, 1/2, 9/10)`，位移步进 tick 0/2/5 各 +8，`guardThreatFrames 30`，`invulnerableFrames 5`（NotHitBy tick 0–4），反制窗 tick 2–4（框 `[8,-72,55,-25]`，11/11）。
- 受击框：Action 1210 的 17 个元素 + Action 1215 的 2 个元素，共 68 tick。
- 攻击：7 条 `AttackDefinition` 覆盖原版两个 HitDef 的 7 个窗口 `5–8 / 9 / 12–13 / 16–17 / 20–21 / 24–25 / 28–29`，接触组 1–6（末段持续窗口沿用第 6 组）；伤害为 `floor(((10−var(21))/var(23))×fvar(7))`（`dynamicDamage 10/10 + useContactDivisor + useVariance`），削血 `floor(1×fvar(7))`；首段 HitPause 11/13、格挡 11/11，后段 3/5、格挡 3/3。
- 持久 HitDef：每个窗口一条 identity（`strongGround`、`strongAir1..5`），执行 tick 为窗口本身；`contactResetTicks` = 原版七次 MoveHitReset（5/9/12/16/20/24/28）；`onlyWhileUnconfirmed` 对应 `triggerall = !MoveContact && !MoveReversed`。元素 14 的恒假分支不重新执行 HitDef，配置为 28–29 的持续窗口并沿用 `strongAir5` 的载荷。
- 输入：默认模式命令 `TerryRisingTackle1210` = `~F, D, DF, y`（time 14，priority 9，`reserveGroundInput`，Helper 12/1/4 独立时钟），由 `Terry.cmd:1092–1106`（var(10)=0、非空中、ctrl/40/[100,101]/var(2)≥1、var(1)=1/2）派生；模式 2 不获得该命令与招式。
- 入边：所有原本指向弱版 1200 的取消/保留取消规则克隆一份指向 1210；310 的保留取消同步增加强版命令（`requiresReversalConfirm`）。

实测（C# 真实 `BattleSimulation`）：生成配置加载后从原生指令序列进入 1210，tick 9 起飞（Y=10.5、vy=+10.5），tick 51 `Y=0`、`vy=-10.5` 且 `IsAirborne=true`，tick 52 归零并清除标记，tick 67 自然回到 0；在 tick 26 之后把空中的对手放进末段窗口，contact 发生在 tick 28，伤害等于 `ApplyPayload(strongAir5 生成期载荷)`（`ExecutedTick=25`），而接触时的 `DamageScript.Variance` 已经变化。这就是 77/69 差异在真实强版路径上的复现。

## 2026-12-03 续：AirHitstun 边界收紧复核与输入/取消矩阵

### AirHitstun 在 Y=0 的许可范围（复核结论）

上一轮把 `FighterState.Validate()` 的空中受击地面坐标条件由 `VelocityY ≤ 0` 改为 `VelocityY == 0`，本轮逐条核对结算路径后确认这正是必要且最小的许可：

- 产生路径只有三条：近战 `settled.Launch`、近战 `settled.AirHit`、投掷物 `defenderAirborne` / 击飞分支。地面受击不会进入 AirHitstun。
- 生产者在 Y=0 且 vy<0 的合法样本只有一种：目标在脚本空中运动的最后一个 tick（Y=0、vy<0、逻辑空中资格）被 `settled.AirHit` 命中。这条状态保留原版“仍在下落、下一 tick 才落地”的事实；改为 `== 0` 才能提交它。
- 该状态是**一帧过渡**：下一有效 tick `AirborneMovement.Integrate` 必然得到 `y' ≤ 0` 并当帧钳制到 0、转换 Knockdown/Wakeup/Standing。Hitstop 与全局 Pause 冻结整帧，不会让它跨越积分；KO 冻结属于既有终局语义。
- 其余非法方向继续拒绝：负高度；`Y=0` 且 `vy=0`（地面受击误入空中受击的唯一特征）；地面状态携带垂直速度；空中受击携带跳跃类型、地面摩擦或脚本空中标记；`LaunchReaction.GroundCrossed` 与几何高度/速度不一致。
- 没有新增 Terry 专属字段或特判，也没有把许可扩展到普通跳跃/空中防御：`Airborne`/`AirBlockstun` 仍要求 `Y > 0`。
- 反向证据见 `Stage32AirBoundaryTests.IllegalAirHitstunStatesRemainRejected`（6 个拒绝样本 + 1 个显式 `GroundCrossed` 合法样本），正向证据见 `BoundaryTickSelectsTheAirHitReaction` 与 `BoundaryAirHitstunSnapshotRestoresAndReplaysIdentically`（边界受击快照往返后逐帧一致）。

### `AuthoredAirMotion` 生命周期（本轮修正）

`BattleSimulation` 的逐角色运动阶段原先以 `fighter.AuthoredAirMotion` 为初值，仅在 `flight.InFlight` 分支内部改写。这会让“取消/换招到非空中招式”沿用上一帧的标记，把地面招式误判为逻辑空中。现改为每帧从当前实例重新推导：初值 `false`，只有本帧执行中的脚本空中段（`InFlight`）才置 `true`；落地帧归零并清除；招式结束/被打击/被投/被反制后由帧末归一化清除。冻结帧仍原样携带（停顿不改变事实）。注入陈旧标记的专项 `AuthoredMarkerIsRederivedFromTheRunningMove` 证明下一有效 tick 会清除它。

### 强版输入与取消矩阵（C# 实测，`Stage32StrongInputTests`）

命令合同（来自生成配置，与 Vulkan 加载同一份 JSON）：`~F, D, DF, y`，`maxSequenceFrames=14`、`buttonTolerance=0`、`priority=9`、`bufferLifetime=0`、`matchHeldMotion/matchCompletedMotion/matchInitialCardinalRelease`、`reserveGroundInput`、Helper `12/1/4` 且 `preserveDuringHitPause`、`helperRunsDuringGlobalPause=false`。

- 竞争：轻拳→1200、重拳→1210；同帧 `LP+HP` 两个候选同优先级，按 CMD 顺序取先定义的弱版，且只发动一次；随后无新输入不会重复发动。
- 完成边沿：末方向按住时按键成立；手势完成后的独立按键步仍属同一手势（`matchCompletedMotion`）；以首方向释放帧为原点，14 帧内成立（实测按键落点帧 15 仍成立、帧 16 拒绝）；DF 之前按键不成立。
- Helper 时钟：松开每帧衰减 4（寿命 2–4 帧）；全局暂停期间该 Helper 被挂起（20 帧内不失效），解冻后按 4 衰减；HitPause 期间根时钟保留（20 帧停顿内输入不丢失）；停顿中输入在解冻首帧提交并发动。
- 模式 2：无 1210 命令与招式，同一手势不会进入强版；1050 保留候选语义不变。
- 取消入边：205／200（4–6）、215（4–12）、235（5–8）、245（4–8）、400（4–4）、410（6–12）、440（11–17）为空挥窗口；250（24–25）空挥；300（18–19）需命中或格挡确认；430、210、230、240、310 与两个 Tackle 本体没有普通出边。310 只有“被反制后”的**保留取消**（tick 4–9、`maximumContactAge=1`、`requiresReversalConfirm`），与弱版并列；`ReversedRisingUpperCanCancelIntoTheStrongTackle` 逐项验证窗口内成立、未反制/接触年龄过期/窗口外拒绝。
- 窗口边界：205 的 4–6 与 300 的 18–19 用 `FighterStateMachine.Tick` 逐帧验证首末包含、窗口外拒绝；300 未确认时拒绝。
- 边界 tick：tick 51/52 都不消费地面指令（`5A` 保持未消费）；整个剩余恢复期（53–67）同一招式实例保持不变，没有补发，tick 68 正常回到待机。

### 确定性与环境

- `tools/Stage32Validation/build_strong_tackle.py` 连续两次输出到新目录，与已提交候选比较：六份 JSON 大小与 SHA-256 全部一致（`default.fighter` `05ac9ae2…`、`default.binding` `22ca0df7…`、`default.source` `ac014eeb…`、`mode2.fighter` `eca6f3ac…`、`mode2.binding` `2985848a…`、`mode2.source` `971847f7…`）。
- 导入器 41 项跳过仅因未设置 `NEWKOF_TERRY_AUDIT`（跳过的判据就是该环境变量，非素材缺失）。本地 `local-mugen/terry.zip` 与 `data/imported-characters/terry98/manifest.json` 均存在；设置环境变量后全量 **141/141、0 跳过**。
- 强版候选下的弱版真实 Vulkan 回归（32E 部分）：`1200-whiff` 2215 条、`1200-hit` 2355 条（`local-mugen/stage32-legacy-coexist-r1`）；受保护场景 `1200-205-window-23` 2219 条、`1200-air-held-back` 2343 条（`local-mugen/stage32-legacy-guarded-r1`）；反制/道具 `1200-reversal-cancel` 2359 条、`1200-reversal-miss` 2220 条、`1200-projectile-140-20` 2434 条（`local-mugen/stage32-legacy-reversal-r1`）。全部 sprite/plain 通过，固定同一 `NewKOF.dll` `5c8a9917…` 与 `NewKOF.BattleCore.dll` `49f6c20d…`。
- 仍未接入：强版 1210/1215 的 Vulkan 场景与其原版逐帧对照、实时 30/60 FPS、同种子、快照图形夹具、13C 与 14–26 冻结回放。这些缺口在 STAGE32_ACCEPTANCE 中保持未通过。

## 2026-12-05 强版 Vulkan 接入与原版差异定位

### 驱动参数化

`tools/Stage32Validation/strong_tackle_duel.py` 导入阶段 31 驱动并只覆盖模块级参数：`PRIMARY=1210`、`LAND=1215`、`TACKLE=TerryRisingTackle1210`、`PRIMARY_TICKS=52`、`LAND_TICKS=16`、`FLIGHT_TICK=9`、`REVERSAL_TICKS=2..4`、`NATIVE_MOVES`、`RESERVATIONS`。`body_frames`/`verify_routes`/`pose_windows`/`verify_reversals`/`verify_helper_reversals` 按模块全局解析，因此全部复用，不复制框架。接触预言替换为 `verify_contacts`：

- 原版侧 `strong_damage` 优先读取原版截获的 `hitDef.damage`；若该值不等于按当前操作数重算的 raw，则记为 latched，并仍用命中当帧开始前的 `finalDefense` 与 `attackMul` 计算实扣（首次命中必须用 pre-hit 倍率，否则 96→74 与原版 77 不符）。
- 宿主侧：Guarded 用原版无方差削血；latched 用原版保留载荷实扣；普通命中用宿主自身 DamageAudit 的 `normal_damage`。这与阶段 31 的合同一致，不做跨引擎 RNG 对齐。
- 迟滞：`MOTION_TOLERANCE` 参数化，弱版默认 0.005，强版 0.01（52 个空中 tick 的 Q16.16 截断累积实测 0.00507）。

### 强版 Action/图集

生成器把 1210/1215 映射到 manifest 中已有的 Action 1210/1215，`terry98-stage32-default/mode2` 图集别名由 `stage_assets.py` 从同一 manifest 复制 8 页图集并通过 Godot `--import` 导入；`default.binding.json` 的 `moveTimelines` 为 1210 tick0、1215 tick52，与生成期断言一致。

### 原版推挤证据（首个差异 1）

`1210-hit` 在 F30 起宿主 X 比原版多 2.13。原版 F29-F31 的双方 x 间距恒为 22.0 = `size.air.front(11) + size.air.front(11)`；引擎 `CharList.pushDetection` 使用 Clsn3（`getClsnWorld(3)`）并按 Clsn2 重叠判定（`!ASF_sizepushonly && !getter.clsnCheck(c,2,2,false)` 才跳过）。即原版对空中双方也做玩家推挤。NewKOF 自 D94 起规定任一方空中即不推挤（`AirSeparationTests.BothAirHitstun_AreNotPushedTogether` 等三条断言的既有契约），因此本阶段不修改内核；否则会改变 14–26 冻结回放黄金记录。

### 原版接触 tick 减停次序（首个差异 2）

`1210-latched-late-contact` 在 F33（state time 29）native 已 `hitPause=4` 且位置与 F33 帧开始相同（未推进该 tick 运动），F34 才出现 gethit/HP 变化；宿主在 L48（对应 tick 29）先推进一个 vx（0.726）再于 L49 冻结，导致此后 X 恒差 0.726。原版的减停覆盖接触 tick 本身，NewKOF 的 Hitstop 语义是「冻结后续 N 帧」（阶段 08 契约）。`1210-reversal-310`、`1210-crouch-guard` 的同族差异由此产生；`1210-air-held-back` 的 6 vs 5 次接触是位置差导致第 6 组窗口是否再次接触。

### 已取得的强版 Vulkan 证据

- `1210-whiff` / `1210-guard`：严格通过，2215 条权威行/场，sprite+plain；完整 68 tick、tick 51/52 边界、7 窗口/6 组/7 重置、AIR 姿态。
- `1210-latched-late-contact`：L48 实扣 77，原版保留 raw 96，按接触操作数重算 raw 86（对应 69），证明真实 Vulkan 使用生成期载荷。
- 新增原版蹲防探针 `default-standing-heavy-kick-1210-crouch-guard`（固定只读引擎，`local-mugen/stage32-native-strong-guard-r1`）。
- 证据索引：`tools/Stage32Validation/strong-vulkan-evidence.json`。

## 2026-12-05 续：可选兼容层（r2）与原版推挤/跳跃积分

### 配置契约（默认关闭）

`terry98-stage32-tackle-r2` 相对于 `r1` 只增加两个可选字段与一个 ground-guard 数值：

```json
"originalPush": { "height": { "numerator": 60, "denominator": 1 } },
"movement": { "velocityBeforeGravity": true },
"attacks[0].blockstunFrames": 18
```

- `originalPush`：`FighterDefinition` 构造期要求同时存在 `groundBodyWidths` 与 `airBodyWidths`；**只有双方都配置**时 `BattleSimulation` 才整场改用原版推挤。混用配置保持 D73/D94，且判定是对称谓词，不因 P1/P2 次序产生不同结果。
- `velocityBeforeGravity`：`MovementDefinition` 的逐角色开关；只影响 `Airborne`/`AirBlockstun` 的标准跳跃物理。`AirHitstun` 继续使用脚本重力路径（`velocityBeforeGravity: scriptedGravity.HasValue`）。
- `blockstunFrames = 18`：原版 `ground.hittime = 17` 全部在 State 153 滑退中消耗；NewKOF 在首个解冻 tick 先递减再移动，需要 18 才能得到 17 个滑退 tick。只对新配置的 ground-guard 接触行生效。

### 原版推挤实现（`BattleSimulation.ApplyOriginalPush`）

1. 双方候选完成运动与场地钳制后，按候选逻辑姿态选尺寸盒：`AirborneLike || AuthoredAirMotion` → `airBodyWidths`，否则 `groundBodyWidths`；垂直范围 `[PositionY, PositionY + size.height]`。
2. X/Y 重叠：`overlapX > 0` 且 `overlapY ≥ 0`（原版 `RectIntersectAABB` 的 `>= 0` 与 `pushDetection` 的 `overlapX==0 && overlapZ==0` 跳过顺序）。
3. Clsn2 门槛：用候选预览状态调用 `FighterBoxes.GetHurtboxes`，双方都必须有受击框且至少一对 `IntersectsOrTouches`（对应 `!ASF_sizepushonly && getter.clsnCheck(c,2,2,false)`）。
4. 等权分摊 X 重叠（未导入 weight/pushfactor）；奇数 raw 余数给右侧，位置完全相同的平局按 P1 朝向决定左右（镜像对称）。墙角时按原版等 pushfactor 行为，由未触墙方承担剩余重叠。
5. 推挤在 Hitstop 冻结之外执行：冻结角色坐标不前进，但会被对手挤开；待决投技保持双方绑定，不做玩家推挤。
6. 该分支与原 D94 同时存在；旧配置不配置 `originalPush` 时逐位保持原行为（`AirSeparationTests` 全部断言未改）。

### 原版跳跃积分（`MovementDefinition.VelocityBeforeGravity`）

原版 `posUpdate` 在 `ST_A` 中先 `pos += vel`，再 `vel += yaccel`。开关开启后 `AirborneMovement.Integrate(..., velocityBeforeGravity: true)`：起跳首帧位移为完整初速（大跳 10.0、小跳 8.0），随后每帧使用上一帧结算后的速度。原版连续轨迹证据：

- 大跳 `local-mugen/stage32-native-latch-high-r1`：F28 起跳 10.0/-9.44，18 tick 后顶点 94.32，落地 tick 归零；
- 小跳 `local-mugen/stage32-native-latch-r1`：首帧 8.0/-7.44；
- 空中防御与普通跳跃共用同一 `AirborneMovement.Integrate` 调用；C# 专项断言首 tick 先移动后重力。
- 1210 脚本空中运动（`MoveAirMotion`）与 F57/F58 触地合同未改。

### 验证器

- 运动容差从误差上界推导（见 `docs/STAGE32_ACCEPTANCE.md` 与驱动内 `MOTION_ERROR_BOUND`），`0.01` 为证明上界；弱版 0.005 不变。
- 伤害两轨独立复算；宿主新增 `[HitDefPayloadAudit]`（`scripts/BattleScene.cs`），输出 move/started/identity/tick/damage/guard/counter/disabled。验证器用宿主自身载荷复算，不再用原版实扣覆盖宿主期望。

### 证据索引（本轮）

- 强版 7/7：`local-mugen/stage32-vulkan-strong-r11`（2537/2754/2548/2548/2660/2748/2733 条）。
- 强版镜像：`local-mugen/stage32-vulkan-strong-mirror-r1`（`mirror-1210-whiff` 2537、`mirror-1210-hit` 2754 条；原版 `local-mugen/stage32-native-mirror-r1`）。
- 反制失败：`local-mugen/stage32-native-reversal-miss-probe-r1`（晚 310 两次，`moveReversed=0`，1210 全六段伤害落地）。
- 弱版 8/8：`local-mugen/stage32-legacy-r2-r3`（2215/2355/2215/2343/2219/2359/2220/2434 条）。
- 反制别名探针：`local-mugen/stage32-native-reversal-probe-r1`（旧引擎 `cc101cd8…`，含 `moveReversed`）。
- Helper var(15)：`local-mugen/stage32-native-helper-probe-r1`（扩展引擎 `f461cff3…`），五个物理用例覆盖写入/按住/松开/过期/停顿。
- 原引擎保持不变：`local-mugen/stage31-native-audit/engine/Ikemen_GO.exe` `cc101cd8…`；扩展引擎为独立副本 `local-mugen/stage32-native-engine`。

## 2026-12-05 最终：竞争/换边原版探针与阶段收口

新增 7 个物理用例（`Cases.json`），其中 6 个进入最终 Vulkan 门禁：

| 用例 | 距离 | 原版行为 | Vulkan |
| --- | --- | --- | --- |
| `1210-competition-1200` | 60 | F5 双方同时进入 1210/1200；F10 互中（1210 造成 69，1200 造成 46），双方进入 5000 | 2436 行通过 |
| `1210-competition-wave` | 60 | F5 1210 对 1000；F10 在 Helper 1020 生成前打断 | 2759 行通过 |
| `1210-competition-1200-normal` | 44 | F5 1210 对 205；F8 1210 反制窗将 205 标记 `moveReversed=1`；1210 完整 52 tick | 2747 行通过 |
| `1210-competition-300` | 44 | F5 1210 对 300；F10 打断 300 | 2759 行通过 |
| `1210-competition-1200-310` | 60 | F5 1210 对 310；F8 反制 310；1210 完整落地 | 2748 行通过 |
| `1210-side-switch` | 40 | P1 前跳越身（F44 转向左），F55–58 以相对后方向完成手势，F58 进入 1210 并命中 | 2701 行通过 |

- `1210-competition-1200` 使用固定引擎 `cc101cd8…`；它与 1200 的互相 trade 需要 `strongGround` 载荷，但同帧受击会从帧末状态清除该载荷。验证器因此改为：仅当原生非 latched 且宿主 payload 缺失时，用宿主自身接触期操作数复算并核对实扣，同时断言原生未 latch。
- `1210-competition-1200-normal/310` 需要 `moveReversed` 与强命令字段，使用扩展引擎 `f461cff3…` 的 `stage32-native-competition-final3`；验证器在 `-1200-` 场景用 `rootRisingTackleStrong`/`helperRisingTackleStrong` 替代弱命令代理，并要求强根或强 Helper 至少一项成立。
- 竞争场景可能在 52 tick 前被打断；强版边界断言仅对完整实例要求 tick 51/52，被打断实例由原生轨迹/接触/路由证明。
- KO 图形夹具：`local-mugen/stage32-ko-probe-r1`。`--hp=1` 的 `1210-hit` 在 L24 令目标 HP=0，产生 `Hit(1)`、`Knockout`、`RoundEnded`，随后逻辑状态固定在 25，`FrameCapture` 连续输出 80 帧 PNG，`FeedbackAudit` 生成 Knockout 反馈。
- 冻结回放：`local-mugen/stage32-frozen-542-r1`，Stage 14–26 全部 `Matched`，总计 542 对 / 65,069 逻辑帧 / 538,586 权威行。
- 最终强版输出：`local-mugen/stage32-vulkan-strong-r13`（13 场）；镜像 `stage32-vulkan-strong-mirror-r2`；模式 2 `stage32-vulkan-strong-mode2-r2`；同种子 `-r14`；弱版 `local-mugen/stage32-legacy-r2-r4`；实时 `stage32-realtime{60,30}-r{3,2}`；像素 `stage32-vulkan-pixels-r1.log`。
