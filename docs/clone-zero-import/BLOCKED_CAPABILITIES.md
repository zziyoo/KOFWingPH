# 假零第一阶段 · 阻塞能力清单与最小运行时需求

所有证据来自 `local-mugen/r17/raw/clone-zero-2000/V1.3克隆Zero（2000版）` 的原文件行号（由 R17 解析产物 `local-mugen/r17/parsed/clone-zero-2000.json` 定位，行号与原文一致）。共享 BattleCore/导入器改动不在此分支直接修改，按约定交小月对接；本分支只做角色数据、审计与可执行回归。

## 1. 动态伤害 `Ceil` 取整（5C/2C 反击差 1 点）

- 源码：`Zero2k0.cns` L342（State 200）、L518（State 210）、L878（State 230）、L1559（State 400）、L1821（State 430）、L1894（State 600）、L2370（State 640）
  `damage = Ceil((8+var(5))*fvar(1)*1000/145)` 等；`var(5)` 由 `Zero2k0_-2.cns` L141/L151/L158/L165/L172 设置（2/3/8/10/8）。
- 现状：`DynamicDamageRules` 只有 floor 乘算 + 最近舍入。我们选用 `baseScale=7/1`、`attackMultiplier=125/126`，对全部普通/反击基数除 `21` 外精确命中；基数 21（5C/2C 反击）引擎 146，源/原生 145。
- 最小运行时能力：动态伤害表达式或可配置取整模式（Ceil），或允许 `damageRules` 按招式覆盖换算。
- 可执行回归：`CloneZeroImportTests.CounterHitDynamicDamageMatchesSourceExceptCeilRoundingOnBasis21`（同时验证 5A 反击 69 精确、5C 反击 146 并登记差异）。

## 2. Counter Mode / Armor Mode 倍率与模式效果（`fvar(1)=1.25`、`var(12)/var(13)`）

- 源码：`Zero2k0_-2.cns` L74/L80 `fvar(1)=1.25 / 1`；L381/L388 Counter Mode 倒计时；L415/L422 Armor Mode 倒计时；L429 过热 `var(14)=60`；L443 `PowerSet 0`；L554 Helper 8800；L567/L605 招式内 `NotHitBy` 装甲无敌；L665 装甲模式削血无效。
- 招式内效果：`ground.hittime = 9+(var(12)||var(13))*8`、`guard.ctrltime = ...`、`ground.velocity` 额外 `1.35`、`getpower` 等，全部随模式变化（如 `Zero2k0.cns` L342/L518/L878）。
- 现状：`damageRules` 只有常量 `attackMultiplier/defenseMultiplier/hitstunDefenseMultiplier`；引擎无模式期倍率、无护甲吸收、无模式计时。
- 最小运行时能力：招式/受击阶段可读取角色模式状态（或表达式系统），使伤害倍率、硬直、击退、护甲 NotHitBy、削血无效、过热与能量清零可由数据驱动。
- 可执行回归：`CloneZeroImportTests.UnsupportedSourceMechanicsArePinnedNotSilentlyFaked`（断言未伪造模式指令/MAX 招式/常量倍率）；`Zero2k0_-2.cns` 对应路由已记入 `specials-audit.json`（900/950 为 blocked）。

## 3. 按血量变化的防御补正 `DefenceMulSet`

- 源码：`Zero2k0_-2.cns` L86–L136，按 `Life` 区间 1.0 / 0.96 / 0.92 / 0.88 / 0.84 / 0.80 / 0.68 / 0.64 / 0.52 / 0.48。
- 现状：`damageRules.defenseMultiplier` 为常量 1（满血档），无法随当前血量切换；因此后续连段中假零受到的伤害与原生会偏差。
- 最小运行时能力：防御倍率按生命值分段求值（或通用表达式求值）。
- 可执行回归：`CloneZeroImportTests.DamageRoundingAndUnmodeledSourceVariablesArePinnedNotFaked` 断言 `defenseMultiplier == 1/1`，未用每招常量伪装。

## 4. `NoAirGuard` 全局空中防御禁止

- 源码：`Zero2k0_-2.cns` L56 `AssertSpecial flag=NoAirGuard`。
- 现状：`movement.shortHopCanGuard=false` 只禁止小跳/影跳空中防御；普通大跳空中防御仍由引擎默认允许。
- 最小运行时能力：`MovementDefinition` 增加全局 `airGuardAllowed`（或等价开关）。
- 可执行回归：`CloneZeroImportTests.MovementAndGuardDataMatchSourceConstants`（断言 `shortHopCanGuard=false`）与 `UnsupportedSourceMechanicsArePinnedNotSilentlyFaked`。

## 5. 反击窗口 `var(10)/var(11)` 精确语义

- 源码：`Zero2k0_-2.cns` L287（`P2MoveType=A` 开启）、L295（逐帧递增）、L301（`var(10)>10 && P2MoveType!=A && ProjHit=0` 或 `var(11)` 重置）、L349（命中后 `var(11)=1`）。
- 现状：用 `damageRules.counterGraceTicks=10`、`counterAirAttacks=true` 近似；未区分 `var(11)` 命中后的延长与 `ProjHit` 条件。
- 最小运行时能力：按角色配置的反击窗口状态机（开启/延长/命中后锁定/投射物命中保持）。
- 可执行回归：`CloneZeroImportTests.CounterHitDynamicDamageMatchesSourceExceptCeilRoundingOnBasis21`（验证普通/反击基数切换），`CounterGraceTicks=10` 在数据测试中断言。

## 6. HitDef `priority` 与拼招判定

- 源码：`Zero2k0.cns` L342 `priority=3,Hit`、L518 `7,Hit`、L878 `7,Hit`、L1559 `4,Hit`、L1821 `6,Hit`、L1894 `4,Hit`、L2370 `7,Hit`（以及必杀路由中的 6/7）。
- 现状：`AttackDefinition` 无 priority 字段；引擎仅保留通用 `allowStrikeClash` 默认（true），无法表达各招优先级差。
- 最小运行时能力：招式 `priorityLevel/priorityType` 数据字段及按优先级结算的拼招规则。
- 可执行回归：`CloneZeroImportTests.UnsupportedSourceMechanicsArePinnedNotSilentlyFaked`（断言未伪造 priority 配置，仅记录默认拼招开关）。

## 7. 自定义受击状态 `p2stateno 231/232`（5D/5D近? 实际为 230 与 jCD 640）

- 源码：`Zero2k0.cns` L878（State 230 HitDef `p2stateno=231`、`p2facing=1`）、L2370（State 640 同）；State 231/232 定义见 `Zero2k0.cns` L?（231：`ChangeAnim2 231`、`AnimElem=13` 时 `VelSet -8,-4.5`、`VelAdd y .4`；232：`VelSet -4,0`、`VelAdd x .1`、`SelfState 5120`）。AIR 231/232 见 `Zero2k0.air` Action 231（15 帧、总 21 tick）与 232（21 帧、总 29 tick）。
- 现状：用标准 `launch(8, 4.5, 重力 0.4, 倒地 29, 起身 27)` 近似；原生实测总时长 91 帧一致（`hit_230`、`hit_640`），但源 232 的 29 帧滑行与 AIR 231/232 动画未播放，水平位移偏小。
- 最小运行时能力：`p2stateno` 自定义受击状态/动画或 `LaunchReactionProfile` 完整曲线（含 232 滑行与专用 clip 绑定）。
- 可执行回归：`CloneZeroImportTests.FiveDAndJumpCdUseSourceCustomLaunchReactionPlan`（断言总帧数 91 与击飞状态），原生对照见 `native-probe.json` `hit_230`/`hit_640`。

## 8. CMD `MoveContact=[5,8]` 下界与 `!MoveContact` 空挥专用取消

- 源码：`Zero2k0.cmd` L942/L966（2A/2B 的 `StateNo = 400/420 && (!MoveContact && AnimElem = 7, >= 0 && AnimElem = 15, < 0)`）；L487-500 普通技路由的 `MoveContact=[1,3]/[1,5]` 与 `!MoveContact && AnimElem...` 组合；L653 等必杀取消窗口。
- 现状：`CancelDefinition` 只有 `maximumContactAge`（上界）与 `allowWhiff`（直接放行），无法表达「接触后第 5..8 帧才可取消」的下界，也无法表达「仅未接触时可取消」。
- 已实现：5A 的空挥窗口（7..13）与命中/防御确认窗口（`maximumContactAge=8`）；2A/2B 未伪造取消。
- 最小运行时能力：取消条件增加 `minimumContactAge` 与 `requiresWhiff`（或完整 `MoveContact` 区间/`!MoveContact` 谓词）。
- 可执行回归：`CloneZeroImportTests.FiveAChainsIntoFiveBOnHitAndOnLateWhiff`、`UnsupportedSourceMechanicsArePinnedNotSilentlyFaked`（断言 400/420 无取消、5A 取消参数）。

## 9. 空中普通技 `Vel X = 0 / != 0` 分支（605/615/625/635）

- 源码：`Zero2k0.cmd` L990/L1002/L1014/L1026/L1038/L1050/L1062/L1074（`Vel X = 0` → 600/610/620/630，`Vel X != 0` → 605/615/625/635）。
- 现状：招式选择无「起手水平速度」条件，第一阶段仅实装静止版 600/610/620/630 与 jCD 640；移动版 605/615/625/635 未伪造（它们与静止版伤害基数略异：如 605 为 9、625 为 9、635 为 17）。
- 最小运行时能力：招式选择条件增加 `horizontalVelocityZero`（或通用表达式条件）。
- 可执行回归：`R17CharacterIntegrationTests.IndependentDocumentsLoadThroughAllFormalAuthoringEntryPoints`（断言当前 19 招集合）与 `specials-audit.json` 之外的路由清单；后续实现需补 605/615/625/635 专项回归。

## 10. 投技时间线耦合与 810 尾部/空挥转换

- 源码：`Zero2k0.cns` L? State 810 `TargetLifeAdd AnimElem=14`（AIR 810 tick 49）、`TargetBind` 元素 1..12（tick 0..46）；State 820 `AnimElem=9`（AIR 820 tick 47）`VelSet -10,20`、`Turn`，落地后 `ChangeState 822`（tick 53）；State 822 `VelSet -4,-6`、`VelAdd y .4` → `SelfState 5100`；State 800 `AnimTime=0` → `ChangeState 215/235`。
- 已实现：捕获 53 tick、第 49 tick 伤害 187、第 53 tick 释放（世界速度 -4，位于投技者身后）、抓取→站立 162 帧均与原生一致；810 绑定表覆盖源 1..12 元素并补足 820 击飞位移。
- 仍阻塞：810 的 tick 54..77 尾部动画在锁定结束后不播放；源 800 空挥转 215/235 通过输入保留回退直接进入普通技（少 1 tick 的 800 状态）；820/822 的 AIR 动画以 `state820`/`state822` clip 呈现，5100/5101 弹地帧用延长倒地帧近似（倒地 50 + 起身 27 对齐总时长 162）。
- 最小运行时能力：投技锁定结束后继续驱动攻击者恢复动画；允许伤害事件/释放事件按源不同 tick 解耦；`p2stateno` 弹地序列支持。
- 可执行回归：`CloneZeroImportTests.CommandThrowGrabsDamagesReleasesAndRecovers`（断言 49/53/162 帧与 187 伤害）、`CommandThrowWhiffsOutsideRangeAndAgainstHitstun`、`ThrowWhiffReturnsToControlQuickly`。

## 11. 后撤水平减速模型（`VelAdd x .4`）

- 源码：`Zero2k0_common.cns` State 105 `VelSet x=-9.2,y=-4.2`、`VelAdd x=.4,y=.60`；State 106 落地。
- 现状：`AdvancedMovementDefinition` 只有乘法 `backDashHorizontalRetention`；以 0.946 最佳拟合总位移/落地时机，逐帧速度曲线与源不同。
- 最小运行时能力：后撤水平减速支持加法模式（`horizontalDecelPerFrame`）或通用速度脚本。
- 可执行回归：`CloneZeroImportTests.MovementAndGuardDataMatchSourceConstants`、`WalkingJumpingRunningAndBackDashUseSourceParameters`。

## 12. 防御进出状态、蹲防待机与受击 `animtype` 选图

- 源码：`Zero2k0_common.cns` State 120/121（guard entry，`ChangeAnim 120/121`）、130/131（guard ready，`ChangeAnim 130/131`）、140/141（guard exit，`ChangeAnim 140/141`）、150/151（站防 shake/slide，`anim 150`）、152/153（蹲防 shake/slide，`anim 151`）；State 5000 `ChangeAnim` 按 `animtype` 选择 5000/5010/5020/5030/5050/5070 等。
- 现状：已绑定站防待机 130、站防受击 150、蹲防受击 151；引擎无 guard entry/exit 状态，也不区分受击 animtype（统一 `hurt`=5000）；蹲防待机（131）在按住后+下时仍显示 `crouch`。
- 最小运行时能力：防御进出过渡状态/动画、蹲防待机 clip、按命中 `animtype/groundtype` 选择受击 clip（或 `hitReactions` 按招式/强度表）。
- 可执行回归：`R17CharacterIntegrationTests.IndependentDocumentsLoadThroughAllFormalAuthoringEntryPoints`（断言 130/150/151 绑定与 `Blockstun→block_hit`）、`CloneZeroImportTests.NativeHitAndBlockDurationsAreMatched`。

## 13. 墙角反推与连段击退修正

- 源码：`Zero2k0_-2.cns` L488/L502/L517/L536（对手 `BackEdgeBodyDist <= 10` 时 `VelSet` 自身 x 为 -5.75 / -10.35 / -13.75 / -10.35）；`Zero2k0.cns` L342/L1559 等 `ground.velocity` 含 `(1-(PrevStateNo=[200,600))*0.2)` 连段 0.8 倍修正；L141 等 CH 列表；L247/L274 `var(9)` 空中连续命中限制。
- 现状：未实现墙角对攻方反推、连段击退 0.8 倍与 `var(9)` 空中连击限制（`!var(9)` 的 HitDef 条件）。
- 最小运行时能力：`-2` 级位置/速度规则或招式级 `cornerPushback` 字段；连段来源状态与击退倍率表达式；空中连击限制状态。
- 可执行回归：`CloneZeroImportTests.CornerClampsDefenderAndStillResolvesHit`（验证防御方钳制与命中，未伪装攻方反推）、`HitstopHitstunKnockbackAndFrictionMatchSource`（基础击退/摩擦）、`UnsupportedSourceMechanicsArePinnedNotSilentlyFaked`。

## 14. 生命值 1500 与招式/超必杀路由

- 源码：`Zero2k0.cns` `[Data] life=1500`；`Zero2k0.cmd` L477–L836 的 16 条必杀/超必杀/MAX/模式路由。
- 现状：引擎 `FighterState` 默认 1000 生命，`FighterDefinition` 无生命字段；必杀/超必杀/MAX 路由全部阻塞，证据与能力清单见 `specials-audit.json`（含 Helper/Projectile/变量条件/多段 HitDef/p2stateno/AttackDist/Width 等）。
- 可执行回归：`CloneZeroImportTests.UnsupportedSourceMechanicsArePinnedNotSilentlyFaked`（断言未伪造必杀/超必杀/MAX 数据）；`specials-audit.json` 为逐路由审计产物。

## 15. 共享需求交接（小月）

本分支未改动 `core/BattleCore` 共享内核与导入器。需要小月对接的通用能力（按优先级）：

1. `DynamicDamageRules` 取整模式/表达式（`Ceil`）与按招式覆盖。
2. 模式状态（Counter/Armor）对伤害、硬直、击退、护甲、削血、过热与能量清零的数据驱动支持。
3. 防御倍率按生命值分段。
4. `MovementDefinition.airGuardAllowed` 全局空中防御开关。
5. 取消条件 `minimumContactAge` / `requiresWhiff`，招式选择 `horizontalVelocityZero`。
6. `p2stateno`/`LaunchReactionProfile` 完整自定义受击序列与 `priority` 拼招字段。
7. 墙角反推、连段击退修正、`var(9)` 空中连击限制、受击 `animtype` 选图与防御进出/蹲防待机表现。
