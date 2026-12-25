# 假零第二/一阶段 · 阻塞能力清单与最小运行时需求

所有源码证据来自 `local-mugen/r17/raw/clone-zero-2000/V1.3克隆Zero（2000版）` 原文件行号（与 `local-mugen/r17/parsed/clone-zero-2000.json` 一致；本文件以原文件行号为准）。第二阶段已按用户授权在本分支新增两类通用可选配置（第 1、8 条已实现）；其余共享 BattleCore/导入器需求仍交小月对接，不做未经证据支持的大范围修改。

## 1. 动态伤害 `Ceil` 取整（第二阶段已实现）

- 源码：`Zero2k0.cns` L342（200）、L518（210）、L878（230）、L1559（400）、L1821（430）、L1894（600）、L2370（640）、L1375（260）、L1471（265）、L2776（810 TargetLifeAdd）
  `damage = Ceil((base+var(5))*fvar(1)*1000/145)`；`var(5)` 由 `Zero2k0_-2.cns` L141/L151/L158/L165/L172 设置。
- 已实现：`damageRules.hitDefRounding = "ceil"`（缺省 `"legacy"` 保持旧角色 floor/nearest）；Clone Zero 使用 `baseScale=1000/145`、`attackMultiplier=1/1`；Ceil 在原始表达式位置（含模式倍率）取整，再应用受击方防御/受击修正；零伤害保持 0；投技 `TargetLifeAdd` 在 Ceil 模式同位置 Ceil（27→187），Legacy 投技与飞行道具保持原顺序。
- 贯通 JSON/加载校验/`FighterAuthoringView.DamageRules`/`MoveListRow.HitDefRounding`/AI 估算。
- 回归：`HitDefDamageRoundingTests`（5 项，覆盖正常/反击基数、零伤害、模式倍率、受击修正、投技/飞行道具顺序、JSON/编辑器/出招表）；`CloneZeroImportTests.CounterHitDynamicDamageMatchesSourceCeilFormula`（5C 反击 145、5A 反击 69）。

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
- 现状：NewKOF 用 `counterGraceTicks=10`、`counterAirAttacks=true` 与源公式 counterBase（5C/2C=21→145、5A=10→69）模拟反击；未区分 `var(11)`、`ProjHit`，也不模拟 Ikemen 首帧锁存差异。表中未实测反击值按源公式静态推导。
- 最小运行时能力：按角色配置的反击窗口状态机；如需与 Ikemen 原生逐点一致，还需 HitDef 伤害锁存/State -2 执行顺序的可配置语义（或按招式选择“首帧锁存旧 var(5)”）。
- 回归：`CloneZeroImportTests.CounterHitDynamicDamageMatchesSourceCeilFormula`；原生 `counter_5a_far`/`counter_5c_near`/`counter_2c` 记录 v5/fv1/hitdefDamage/真实伤害。

## 6. HitDef `priority` 与拼招判定

- 源码：`Zero2k0.cns` L342 `priority=3,Hit`、L518 `7,Hit`、L878 `7,Hit`、L1559 `4,Hit`、L1821 `6,Hit`、L1894 `4,Hit`、L2370 `7,Hit`；260 L1380 `6,Hit`；265 L1476 `5,Hit`（见 `specials-audit.json`）。
- 现状：`AttackDefinition` 无 priority 字段；引擎仅保留通用 `allowStrikeClash` 默认 true。
- 最小运行时能力：招式 `priorityLevel/priorityType` 及按优先级结算的拼招规则。
- 回归：`CloneZeroImportTests.UnsupportedSourceMechanicsArePinnedNotSilentlyFaked`。

## 7. 自定义受击状态 `p2stateno 231/232`（230 与 jCD 640）

- 源码：`Zero2k0.cns` L878（230 HitDef `p2stateno=231`、`p2facing=1`）、L2370（640 同）；State 231/232 与 AIR 231（总 21 tick）/232（总 29 tick）。
- 现状：用标准 `launch(8,4.5,重力0.4,倒地29,起身27)` 近似；原生总时长 91 帧一致，但 232 的 29 帧滑行与 AIR 231/232 未播放，水平位移偏小。
- 最小运行时能力：`p2stateno` 自定义受击状态/动画或完整 `LaunchReactionProfile` 曲线。
- 回归：`CloneZeroImportTests.FiveDAndJumpCdUseSourceCustomLaunchReactionPlan`；原生 `hit_230`/`hit_640`。

## 8. CMD `MoveContact=[5,8]` 下界与 `!MoveContact` 空挥取消（第二阶段已实现）

- 源码：`Zero2k0.cmd` L942/L966（2A/2B `StateNo=400/420 && !MoveContact && AnimElem=7,>=0 && AnimElem=15,<0`）；L487–L500 普通技 `MoveContact=[1,3]/[1,5]` 与 `!MoveContact && AnimElem...`；L653 等必杀取消窗口。
- 已实现：`CancelDefinition`/`ReservedCancelDefinition` 新增 `minimumContactAge`（与 maximum 组成闭区间 [min,max]，默认 min=1，沿用 HitPause 冻结的 `MoveElapsedFrames` 接触时钟）与 `requiresWhiff`（仅当前招式实例无命中/防御/反击确认时可取消）；校验、JSON、加载、Authoring、MoveCancelSummary、AI 均已贯通。
- Clone Zero 数据：5A/5B 空挥窗口 7..13（requiresWhiff）；接触窗口 `minimumContactAge=5, maximumContactAge=8`；2A/2B 空挥窗口 11..26（requiresWhiff，含自身重入）。
- 回归：`CancelContactConditionTests`（8 项：命中/防御/空挥、下界/上界、HitPause、重入、6A 残留、校验、ConfirmSatisfied）；`CloneZeroImportTests.UnsupportedSourceMechanicsArePinnedNotSilentlyFaked` 更新为断言精确区间与 requiresWhiff。

## 9. 空中普通技 `Vel X = 0 / != 0` 分支（605/615/625/635）

- 源码：`Zero2k0.cmd` L990/L1002/L1014/L1026/L1038/L1050/L1062/L1074。
- 现状：招式选择无“起手水平速度”条件；仅实装静止版 600/610/620/630 与 jCD 640；移动版 605/615/625/635 未伪造。
- 最小运行时能力：`horizontalVelocityZero`（或通用表达式条件）。
- 回归：`R17CharacterIntegrationTests.IndependentDocumentsLoadThroughAllFormalAuthoringEntryPoints`（当前 19 招集合）。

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
- 现状：未实现墙角反推、连段 0.8 倍；`var(9)` 未精确表达（现有 `rejectsFallingTargets/rejectsLyingTargets` 只是近似，见第 16 条）。
- 最小运行时能力：`-2` 级位置/速度规则或 `cornerPushback`；连段来源状态与击退倍率表达式；角色级 `var(9)` 跨帧锁存/复位（含目标状态 250/255/260/430/640/1005/5120 与 Ctrl/受击态条件）。
- 回归：`CloneZeroImportTests.CornerClampsDefenderAndStillResolvesHit`、`HitstopHitstunKnockbackAndFrictionMatchSource`；原生 `corner_right_hit_210`/`corner_left_hit_210` 等。

## 14. 生命值 1500 与必杀/超必杀/MAX 路由

- 源码：`Zero2k0.cns` `[Data] life=1500`；`Zero2k0.cmd` L477–L836 的 16 条路由。
- 现状：引擎默认 1000 生命，无生命字段；14 条非 260/265 路由全部 blocked，依赖图与全量证据见 `specials-audit.json`（2000 含 30 个 HitDef；1400/1500 Pause；900/950/2000/2100 SuperPause；1000/2100 Helper；1400/2100 Projectile；HitBy/NotHitBy；TargetState/TargetBind/TargetLifeAdd/TargetDrop）。
- 回归：`CloneZeroImportTests.UnsupportedSourceMechanicsArePinnedNotSilentlyFaked`。

## 15. 共享需求交接（小月）

本分支第二阶段仅落地用户授权的两类通用可选配置（HitDef Ceil 取整、minimumContactAge/requiresWhiff），其余共享需求按优先级交小月：

1. 模式状态（Counter/Armor）对伤害、硬直、击退、护甲、削血、过热与能量清零的数据驱动支持。
2. 防御倍率按生命值分段（含 onHit/mulType 生效时机）。
3. `MovementDefinition.airGuardAllowed` 全局空中防御开关。
4. 反击窗口状态机 `var(10)/var(11)`；如需 Ikemen 原生逐点一致，增加 HitDef 首帧伤害锁存/State -2 顺序语义。
5. 260/265 所需：地面向下速度与弹地反应（`LaunchReactionProfile` 地面 DiveSlam/5030→5050→5100→5101→5110→5120）；不可中立选招但可取消匹配的上下文招式路由；`var(9)` 精确锁存；`Width(edge)`；`HitDef priority`；无 `guard.velocity` 时保持既有滑行速度。
6. `p2stateno`/完整 `LaunchReactionProfile` 自定义受击序列；墙角反推；连段击退修正；受击 `animtype` 选图；防御进出/蹲防待机表现。

## 16. State 260/265 幻魔刻翔（第二阶段审计结论：保持未实装）

- 入口与源码：见 `ACCEPTANCE.md` 第 4 节与 `specials-audit.json`；`Zero2k0.cmd` L768–L820（`Command="x" && holdfwd && !holddown`，即前+A）；`Zero2k0.cns` L1323（260）/L1426（265）及全局 -2 L1334–L1353 / L1436–L1449、Width L1355/L1451、PosAdd L1406/L1499、HitDef L1370–L1404 / L1466–L1498、End L1418/L1511。
- 逐帧原生结果：`native-probe.json` 的 `special260_hit`、`special260_whiff`、`special265_from_2a_hit`、`special265_from_5c_hit`、`special265_from_5c_block` 及 `build/clone-zero-native/s260_hit`、`s265_2a_hit`、`s265_5c_hit`、`s265_5c_block`：
  - 260：总 40 tick（19/3/18），P1 x tm17/tm19 由 -70→-62→-57，Active 命中于 rel25，hitdamage/伤害 125，P2 `5000→5030(y=20)→5050(y=41.1)→5100→5101→5110→5120→0`，命中→站立 94 帧。
  - 265：总 34 tick（13/3/18），PosAdd tm12/tm14 由 -70→-62→-54；2A 取消路径 rel20 进入 265、rel33 命中（90）；5C 取消路径 rel56 进入、rel69 命中（90）；命中→站立 30 帧；防御路径 rel57 防住 265（伤害 0，150→151→140），P2 延续 5C 防御滑行速度。
- 最小失败/固定回归：`CloneZeroSpecialBlockersTests.State260And265AreNotFakedInCharacterData`（无占位数据）、`NeutralSixAFallsBackToFiveAUntilState260Exists`（中立 6A 当前回退 5A）、`State260NeedsDownwardGroundVelocityAndGroundBounceReaction`（负击飞/地面 DiveSlam 被拒绝）、`CancelOnlyCommandTargetRoutingIsNotAvailable`（IsFollowUp 不能作取消目标）。共享接口落地后这些断言需翻转并补 260/265 实装回归。
- 未实测结论：265 空中命中分支（`air.velocity -4,-7.5`、`air.hittime=60`、`air.fall=1`、`fall.recover=0`）因 `var(9)` 在接触取消后阻止命中空中目标，正常 1v1 不可达，按源码静态推导登记；260 空中分支同理。
