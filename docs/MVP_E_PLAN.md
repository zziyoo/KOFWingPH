> 2026-12-13 r11继续实施：C#2916/2916、Python141/141；锁定Debug的Stage14–26完整542对/65069帧/538586行Matched（Stage26按同构建严格resume）。新补Buster被防御后爆炸保防御修复；原版动态运动、当前包原始键位及结算证据已补。r11仍未最终验收，60FPS冷启动积压及完整场景矩阵待完成；Stage29/31原始依赖缺失且用户确认无备份，明确未执行。详细状态以[Codex审查记录](mvp-e/e5/r11/CODEX_REVIEW.md)及本轮证据为准，不引用下方r10 PASS代替。

> MVP-E5-r11 Codex候选修复（尚未最终验收）：见 [接管审查与证据](mvp-e/e5/r11/CODEX_REVIEW.md)。模式2 Power Geyser模板污染、输入重叠历史、Buster运动及重复爆炸音已修正并做定向验证；相机等专项仍需完整验收。当前权威版本25。历史正确总数为538,586行，r9/r10报告的528,586为汇总错误。不得引用本段为最终PASS。

# MVP-E 计划（E0 实用问题修复 → E1–E11）

日期：2026-12-10
基线：MVP-D-Patch2 `6e09c32`（后接清理提交 `8e6cb8f`）
前序研究：`docs/MVP_E_DEPENDENCIES.md`（D8 MAX/超必杀取证）

## 0. 原则

- E0 是 Patch2 实机试玩问题的**前置修复**，不再延期到其他补丁。
- 纯 UI/流程修复不重跑全部历史冻结回放；涉及共享移动内核的 E0-11 必须补权威测试、
  快照兼容与历史固定输入回归，并纳入 MVP-E 最终锁定构建的全量门禁。
- 不覆盖玩家自定义键位；不改变已确认的原版固定数据。
- 保留 Patch2 运行包；E0 修复随 MVP-E 新包交付。

## 1. E0 任务清单

| 编号 | 内容 | 关键改动 |
| --- | --- | --- |
| E0-4 | 键位设置双列布局与二维导航 | `GameRoot.Screens.cs`：P1/P2 十行对齐、MENU 三项独立区、底部“恢复默认/返回”按钮；`NavigateBind` 按屏幕位置移动并记忆列 |
| E0-5 | 输入测试不因拳脚退出 | 输入测试只接受 Esc（或与战斗键不冲突的菜单返回键）；`MenuInput.FromEscape` 标记来源 |
| E0-6 | 选人界面简化 + 双方确认后自动选图 | 删除底部大提示块；`ConfirmSeat`/`ConfirmTeamSlot` 就绪即 `Go(StageSelect)`；界面切换帧门禁防止输入穿透 |
| E0-7 | 练习/PvC 由 P1 完成双方选择 | 练习模式 P1 确认自己后焦点自动转假人；Cpu 一键确认双方 |
| E0-8 | 暂停等界面英文残留 | `GameHud` 暂停提示改用 `pause.hint`；输入测试标题/死区/返回提示接入 L10n |
| E0-9 | 重复进入练习自动暂停 | `StartBattle` 重置 `_introRound/_introDone/_introTimer/_fightPlayed`，避免开场块被跳过而永久暂停 |
| E0-10 | 训练重置跳过开场演出 | 重置直接 `ResetTrainingState` + 解除暂停 + 隐藏横幅，不调用 `ResetBattlePresentation` |
| E0-11 | 快速 268/248 影跳丢水平意图 | `MovementInputState` 的前/后按下边沿在起跳预备进入帧前 10 帧内保留；`AdvancedMovementDefinition.jumpDirectionBufferFrames`（可选，0=旧行为） |

## 2. 专项门禁

- 键盘双列导航、手柄双列导航、底部按钮布局（真实 Vulkan）。
- P1/P2 全部输入测试按键不退出；四拳脚/AB/CD 均可检测。
- 双席确认后自动进入选图；界面切换输入不穿透。
- P1 独立完成练习模式选人；PvC 单人完成选择。
- 暂停菜单中文化；其他界面英文残留检查。
- 连续进入练习模式 10 次（含暂停退出、重新选人路径）。
- 训练重置跳过开场演出。
- 快速 268/248、正常垂直跳否定样本、水平历史过期、短按/长按水平、镜像。
- 奔跑、急退、四种跳跃、收招前按住跳跃、HitStop 预输入回归。

## 3. E1–E3 冻结合同（MAX 模式与 SuperPause）

本节的数值全部来自固定原版 B1.5 泰利 98 版；行号见 `docs/MVP_E_DEPENDENCIES.md`。
E1 先落地，E2/E3 的实现必须复用同一权威状态与训练重置清理合同。

### 3.1 E1：MAX 模式资源与状态

> 状态：DONE（2026-12-10）。实现与证据见 `docs/MVP_E_ACCEPTANCE.md` 第 12 节、
> `docs/mvp-e/e1/evidence.json`。

| 项 | 冻结值 | 原版依据 |
| --- | --- | --- |
| 发动指令 | A+B+C（轻拳+轻脚+重拳） | `Terry.cmd:261-269` `x+a+y` |
| 发动状态 | 750，动画 750（27 tick） | `Terry.cns:1958-2007` |
| 发动条件 | 地面；`power >= 1000`；`var(40) == 0` | `Terry.cmd:1290-1300` |
| 能量扣除 | 1000，在动画第三元素开始帧（tick 6）原子扣除 | `Terry.cns:1979-1982` |
| MAX 计时 | 1200 逻辑帧（20 秒），与扣除同帧置位 | `Terry.cns:1984-1987` |
| 计时递减 | 每个已提交战斗逻辑帧 −1（含 Hitstop/ScriptedPause；整场暂停不递减） | `Terry-2-3.cns:359-370` |
| 计时清理 | 新回合、重开比赛、训练重置归一化为 0 | `Terry-2-3.cns:365-370` |
| 重复发动 | `var(40) > 0` 时不可再次发动 | `Terry.cmd:1297` |

实现合同：

- 权威字段 `FighterState.MaxModeRemainingFrames`（0 = 未发动）；快照格式版本 22。
- 招式数据 `MoveDto.maxMode { powerCost, powerCostFrame, durationFrames }`；
  缺省 = 普通招式，历史配置逐位不变。
- 资格不满足时输入保留在缓冲中自然过期，不消费、不发动（与原版条件控制器一致）。
- 扣除发生在 `powerCostFrame` 对应的有效招式 tick；此前被中断则不扣能量、不进入 MAX。
- HUD 显示 `MAX` 与剩余秒数；MAX 激活不改变角色数值、不生成攻击。
- 720/750 动画、751/6061 特效、PalFX 闪烁与音效归 E3 表现层，E1 只保证状态/资源/HUD。

### 3.2 E2：SuperPause 与 NotHitBy SCA

> 状态：DONE（2026-12-10）。实现与证据见 `docs/MVP_E_ACCEPTANCE.md` 第 13 节、
> `docs/mvp-e/e2/evidence.json`。

- 权威状态 `BattleState.SuperPause`（`SuperPauseState`：发起席、剩余冻结帧、
  发起方剩余可动帧）；快照版本 23，与回合生命周期/训练重置绑定。
- 3000/3010 进入时按 `SuperPause: time=28, movetime=28` 冻结对手 28 帧，
  发起方推进动作；对手的识别时钟保持连续但抑制新指令，视觉时钟同步冻结。
- 新增 `HitImmunity` 与 `MoveInvulnerabilityWindow`：打击/投技/飞行道具三类，
  按有效招式 tick 窗口表达；历史 `InvulnerableFrames` 语义保持不变。
- 3000/3010 数据：弱/强 Power Geyser 双击 QCF 指令，能量进入时扣 1000、
  `requiresNoMaxMode`，免疫窗口 0..38/0..39，动作 98/103 tick。
- Helper 弹幕与演出仍由 E3 实现；E2 只验证状态、能量、冻结与免疫。
- 所有历史招式缺省无 SuperPause/免疫窗口，旧回放不受影响。

### 3.3 E3：Helper 多实体与 Power Geyser 弹幕

> 状态：DONE（2026-12-10，Geyser 部分）。证据见 `docs/MVP_E_ACCEPTANCE.md` 第 14 节、
> `docs/mvp-e/e3/evidence.json`。

- 允许 `ProjectileDefinition.SpeedX = 0`（原版 State 3020 定点 Helper）；负值仍拒绝。
- 3000/3010 在 Active tick 0 生成 `TerryPowerGeyser3020`：24 tick 生命、无速度、
  命中窗口 age 2..2 / 3..3 / 4..10，Clsn1 随动画升高，动态伤害基数 48。
- binding 新增 `projectile_TerryPowerGeyser3020 → action 3020`。
- `FighterVisual` 在 MAX 期间按原版 PalFX add=60 近似隔帧提亮（表现层只读）。
- 3050/3150/3250 的多弹 SDM、750 的 Explod/音效/震动归 E4/E5；E3 先把定点多段实体、
  动画绑定与真实命中链路打通。
- MAX 计时、SuperPause、训练重置共用同一清理合同：清投射物/Helper、清临时暂停、
  清连段与事件去重，不重播开场。

### 3.4 E4a：3050 MAX Power Geyser（DONE 2026-12-10）

原版依据：`Terry.cmd:595-634`、`Terry-H.cns:426-883`、`Terry.air` Action 3050/3020。
实现与证据：`docs/MVP_E_ACCEPTANCE.md` 第 15 节、`docs/mvp-e/e4/evidence.json`。

| 项 | 冻结值 |
| --- | --- |
| 指令 | `~D,B,F,x+y`（21 帧），`MaxPowerGeyser` |
| 能量 | 非 MAX 3000；MAX 内 1000，并清除 MAX 计时 |
| MAX 期间快捷入口 | 普通 Power Geyser 指令（`PowerGeyserWeak/Strong`）进入 3050 变体 |
| 状态 | startup 43 / active 101 / recovery 1 = 145 tick，SuperPause 28/28 |
| 免疫 | SCA，tick 0..42（AnimElem 7 前） |
| 弹幕 | AnimElem 7/15/25（tick 43/64/89）在 16/80/144 生成 3 个 State 3060 Helper |
| Helper 3000 | 命中 age 2..10，击飞 4.5/6.5，重力 0.45，伤害基数 32 |
| Helper 3001 | 击飞 6.0/9.0，重力 0.5 |

新增可选招式字段：`powerCostInMaxMode`、`clearsMaxMode`、`requiresMaxMode`；
历史配置缺省逐位不变，快照版本保持 23。

### 3.5 E4b：3150 MAX High Angle Geyser（DONE 2026-12-10）

原版依据：`Terry.cmd:687-729`、`Terry-H.cns:1565-2001`、`Terry.air` Action 3150/3101/3152。
实现与证据：`docs/MVP_E_ACCEPTANCE.md` 第 16 节、`docs/mvp-e/e4/evidence.json`。

| 项 | 冻结值 |
| --- | --- |
| 指令 | `~D,DF,F,D,DF,F,a+b`（30 帧），`MaxHighAngleGeyser` |
| 状态编码 | 单招 148 tick：startup 35 / active 112 / recovery 1 |
| 空中运动 | takeoff 51、landing 81、前进 3、上升 6、重力 0.4 |
| 首击 | tick 35，伤害 13，停顿 44/46 |
| 上升连段 | tick 48/51/55/59，伤害 11，停顿 11/13 与 3/5 |
| 完结弹幕 | tick 81/86/91/96/101 在 16..80 生成 5 个 State 3160 弹幕（伤害 16） |
| 视觉 | `moveTimelines`：3150(0) → 3101(48) → 3152(81) |
| 停顿上限 | `MaxHitstopFrames` 30 → 60 |

### 3.6 E4c：3250 MAX Buster Wolf（DONE 2026-12-10）

原版依据：`Terry.cmd:637-683`、`Terry-H.cns:2484-2915`、`Terry.air` Action 3250/3205。
实现与证据：`docs/MVP_E_ACCEPTANCE.md` 第 17 节、`docs/mvp-e/e4/evidence.json`。

| 项 | 冻结值 |
| --- | --- |
| 指令 | `~D,DF,F,D,DF,F,x+y`（30 帧），`MaxBusterWolf` |
| 状态编码 | 单招 103 tick：startup 35 / active 67 / recovery 1 |
| 冲撞 | tick 35..46，伤害 42，停顿 32/34，击飞 4.5/6.5 |
| 追打 | tick 44，伤害 34，停顿 11/32；视觉 3250→3205(38) |
| 位置 | tick 36 单步 15 单位后停止（原版接触即停） |
| 已知近似 | 3255 固定 tick，挥空仍播放爆炸姿态 |

### 3.7 E4d：3300/3350 风格边界（N/A）

3300/3350 在原版要求 `var(10)=1`（隐藏风格选择器），本项目按
`docs/MVP_E_DEPENDENCIES.md` 固定 `var(10)=0`，因此本角色配置不包含该分支，
也不新增非原版指令。本风格 MAX 超必杀 3050/3150/3250 已全部实现。

### 3.8 E4–E11 概览

- E5：伤害/防御细化（contact divisor、MAX 缩放）、750 Explod/音效/震动、镜头/闪白、
  Geyser 调色板修正、3255 条件分支。
- E6–E7：取消路径、EX 模式、AI 安全与剩余超必杀指令。
- E8–E10：练习模式与出招表、全量门禁（C#/Python/13C/冻结回放/Stage29–33）。
- E11：新包导出、文档与证据归档。

## 4. E1/E2 验收门禁（本轮）

### E1

- 能量 1000 发动：tick 6 前不扣、tick 6 扣 1000 并置 1200。
- 能量 999 不发动、不扣能量、不置计时。
- MAX 计时中再次输入不发动、不重复扣能量。
- 计时每逻辑帧 −1，Hitstop/ScriptedPause 中继续；整场暂停不推进（由外层暂停保证）。
- 发动前被中断不扣能量；扣除后被中断保留 MAX。
- 训练重置/新回合 MAX 归零，无需手动重置。
- `CurrentStateVersion`/`CoreVersion` 21 → 22；旧版本快照携带 MAX 状态被拒绝。
- 数据加载、绑定动画、HUD 与真实 Vulkan 截图。

### E2

- 双击 QCF + A/C 发动 3000/3010；能量进入帧扣 1000；MAX 中不可发动。
- 对手冻结 28 帧，发起方动作继续推进；movetime 用尽后发起方也冻结。
- 免疫窗口覆盖起手 0..38/0..39，打击/投技/飞行道具均被拒绝。
- 训练重置/新回合/重开比赛清零 SuperPause。
- `CurrentStateVersion`/`CoreVersion` 22 → 23；旧快照携带 SuperPause 被拒绝。
- 数据加载、绑定动画（state3000/3010）与真实 Vulkan 截图。

### E3

- `speedX=0` 定点实体可生成、可命中、24 tick 后消失。
- Geyser 命中窗口 age 2..10、Clsn1 高度与动画元素一致。
- 真实 Vulkan：弹幕动画 `projectile_TerryPowerGeyser3020 → action 3020`，
  命中后目标进入 AirHitstun 并掉血。
- MAX 期间隔帧提亮生效；历史投射物配置逐位不变。

### E5（2026-12-10）

- P0-1 拳脚合同：A/LP、B/LK、C/HP、D/HK；训练与出招表显示统一；
  AirB=630、AirC=610；生成脚本与运行数据同步。
- P0-2 低空身位：`originalPush.airCrossoverClearance` 数据驱动，64 单位；
  扫掠防止高速穿透；历史配置缺省不启用。
- P0-3 指令容错：按命令的 Neutral 间隔预算与条目上限；正式超必杀 12 帧/2 段，
  历史配置 0；按键容差 4。
- P0-4 ABC 爆气快捷键：`FightAction.MaxActivate`，键盘/手柄/schema 6 迁移、
  输入测试与训练显示自动覆盖。
- P0-5 简化超必杀：指令别名复用同一招式；246+A/C、236236+B/D；
  MAX Buster Wolf 保留 AC，避免遮蔽 Power Geyser。
- P1-6 MAX 反馈：HUD 剩余时间条、MAX! 闪光与音效、训练 POWER/MAX/COST/GAIN。
- P1-7 表现：效果精灵按 act03 修复高调色板区；数据驱动 Explod 层；
  max-burst/super-flash/explosion 音效；表现层震动。
- P1-8 Buster Wolf：`MoveContactTransition` + 3255 follow-up；挥空不爆炸。
- P1-9 伤害：动态基数与倍率合同不变，空中轻脚/重拳伤害校正。
- 验收：C# 1824/1824、Python 141/141；Stage31/32 外部归档缺失项如实记录。
- r2 实机修正（2026-12-11）：空中 610/630 图集绑定校正；低空越身改为等权推挤；
  246 增加过渡方向容错；ABC 增加精确按键/按住组合/组合窗口与独占过滤；
  菜单确认纳入 KpEnter；设置按钮左右对称。验收 C# 1836/1836、Python 141/141、
  键位自检 14/14，真实 Vulkan 7 场景通过。
- r3 实机修正（2026-12-11）：`PressRecord.Held` 保留边沿时按住集合，AB 窗口命令可复用
  已消费边沿；地面 A/B/C 与 AB 等待 2 帧，ABC 支持跨帧；246 暂改为后→前；推挤增加
  被动位移步态；板边增加纯表现贴墙抖动；允许拳脚/特殊技命中或防御后取消超必杀。
  验收 C# 1850/1850、Python 141/141。
- r4 实机修正（2026-12-11）：地面命令统一 `5A=LP、5B=LK、5C=HP、5D=HK`，蹲姿变体
  并入 5A–5D 并删除抢占 B 键的 2C/2D；按住更长组合时禁止子集组合成立（ABC 不回落 AB）；
  246 恢复必须输入下方向；步行动画只看前后输入（推进方 walk、被推方 idle）；
  删除贴墙抖动，新增 `originalPush.wallKnockbackTransfer`（历史缺省 false）把板边被墙
  钳制掉的普通拳脚击退位移转给攻击方。验收 C# 1860/1860、Python 141/141，真实 Vulkan
  场景 `stand-b/abc-physical/abc-chord/abc/ab/simple-c/matrix/push/wall-knockback` 通过。
- r5 实机修正（2026-12-11）：手动 ABC 新增 4 帧滚动组合 `rollingChordFrames`，
  窗口内的按下边沿合并覆盖 A+B+C 即可（不必同时按住）；A/B/C 与 AB 等待 4 帧给第三键让路；
  `KeyboardInputMap` 在 `Keycode` 为空时回退 `PhysicalKeycode`。真实 Vulkan
  `abc-rolling`（A→B→松开 A→C）发动 750，同帧三键与 A+B→+C 仍发动，AB 仍闪避；
  验收 C# 1864/1864、Python 141/141。
- r6 流程与表现修正（2026-12-11）：输入测试面板加高让键位列表完整入框；
  新增可选 `playRoundEndOutro`：KO 后保持回合进行中、锁输入并禁用新命中，
  等当前招式/击飞/倒地/实体结束再结算并进入原有胜利播报；死亡角色强制 Knockdown；
  普通 Power Geyser 3000/3010 增加 SDM 起手闪光（additive）。集气按原版
  getpower/givepower 在命中/防御时生效（PvP 审计 +93/+15）。验收 C# 1867/1867、
  Python 141/141。
- r7 实机修正（2026-12-11）：KO 后死者不再起身——终局演出期间每帧重置倒地计时并把
  `Wakeup` 转回 `Knockdown`；移除 KO 帧的红色 `Knockout` 打击火花（播报/音效保留）。
  HUD 能量槽每帧 `QueueRedraw`，修复 PvP 看不到气条变化与练习模式设置后需重进菜单
  才刷新。新增 `AnimationResolver.ResolveGuardStance`：拉后且走位被非拳脚招式/飞行道具
  的防御威胁冻结时播放 `guard`，普通拳脚与仍能实际后退时保持 walk/walk_back。
  验收 C# 1870/1870、Python 141/141，真实 Vulkan `guard-stance`（logic 54 行走、
  logic 68 防御姿态）与 PvP/练习包内冒烟通过。
- r8 稳定性收口（2026-12-11）：超必杀取消最终合同——普通拳脚/特殊技允许，普通必杀与
  超必杀来源禁止；生成器删除旧配置中的非法关系并幂等重建（默认/模式2）。`BufferedResult`
  增加 HitStop 感知的 `InputAge`，取消规则不再用全局帧差；候选识别期间不再修改按键集合，
  消费在仲裁后统一提交。新增权威 `BattleState.RoundOutro`（状态版本 24），终局演出年龄
  由 KO 成立帧推导，快照跨模拟器实例可重放；KO 后的飞行道具只表现不结算伤害。
  ABC 快捷键取消 4 帧组合等待（`chordWindowFrames=0`，保留 4 帧滚动窗口），普通拳脚
  仍保留 2 帧让路窗口。验收 C# 1883/1883、Python 141/141；真实 Vulkan 5A→3000 取消、
  能量波→超必杀不取消、ABC 快捷键下一帧发动。

## R9（MVP-E5-r9）：战斗细节修复与超必杀补全

- 普通拳脚错误音效：删除 MoveId 子串回落，改为 `moveSounds` 数据驱动；从
  `Terry.snd` 提取原版采样。CD/JCD `s10,11`；MAX 爆气 `s10,13` + `s8,1`；
  超必杀 `s9,0` + 各招式语音/爆炸音。`--audio-audit` 逐条记录 tick/路径/原版编号。
- 5C 追地：正式配置所有攻击与投射物统一 `rejectsLyingTargets=true`，由公共
  `HitDetection.CanHitTarget` 过滤；保留空中/下落合法追击，不删除倒地受击框。
- 练习模式 HUD：PowerBar P2 镜像分段与右向左填充；MaxBar 未激活隐藏，
  激活显示剩余秒数与比例条；P1 1943 实测 100%/94.3%/0%，P2 0%/94.3%/100%。
- 超必杀：新增普通 High Angle 3100/3110、普通 Buster Wolf 3200/3205；
  Power Geyser 246+A/C、High Angle 236236+B/D、Buster Wolf 236236+A/C；
  MAX 246+AC、236236+BD、236236+AC；MAX 内单键经 `maxModeCommandIds` 自动选
  MAX 变体。所有超必杀入口精确匹配按键集合，满气时单键普通版与 AC/BD MAX 版
  互不遮蔽。普通 1000 气；MAX 非 MAX 3000、MAX 中 1000 并结束 MAX。
- 取消合同保持 r8：仅普通拳脚/特殊技可取消超必杀，普通必杀与超必杀来源禁止。
- 生成器 `apply_e5_player_controls.py` 扩展：moveSounds、倒地资格、新招式/指令/
  本地化；连续两次执行 0 changes，四份配置哈希不变。
- 回归：C# 1909/1909、Python 141/141、键位自检 14/14；Stage13C 323+69 帧与
  Stage14–26 全 542 对/65,069 逻辑帧/528,586 权威行 Matched（Stage15 关闭竞态重试
  2 次后通过；Stage24–26 用 `--strip-command-audit-dirs` 兼容 E4a 前的归档格式，
  只剥离 `[CommandAudit] dirs=` 诊断字段，归档未修改）。

### R10 实机反馈修订

- 模式 2 能量波：timeline 判定后缘 -76，贴墙/近身不再无判定消失。
- 定点喷泉：墙边按可用空间压缩整组前向偏移，保持在画面内并命中角落。
- 板边：可走边界改为摄像机画面边缘，去掉 MUGEN [Bound] 内缩。
- 246 收尾：← 残留时 ←+→ 仍识别 →（仅指令匹配视图，SOCD 不变）。
- Buster Wolf：3200 挥空不切 3205；命中后 3205 播 s10,50/s12,10。
- 伤害：`varianceMaximum=0`，全招式固定伤害。
- BGM：对战循环 `battle-dawn.mp3`；选人只播一次。
- 回归：C# 1918、Python 141、13C 323+69；Stage14–26 共 542 对 / 65,069 帧 /
  528,586 行全部 Matched（零关闭重试，`local-mugen/r10-final.log`）。
