# 假零第一/二/三/四/五/六/七阶段 · 阻塞能力清单与最小运行时需求

所有源码证据来自 `local-mugen/r17/raw/clone-zero-2000/V1.3克隆Zero（2000版）` 原文件行号（与 `local-mugen/r17/parsed/clone-zero-2000.json` 一致；本文件以原文件行号为准）。第二阶段已按用户授权新增 Ceil 取整、`minimumContactAge`/`requiresWhiff`；第三阶段新增 `counterUsesPreviousState`、独立 `throwRounding`、`cancelOnly`、`guardVelocityDefaultsToGround` 并落地 260/265 取消路由（第 1、5、8、16 条已部分/全部实现）；第四阶段落地 `LaunchGroundSlam`/`AirLaunchVelocityX` 与 260 地面/空中弹地；第五阶段落地 `ApplyImpactBonus` 方向语义、span 反应 profile 选择与加载拒绝、普通弹发射朝向锁存、`FighterState` GroundSlam 不变式，并完成 `var(9)` 真实逐帧审计；第六阶段修复 DiveSlam 弹符号/MAX、GroundSlam 弹地配置加载拒绝与状态计数、高空 Rise/Fall 物理与 Godot 逐帧验收、普通弹非法时间线标志拒绝，并把有证据的 `var(9)` 1v1 子集实装为可选运行时能力（`var9Rule`/`requiresVar9Clear`，未支持条件加载期拒绝；第七阶段进一步把门控移到 `AdvanceHitDefPayloads`、修复 `pauseBool` 冻结时钟、拦截弹/span 载荷标记、验证精确 GroundSlam 快照与源 HitDef ID，第 13/15/16 条已更新）。其余共享 BattleCore/导入器需求仍交小月对接，不做未经证据支持的大范围修改。

## 1. 动态伤害 `Ceil` 取整（第二阶段已实现）

- 源码：`Zero2k0.cns` L342（200）、L518（210）、L878（230）、L1559（400）、L1821（430）、L1894（600）、L2370（640）、L1375（260）、L1471（265）、L2776（810 TargetLifeAdd）
  `damage = Ceil((base+var(5))*fvar(1)*1000/145)`；`var(5)` 由 `Zero2k0_-2.cns` L141/L151/L158/L165/L172 设置。
- 已实现：`damageRules.hitDefRounding = "ceil"`（缺省 `"legacy"` 保持旧角色 floor/nearest）；Clone Zero 使用 `baseScale=1000/145`、`attackMultiplier=1/1`；Ceil 在原始表达式位置（含模式倍率）取整，再应用受击方防御/受击修正；零伤害保持 0。第三阶段将投技取整改为独立显式配置 `damageRules.throwRounding = "ceil"`（缺省 `"legacy"`）：`hitDefRounding` 只影响近战 HitDef，投技 `TargetLifeAdd` 只在 `throwRounding="ceil"` 时 Ceil（27→187）；只开 HitDef Ceil 投技仍 186；飞行道具与旧角色保持原顺序。
- 贯通 JSON/加载校验/`FighterAuthoringView.DamageRules`（`HitDefRounding`/`ThrowRounding`）/`MoveListRow.HitDefRounding`/`MoveListRow.ThrowRounding`/AI 估算。
- 回归：`HitDefDamageRoundingTests`（5 项，覆盖正常/反击基数、零伤害、模式倍率、受击修正、投技/飞行道具顺序与 `throwRounding` 独立性、JSON/编辑器/出招表）；`CloneZeroImportTests.CounterHitDynamicDamageMatchesSourceCeilFormula`（第三阶段对齐原生入口锁存 5C=125、5A=56，源公式 145/69 由 `HitDefDamageRoundingTests` 保留）。

## 2. Counter Mode / Armor Mode 倍率与模式效果（`fvar(1)=1.25`、`var(12)/var(13)`）

- 源码：`Zero2k0_-2.cns` L74/L80 `fvar(1)=1.25/1`；L381/L388 Counter Mode 倒计时；L415/L422 Armor Mode 倒计时；L429 过热 `var(14)=60`；L443 `PowerSet 0`；L554 Helper 8800；L567/L605 招式内 `NotHitBy` 装甲无敌；L665 装甲模式削血无效。
- 招式内效果：`ground.hittime = 9+(var(12)||var(13))*8`、`guard.ctrltime`、`ground.velocity` 额外 1.35、`getpower` 等随模式变化（L342/L518/L878；260/265 的 `guard.velocity`/`ground.velocity`/`air.velocity` 同样含 `var(12)||var(13)`）。
- 现状：`damageRules` 只有常量 `attackMultiplier/defenseMultiplier/hitstunDefenseMultiplier`；引擎无模式期倍率、无护甲吸收、无模式计时。
- 最小运行时能力：招式/受击阶段可读取角色模式状态（或表达式系统），使伤害倍率、硬直、击退、护甲 NotHitBy、削血无效、过热与能量清零可由数据驱动。
- 回归：`CloneZeroImportTests.UnsupportedSourceMechanicsArePinnedNotSilentlyFaked`；`specials-audit.json` 900/950 blocked。

## 3. 按血量变化的防御补正 `DefenceMulSet`

- 源码：`Zero2k0_-2.cns` L86–L136，按 `Life` 区间 1.0 / 0.96 / 0.92 / 0.88 / 0.84 / 0.80 / 0.68 / 0.64 / 0.52 / 0.48；MUGEN 兼容 `onHit=true, mulType=0` 使倍率仅在受击态（MT_H）生效。
- 原生实测：`defense_5a_chain`（P2 初始 1050）：第一击 56（fd=1.0）→ 生命 994 进入 0.96 档，受击态 fd=1.042；第二击在受击态结算 54（1050→994→940）。`counter_5c_near`/`counter_2c` 第一击 125 用 fd=1.0，命中后 fd 变 1.042。
- 现状：`damageRules.defenseMultiplier=1/1` 为常量（满血档），无法按当前生命值切换；连段伤害与原生有偏差。
- 最小运行时能力：防御倍率按生命值分段求值（或通用表达式求值）并在受击态按 onHit 规则生效。
- 回归：`CloneZeroImportTests.DamageRoundingAndUnmodeledSourceVariablesArePinnedNotFaked`（断言 `defenseMultiplier=1/1`）；原生 `defense_5a_chain` 记录完整证据。

## 4. `NoAirGuard` 全局空中防御禁止

- 源码：`Zero2k0_-2.cns` L56 `AssertSpecial flag=NoAirGuard`。
- 现状：`movement.shortHopCanGuard=false` 只禁止小跳/影跳；普通大跳空中防御仍允许。
- 最小运行时能力：`MovementDefinition.airGuardAllowed`（或等价开关）。
- 回归：`CloneZeroImportTests.MovementAndGuardDataMatchSourceConstants`、`UnsupportedSourceMechanicsArePinnedNotSilentlyFaked`。

## 5. 反击窗口 `var(10)/var(11)` 精确语义与 Ikemen `Time=0` 锁存顺序

- 源码：`Zero2k0_-2.cns` L287（`P2MoveType=A` 开启）、L295（递增）、L301（`var(10)>10 && P2MoveType!=A && ProjHit=0` 或 `var(11)` 重置）、L349（命中后 `var(11)=1`）；`var(5)` 组 L141–L172。
- 原生实测（第二阶段）：Ikemen 执行顺序为 State -2 → `stateChange2()` → 当前 State，进入招式首帧 State -2 仍见旧 StateNo，`var(5)` 第 2 帧才写入；而普通技 HitDef 在 `Time=0` 首帧锁存伤害。因此 `counter_5c_near`/`counter_2c` 命中帧 `var(5)=3`、`fvar(1)=1`，但 `HitDef.hitdamage=125`、真实伤害 125；`counter_5a_far` `var(5)=2`、hitdamage/真实 56。
- 第三阶段已实现入口帧锁存：通用 opt-in `HitDefExecution.CounterUsesPreviousState`（JSON `retainedHitDef.counterUsesPreviousState`，缺省 false）；假零 17 普通技配置 `retainedHitDef ticks=[0]` + 该开关。首帧 HitDef 按上一状态资格读取 var(5)（上一状态非反击状态时置 0），后续 tick 重新执行 HitDef 仍读取当前 State -2 已见新状态的 CounterAge；同时保留 `DamageRules.Ceil` 数学公式（`HitDefDamageRoundingTests`）。假零 5C/2C 反击=125、5A 反击=56 已对齐原生；同步起手/连招/取消/重新执行 HitDef 均有回归。
- 仍阻塞：`var(10)/var(11)` 精确 10 帧窗口与 `ProjHit` 区分、`var(5)` 按源状态表/复位条件（MoveHit 等）的完整状态机；当前用 `counterGraceTicks=10` 与“上一状态含 DynamicDamage”近似 var(5) 资格。表中未实测反击值按源公式静态推导。
- 最小运行时能力：按角色配置的反击窗口状态机（含 ProjHit/var(11) 与每状态 var(5) 表）；当前已满足入口锁存需求。
- 回归：`CloneZeroImportTests.CounterHitDynamicDamageMatchesSourceCeilFormula`、`CounterLatchFollowsSourceEntryStateAcrossCancelAndSimultaneousStart`；`PersistentHitDefTests.EntryCounterUsesPreviousStateButLaterHitDefExecutionUsesCurrentCounter`；原生 `counter_5a_far`/`counter_5c_near`/`counter_2c` 记录 v5/fv1/hitdefDamage/真实伤害。

## 6. HitDef `priority` 与拼招判定

- 源码：`Zero2k0.cns` L342 `priority=3,Hit`、L518 `7,Hit`、L878 `7,Hit`、L1559 `4,Hit`、L1821 `6,Hit`、L1894 `4,Hit`、L2370 `7,Hit`；260 L1380 `6,Hit`；265 L1476 `5,Hit`（见 `specials-audit.json`）。
- 现状：`AttackDefinition` 无 priority 字段；引擎仅保留通用 `allowStrikeClash` 默认 true。
- 最小运行时能力：招式 `priorityLevel/priorityType` 及按优先级结算的拼招规则。
- 回归：`CloneZeroImportTests.UnsupportedSourceMechanicsArePinnedNotSilentlyFaked`。

## 7. 自定义受击状态 `p2stateno 231/232`（第八阶段已实装于 230 / 250 / 255 / 640）

[第八阶段独立复审](stage8-review/REVIEW.md)补充了暂停可动时间、5120 退出免疫和投射物配置门禁的结果。

- 源码：`Zero2k0.cns` 230（L878 附近）、250、255、640 的 HitDef 均为 `p2stateno=231, p2facing=1, fall=1, fall.recover=0`（230 未显式写 `fall.recover`），`pausetime=11,11`、`guard.pausetime=11,9`、`guard.ctrltime` 230=17、250/255/640=21；231 `type=A, movetype=H, physics=N`（`NotHitBy SCA`、`AnimElem=13` VelSet(-8,-4.5) + VelAdd y .4、`PosY>=0 && VelY>0` 转 232）；232 `type=L, movetype=H`（`velset=-4,0`、29 帧、`VelAdd x=.1` 至 `AnimElem=21` 后 `VelSet x=0`）；Alive 起身走 `5120`（27 tick）。231/232/5120 均带 `NotHitBy SCA`。
- 第八阶段实装：可选 `LaunchReactionProfile.AirCombo`（本地 opt-in `launchReaction.airCombo`）与离散精确方程 `ScriptedLaunchLanding.AdvanceAirCombo`（231 `Ticks=0..`、232 `Ticks=1..29`、5120 `Ticks=1..27`；地面目标 231 为 35 个非冻结快照后接 232/5120，共 91 个 Advance 到站立；空中目标保留进入高度，231 可延长到 40/43/46 拍等）；`FighterState.Validate` 与 `IsExactAirComboSnapshot` 对每阶段 `Ticks/VelocityX/VelocityY/PositionY/Stun` 做精确快照校验；232 映射本地 `LogicState=Knockdown`、5120 映射 `Wakeup`；本地 AirCombo 期间免疫 Strike/Projectile/Throw（对应 SCA）。AIR 231/232/5120 通过 `binding.json` 新 clip `air_combo_231(loop=False)`/`air_combo_232(loop=True)`/`air_combo_5120(loop=True)`（`clock='phase'`）与 `FighterVisual` 专用早分支逐帧播放（对原生 trace `ae` 0 不一致）。
- 配套修正：230/640 不再用旧通用 fall/bounce 近似，命中 `hitstopByOutcome` 改为本地 `(attacker=10, defender=0)`（对齐 trace `hp=10..0` 与 231 不被 `HitstopRemainingFrames` 冻结而靠 `sh` 的采样事实），block 保持 `(10, 9)`。
- 仍未伪造 / 已记录的差异：
  - 原生 KO 后 232 走 `5150`（无 `5120` 起身），本地沿用全局回合 KO 生命周期（默认 `playRoundEndOutro=true` 在 `koDetected` 拍经 `ForceKnockoutFall` 转为本地 `Knockdown(Stun=240, LaunchReaction=null)` 并清 `Var9Latch`；非 outro 模式在 `Round.IsFinished` 后终局冻结）。不伪造 5150。
  - 原生 `lf`/`pw` 在 `before-command` trace 比进入 231 的快照晚 1 拍写入；本地在命中结算快照一次性提交伤害与气量（测试按 `trace[rel+1].lf` 与最终净额对拍，不伪造延迟）。
  - 255 命中前 255 的 `NotHitBy` 窗口（`AnimElem = 8, < 0`）已按本地 `MoveElapsedFrames` 0..12 精确表达；通用 `priority=7,Hit`、`AttackDist`、按血量防御分档仍由通用机制组负责，未在本地伪造近似。
- 回归：`CloneZeroAirComboTests`（含 `air-combo-native.json` 23 例逐帧本地回放 0 位置/时钟/姿态偏差）、`CloneZeroImportTests.FiveDAndJumpCdUseSourceCustomLaunchReactionPlan`；原生 `hit_230`/`hit_640`/`hit_250` 及 8 个 `air_combo_replay`、3 个 `air_combo_ko` 场景（`native-probe.json`）。

## 8. CMD `MoveContact=[5,8]` 下界与 `!MoveContact` 空挥取消（第二阶段已实现；第三阶段修正兼容性）

- 源码：`Zero2k0.cmd` L942/L966（2A/2B `StateNo=400/420 && !MoveContact && AnimElem=7,>=0 && AnimElem=15,<0`）；L487–L500 普通技 `MoveContact=[1,3]/[1,5]` 与 `!MoveContact && AnimElem...`；L653 等必杀取消窗口。
- 已实现：`CancelDefinition`/`ReservedCancelDefinition` 新增 `minimumContactAge`（与 maximum 组成闭区间 [min,max]，默认 min=1，沿用 HitPause 冻结的 `MoveElapsedFrames` 接触时钟）与 `requiresWhiff`（仅当前招式实例无命中/防御/反击确认时可取消）；校验、JSON、加载、Authoring、MoveCancelSummary、AI 均已贯通。
- 第三阶段兼容修复：旧反击确认（未配置 min/max）恢复 `frame > reversal.Frame`，不再附加有效年龄≥1；只配置 maximum 保留历史 age≥1；显式 min/max 闭区间。AI 同招空挥仅 `requiresWhiff` 明确启用；旧角色同招命中确认规则空挥不触发。
- Clone Zero 数据：5A/5B 空挥窗口 7..13（requiresWhiff）；接触窗口 `minimumContactAge=5, maximumContactAge=8`；2A/2B 空挥窗口 11..26（requiresWhiff，含自身重入）；第三阶段新增 12 个地面普通技 → 265 `MoveContact=[1,3]/[1,5]`、265 自身重入 `[1,5]`、265 空挥 `AnimElem=8..9` → 260、普通技空挥窗口 → 260（见第 16 条）。
- 回归：`CancelContactConditionTests`（10 项：命中/防御/空挥、下界/上界、HitPause、重入、实际注册 6A 的失效/残留/重入、旧反击语义与 min/max、校验、ConfirmSatisfied、编辑器字段）；`AiGeneralTests.SameMoveWhiffCancel_OnlyRequiresWhiffChangesLegacyAiBehavior`；`CloneZeroImportTests.UnsupportedSourceMechanicsArePinnedNotSilentlyFaked` 更新为断言精确区间与 requiresWhiff。

## 9. 空中普通技 `Vel X = 0 / != 0` 分支（605/615/625/635）

- 源码：`Zero2k0.cmd` L990/L1002/L1014/L1026/L1038/L1050/L1062/L1074。
- 现状：招式选择无“起手水平速度”条件；仅实装静止版 600/610/620/630 与 jCD 640；移动版 605/615/625/635 未伪造。
- 最小运行时能力：`horizontalVelocityZero`（或通用表达式条件）。
- 回归：`R17CharacterIntegrationTests.IndependentDocumentsLoadThroughAllFormalAuthoringEntryPoints`（当前 21 招集合，含 260/265）。

## 10. 投技时间线耦合与 810 尾部/空挥转换

- 源码：`Zero2k0.cns` State 810 `TargetLifeAdd AnimElem=14`（AIR 810 tick 49）、`TargetBind` 元素 1..12；State 820 `AnimElem=9`（tick 47）`VelSet -10,20`、`Turn`，落地 `ChangeState 822`（tick 53）；State 822 `VelSet -4,-6`、`VelAdd y .4` → `SelfState 5100`；State 800 `AnimTime=0` → `ChangeState 215/235`。
- 已实现：捕获 53、第 49 tick 伤害 187、第 53 tick 释放、抓取→站立 162 帧；原生 C/D 均实测一致（`throw_C_hit`/`throw_D_hit`）。
- 仍阻塞：810 tick 54..77 尾部动画；800 空挥转 215/235 少 1 tick 800；820/822 动画用 `state820`/`state822`，5100/5101 弹地用延长倒地帧近似。
- 最小运行时能力：锁定结束后继续驱动攻击者恢复动画；伤害/释放事件按源不同 tick 解耦；`p2stateno` 弹地序列。
- 回归：`CloneZeroImportTests.CommandThrowGrabsDamagesReleasesAndRecovers`、`CommandThrowWhiffsOutsideRangeAndAgainstHitstun`、`ThrowWhiffReturnsToControlQuickly`。

## 11. 后撤水平减速模型（`VelAdd x .4`）

- 源码：`Zero2k0_common.cns` State 105 `VelSet x=-9.2,y=-4.2`、`VelAdd x=.4,y=.60`；State 106 落地。
- 现状：`AdvancedMovementDefinition` 只有乘法 `backDashHorizontalRetention`；以 0.946 最佳拟合。
- 最小运行时能力：后撤水平加法减速（`horizontalDecelPerFrame`）或通用速度脚本。
- 回归：`CloneZeroImportTests.MovementAndGuardDataMatchSourceConstants`、`WalkingJumpingRunningAndBackDashUseSourceParameters`。

## 12. 防御进出状态、蹲防待机与受击 `animtype` 选图

- 源码：`Zero2k0_common.cns` State 120/121、130/131、140/141、150/151（anim 150）、152/153（anim 151）；State 5000 按 `animtype` 选 5000/5010/5020/5030/5050/5070 等。
- 现状：已绑定 130/150/151；无 guard entry/exit，不区分 animtype（统一 `hurt=5000`）；蹲防待机 131 仍显示 `crouch`。
- 最小运行时能力：防御进出过渡、蹲防待机 clip、按 `animtype/groundtype` 选受击 clip。
- 回归：`R17CharacterIntegrationTests.IndependentDocumentsLoadThroughAllFormalAuthoringEntryPoints`、`CloneZeroImportTests.NativeHitAndBlockDurationsAreMatched`。

## 13. 墙角反推、连段击退修正与 `var(9)` 空中连击限制

- 源码：`Zero2k0_-2.cns` L488/L502/L517/L536（`BackEdgeBodyDist<=10` 反推）；`Zero2k0.cns` L342/L1559 等 `ground.velocity` 连段 0.8 倍；`Zero2k0_-2.cns` L247/L274 `var(9)` 设置/复位；260/265 HitDef L1372/L1468 `!var(9)`。
- 现状：未实现墙角反推、连段 0.8 倍；`var(9)` 的**可选 1v1 最小子集已实装并在第七阶段修正边界**：门控位于真实 HitDef controller 执行/锁存 `AdvanceHitDefPayloads`（无 payload 即不出框/不命中；已合法安装 payload 不因后续 latch 销毁；同 identity 的 `sourceHitDefId`/`requiresVar9Clear` 一致性强制），普通 HitPause 按 `ignorehitpause=1` 继续计算，而 `pauseBool=true`（SuperPause 冻结席或发起者 movetime 用尽、ScriptedPause、MAX activation 冻结拍）冻结 latch；快照版本 30。原生 116 例严格双方时间线门禁（P1 实际 **31** 例非零、P2 全 **0**；严格拒绝 bool/float 冒充 int，`test_native_gate.py` **12** 项通过），门禁证据见 `hitdef-audit.json` 与 `native-probe.json`。仅转换原包确有 `type=HitDef` `ID` 的列表：移除无 HitDef 证据的 `2030` 与非 HitDef 的 Projectile ID `2410..2427`，这些源条件连同 `EnemyNear(var(58))` 搭档复位、`var(11)` 复位、`P2StateNo=1005` 设置、`NumPartner`、多目标与一切 projectile HitDef 的 var(9) 保持阻塞并在 loader/构造器拒绝伪造标记。KO 清 latch 仅为本地回合生命周期约束；原生 `special260_ko` 实际在 rel26 置 1、P2 于 rel39 进入 5100 `L` 后 rel40 清零。完整 116 例 `native-probe.json` 仍确认地面 265 命中（StateType S）与 `reentry_265` 不锁存，空中首次命中帧 latch=0、次帧锁存。- 最小运行时能力：`-2` 级位置/速度规则或 `cornerPushback`；连段来源状态与击退倍率表达式；`var(9)` 剩余未支持条件（搭档/var(11)/`P2StateNo=1005`/`NumTarget(2030)`/Projectile ID `2410..2427`/`NumPartner`/projectile HitDef）仍需通用 State -2 变量系统、多目标/target 追踪与 Projectile HitDef controller 能力。已实装 1v1 子集见第 16 条与 `ACCEPTANCE.md` 第 12.3、13 节；不以 `rejectsFallingTargets/rejectsLyingTargets` 近似，也不以“目标在空中/后续 latch”过滤已安装 HitDef。
- 回归：`CloneZeroImportTests.CornerClampsDefenderAndStillResolvesHit`、`HitstopHitstunKnockbackAndFrictionMatchSource`；原生 `corner_right_hit_210`/`corner_left_hit_210` 等。

## 14. 生命值 1500 与必杀/超必杀/MAX 路由

- 源码：`Zero2k0.cns` `[Data] life=1500`；`Zero2k0.cmd` L477–L836 的 16 条路由。
- 现状：引擎默认 1000 生命，无生命字段；14 条非 260/265 路由中 700/750 已于第九阶段实装（含 705/755 防御取消变体，见第 17 条），其余 12 条仍 blocked（依赖图与全量证据见 `specials-audit.json`；2000 含 30 个 HitDef；1400/1500 Pause；900/950/2000/2100 SuperPause；1000/2100 Helper；1400/2100 Projectile；HitBy/NotHitBy；TargetState/TargetBind/TargetLifeAdd/TargetDrop）。
- 回归：`CloneZeroImportTests.UnsupportedSourceMechanicsArePinnedNotSilentlyFaked`。

## 15. 共享需求交接（小月）

本分支第二/三/四阶段落地用户授权的通用可选配置（HitDef Ceil 取整、独立 throwRounding、minimumContactAge/requiresWhiff、counterUsesPreviousState、cancelOnly、guardVelocityDefaultsToGround、GroundSlam 地面砸地弹地与 AirLaunchVelocityX），其余共享需求按优先级交小月：

1. 模式状态（Counter/Armor）对伤害、硬直、击退、护甲、削血、过热与能量清零的数据驱动支持。
2. 防御倍率按生命值分段（含 onHit/mulType 生效时机）。
3. `MovementDefinition.airGuardAllowed` 全局空中防御开关。
4. 反击窗口状态机 `var(10)/var(11)`（含 ProjHit 与每状态 var(5) 表）；入口帧 HitDef 锁存已由 `counterUsesPreviousState` 实现。
5. 260/265 剩余：`Width(edge)`；`AttackDist`；`HitDef priority`；模式变量 `var(12)/var(13)`；`var(9)` 已实装并在第七阶段修正控制器执行门控与 `pauseBool` 时钟的 1v1 可选子集（116 例、31 例 P1 非零严格门禁），仅未支持/无 HitDef 证据条件（搭档/var(11)/P2StateNo=1005/`NumTarget(2030)`/Projectile ID `2410..2427`/`NumPartner`/projectile HitDef）继续阻塞并被拒绝。260 地面/空中向下速度与 5030→5050→5100→5101→5110→5120 已由第四阶段 `LaunchGroundSlam` + `AirLaunchVelocityX` 实装；取消专用路由由 `cancelOnly` 实现；省略 `guard.velocity` 由 `guardVelocityDefaultsToGround` 实现（Ikemen `char.go:946` 默认取 ground.velocity.x，不是保持旧滑行速度；近战/普通弹/timeline span 均使用 `EffectiveBlockKnockback`，显式 0 与省略字段语义分离）。
6. `p2stateno`/完整 `LaunchReactionProfile` 自定义受击序列；墙角反推；连段击退修正；受击 `animtype` 选图；防御进出/蹲防待机表现。

## 16. State 260/265 幻魔刻翔（第六阶段：1v1 var(9) 子集初版、DiveSlam/GroundSlam 修正；第七阶段：var(9) 控制器执行门控/pauseBool/源 ID 核实与精确快照修正；Width/AttackDist/priority 等仍阻塞）

- 入口与源码：见 `ACCEPTANCE.md` 第 4、9 节与 `specials-audit.json`；`Zero2k0.cmd` L768–L820（`Command="x" && holdfwd && !holddown`，即前+A）；`Zero2k0.cns` L1323（260）/L1426（265）及全局 -2 L1334–L1353 / L1436–L1449、Width L1355/L1451、PosAdd L1406/L1499、HitDef L1370–L1404 / L1466–L1498、End L1418/L1511；Ikemen `char.go:946` `ifnanset(&hd.guard_velocity[0], hd.ground_velocity[0])`。
- 第三阶段已实装：
  - 通用 `MoveDefinition.CancelOnly`（JSON `cancelOnly`）：`FindMoves` 排除、`FindCancelMoves` 包含；贯通加载/校验/编辑器/出招表/AI/恢复缓冲。不借用 `IsFollowUp`。
  - 6A 共享指令（前+LP，priority 6，`preserveDuringHitPause=true`，`bufferLifetimeFrames=2`）：中立/行走/跑步/镜像朝向选 260；12 个地面普通技按 `MoveContact=[1,3]`（200/205/220/225）或 `[1,5]`（210/215/230/235/400/410/420/430）命中/防御取消到 265；265 自身重入 `[1,5]`；265 空挥 `AnimElem=8..9` 转 260；普通技空挥窗口转 260；Down+Forward+LP 不误入 6A。
  - 260/265 数据：AIR 260 起手19/生效3/收招18（总40），PosAdd tick15/17，HitDef tick19，动态伤害 18/21 Ceil=125，height High，blockKnockback 10.35；AIR 265 起手13/生效3/收招18（总34），PosAdd tick9/11，HitDef tick13，动态伤害 13/16 Ceil=90，height Mid，`groundKnockback=10.35`/摩擦0.85，`blockKnockback` 省略 + `guardVelocityDefaultsToGround=true`（省略 guard.velocity 默认取 ground.velocity.x；显式 0 保持 0，`GuardVelocityDefaultsTests`）。假零配置 `continueGroundGuardWhileHeld=true` 支持 5C 防御后 265 第二段防御。
  - 第四阶段实装 260 地面/空中砸地弹地：`LaunchGroundSlam` opt-in（BounceStartDepth=20、BounceEndDepth=12、ImpactHorizontalRetention=3/4、LyingHorizontalRetention=17/20）+ `AirLaunchVelocityX=-2` + `launchVelocityX=20/17`、`launchVelocityY=20`、`launchGravity=0.55`、`knockdownFrames=30`、`wakeupFrames=27`、`forceKnockdown=true`；`ScriptedLaunchLanding.AdvanceGroundSlam` 逐帧复现 Shake(hitstop 10/11, 防御 10/9)→Lift(5030)→Fall(5050)→Impact(5100×4)→Bounce(5101×19, 5160)→LyingImpact(5170×3)→Lying(5110×27)→Wakeup(5120×27)；绑定 `launch_*` clips 对应源 AIR 动作；`ApplySeparation` 对 GroundSlam Bounce 按源 StateType=L 参与地面推挤。265 `hitstun=19`、`blockstun=18`、hitstop 10/11、10/9。
  - 功能回归：`CloneZeroSpecialRoutingTests`（29 项）、`CloneZeroGroundSlamTests`（7 项，逐帧 95 行/空中/镜像墙角/空挥/265 30/27/44 帧/绑定动画）、`CloneZeroCounterLatchTests`（5 项，取消/次帧退出/同帧进入/5C→265/重入）、`CancelOnlyRoutingTests`（7 项）、`GuardVelocityDefaultsTests`（4 项）固定通用 opt-in 与歧义；`CloneZeroSpecialBlockersTests` 更新为路由/编辑器/出招表/新 opt-in 校验回归。
  - 原生逐事件/逐帧：`special265_from_2a_hit` 56@sourceFrame9 + 90@sourceFrame33 =146；`special265_from_5c_hit` 125@12 + 90@69 =215；`special265_from_5c_block` 双 guard 事件 f12/f57、生命 1500 不变；`special260_hit` 125@sourceFrame25，P2 `5000(12行)→5030(y=20)→5050(y=41.1)→5100(4)→5101(19)→5110(3+27)→5120(27)→0`，共 86 例；`counter_cancel_5a_5b`/`counter_exit_5a_5b` 69、`counter_same_frame_5c` 双 125、`counter_5c_cancel265` 125+90、`reentry_265` 56+90+90。门禁逐帧/逐事件校验与 9 项负例见 `test_native_gate.py`。
- 仍阻塞（未伪造；阻塞断言不是功能验收）：
  - `var(9)` 1v1 可选最小子集已实装并经第七阶段修正（`SourceVar9Rule`/源核实的 `sourceHitDefId`/`requiresVar9Clear`/`FighterState.Var9Latch`/`LastReceivedHitDefId`；门控在 `AdvanceHitDefPayloads` 执行/锁存拍而非每帧攻击框；`pauseBool` 全局暂停冻结 latch，普通 hitstop 仍按 `ignorehitpause=1` 运行；116 例严格门禁中 P1 31 例非零、P2=0，12 项 Python 门禁测试通过；`CloneZeroStage7Tests`/`CloneZeroVar9Tests` 固定 Time=0、260/265 执行拍、多框共 identity、重入/取消、HitPause/SuperPause/MAX/ScriptedPause、两席镜像、精确 `LastReceivedHitDefId` 回放快照与本地 KO 生命周期清除）。未支持/无 HitDef 证据并保持阻塞的条件：`EnemyNear(var(58))` 搭档复位、`var(11)=[1,2]`、`P2StateNo=1005` 设置、`NumTarget(2030)`（原包无 ID=2030 HitDef）、`NumPartner`、Projectile ID `2410..2427` 排除及一切 projectile HitDef 的 var(9)（弹 `hit` 写 `requiresVar9Clear`/`sourceHitDefId` 会在构造器与 loader 直接拒绝）。
  - `Width(edge=20,0)`、`AttackDist(0)`、`HitDef priority`（260 `6,Hit`、265 `5,Hit`）、模式变量 `var(12)/var(13)` 对 guard/ground/air velocity 与硬直的影响（交小月独立推进）。
  - 265 命中/防御使用通用 Hitstun/Blockstun：时长（30/27 行）与 265 动作 44 帧已对齐，但原生 P2 5000/5001、150/151 的逐帧动画绑定未逐帧等价；265 命中后击退位置/恢复帧未逐帧对齐。
- 未实测结论：265 空中命中分支（`Zero2k0.cns` L1491 `air.velocity=-4-(var(12)||var(13)),-7.5`、L1487–L1489 `air.hittime=60/air.fall=1/fall.recover=0`）因 `var(9)` 在接触取消后阻止命中空中目标，正常 1v1 不可达，按源码静态推导登记；260 空中分支第四阶段已实测并接入（`special260_air_hit`）。

## 17. 紧急回避 State 700/705/750/755（第九阶段已实装并经双席/边界/投技/墙角/Godot 补证；剩余阻塞保留）

[择取后复验](stage9-review/INTEGRATION.md)记录了双方显式启用的墙角规则、按招式启用的末拍控权、普通硬直与震停的共用 Down 门控，以及满气待入账奖励的版本化快照要求。

- 源码：`Zero2k0.cmd` L742–765（`a+b` = `x+a` 或 `z`；`700=!holdback`、`750=holdback`；`!(a+b+c||holddown)`；`Ctrl||StateNo=[100,101]`；`150/152 && Power>=1000 && !var(12)&&!var(13)`）；`Zero2k0.cns` L2409–2686（`anim=700/750+(PrevStateNo=150||152)*5`、`PlayerPush=0`、`HitBy SCA,AT @AnimElem<9`、`NotHitBy SCA` 取消版全程、`Pause(10,10)`/`PowerAdd=-1000`、VelSet 5.5/-7.5 与 6/-9、`CtrlSet AnimTime=-1`、End `AnimTime=0 ctrl=1`）；AIR 700/750 33 tick、705 35 tick、755 34 tick。
- 已实装：命令 `DodgeForward/DodgeBack` 与防御取消 `DodgeGuardForward/DodgeGuardBack`；`Special700/750`（8/17/8）与 `Special705/755`（5/24/6、5/23/6）；精确 `positionSteps`（含原生 0.85 摩擦尾步）、`playerPushOffFromFrame=0` 默认分离跳过推挤、普通版 `Strike|Projectile` 免疫 0..23、取消版 `All` 全程免疫、`SuperPause(10,10)`、一次 `powerCost=1000`、音效/绑定/出招表、`controlReturnsAt=总拍数-1`。
- 复审补证（`dodge-native.json` 44 例，`CloneZeroDodgeTests` 45 项）：P1/P2 双席普通回避（前/后/镜像/奔跑入/蹲姿拒绝）、双方位置/朝向/推挤逐帧；对手移动穿身；右墙角部分触墙（1000/968.175）、右墙角钉墙（970/1000）、左墙镜像（-1000/-968.175）；150 k13..k22 首末窗口与 k12/k23 拒绝；152 松开 Down 首末窗口接受、持续按住 Down 拒绝、k12/k23 拒绝；气量 980/999/1000 首末窗口边界（k13 按奖励前原气量、k14+ 按当前气量）；首次按 Back 预按触发普通 750、防御起始后按住不取消、重复按不二次扣气、退出后新按普通 750、按住跨退出不重触发；真实命令投技抓普通 700（活跃/收招段、双席）、真实 Throw800 对 705/755 免疫（P2 实际入 Throw800 尝试，不产生 ThrowHit/ThrowDamage）；`CtrlSet` 末拍返还控制（末拍输入有效、提前一拍输入被丢弃）；Godot 真实壳 `J+U` 触发 700，`move_700` action 700 tick0..32 与帧表逐拍一致（`godot-dodge-audit.json`）。
- 本轮修复：`forbidHeldDown`（源 `!holddown`）、预按和弦仅在上帧已按 Back 时吞掉、`legacyAutoTurn`（源 MUGEN<1.0：帧起始位置+整数截断、退出同拍新位置转身）、墙角分离按 Ikemen pushDetection 等权公式、`controlReturnsAt` 末拍语义与退出拍丢弃锁定缓冲/恢复输入。640/610 共用积分残值与通用积分/气量上限规则未改。
- 仍阻塞 / 已知差异（未伪造）：
  - 4 键引擎无法输入 6 键别名 `z`/`c`；CMD `var(2)=13/14/15` 原包无写入（静态不可达，不建模）；模式门控 `!var(12)&&!var(13)` 无模式系统；`AfterImage`/`EnvColor`/`Explod 8000` 表现控制器未渲染。
  - 既有奔跑相位：`dodge_from_run` 自 rel13 起本地比原生少一个 `1621/256` 步长（700 自身相对位移/时长精确，测试显式断言常量偏移，未改通用奔跑时钟）。
  - 双席满气首拍取消时，原生先扣 1000 再入账已挂起的奖励，得到 2020。本地在防御结算时已按 `MaxPower=3000` 钳制，取消后为 2000。双席末拍均为 2000。P2 的 980/999/1000 首末拍矩阵与本地一致。[脱敏补采记录](stage9-review/guard-cancel-meter-native.json)
  - 本地 `Throw800C/D` 为 1 拍 Startup 的既有近似：抓取状态行比原生即时 810/820 晚 1 行；测试在原生抓取行后转以 `ThrowHit/Thrown/ThrowDamage` 与免疫事件验收，不声称 810/820/822 逐帧等价。
  - Godot 真实动画只采普通 700；705/755 防御取消、152 蹲防取消、投技命中/免疫未做 Godot 壳逐帧采样。
- 下一条必杀路由核查（均未具备运行时能力，未实现/未伪造）：900/950 需模式计时 `var(12)/var(13)`、模式倍率/护甲/NoFG/EnvColor/Explod；1000/2100 需 Helper 实体与状态机；1100/1200/1300/1500 需 7 段多 HitDef 的 `var(6)/fvar(2)` 动态缩放与 TargetState 1005/1006/1501/1502 自定义受击状态（及 Width/AttackDist/PosAdd/TargetBind/TargetLifeAdd 等）；1400 需 Projectile + TargetDrop/TargetState + 1406 Pause/GameTime；2000 需 30 个 HitDef、多段 TargetState/TargetDrop、SuperPause/PosSet/AssertSpecial/多状态脚本。对应源码见 `specials-audit.json` 与 `ACCEPTANCE.md` §15.4。

[State 1000 专项](STATE_1000.md)列出了六段 HitDef、目标状态重定向，以及 9000 经 HitOverride 到 9001 的依赖和对应验收。

