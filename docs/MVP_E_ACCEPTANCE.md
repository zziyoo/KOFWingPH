> 2026-12-13 r11继续实施：C#2916/2916、Python141/141；锁定Debug的Stage14–26完整542对/65069帧/538586行Matched（Stage26按同构建严格resume）。新补Buster被防御后爆炸保防御修复；原版动态运动、当前包原始键位及结算证据已补。r11仍未最终验收，60FPS冷启动积压及完整场景矩阵待完成；Stage29/31原始依赖缺失且用户确认无备份，明确未执行。详细状态以[Codex审查记录](mvp-e/e5/r11/CODEX_REVIEW.md)及本轮证据为准，不引用下方r10 PASS代替。

> MVP-E5-r11 Codex候选修复（尚未最终验收）：见 [接管审查与证据](mvp-e/e5/r11/CODEX_REVIEW.md)。模式2 Power Geyser模板污染、输入重叠历史、Buster运动及重复爆炸音已修正并做定向验证；相机等专项仍需完整验收。当前权威版本25。历史正确总数为538,586行，r9/r10报告的528,586为汇总错误。不得引用本段为最终PASS。

# MVP-E 验收记录（E0 前置修复）

日期：2026-12-10
基线：MVP-D-Patch2 `6e09c32`（清理提交 `8e6cb8f` 之后）
范围：E0-4 至 E0-11 实机操作与交互问题修复，不包含 E1–E11 的 MAX/超必杀实现。

## 1. E0 结果总览

| 编号 | 结果 | 主要证据 |
| --- | --- | --- |
| E0-4 键位双列布局与二维导航 | PASS | 键盘/手柄键位界面各 7 张 Vulkan 截图；`final=24 expected=24` |
| E0-5 输入测试不退出 | PASS | 12 个战斗输入（双方 A/B/C/D/AB/CD）后仍停在 InputTest |
| E0-6 选人简化 + 自动选图 | PASS | 删除底部提示块；PvP 双方确认后直接 `StageSelect` |
| E0-7 P1 完成练习/PvC 选择 | PASS | 练习模式只按 P1 键确认自己与假人后自动进入选图 |
| E0-8 暂停等界面中文化 | PASS | 暂停菜单中文提示截图；输入测试标题/死区/返回提示接入 L10n |
| E0-9 重复进入练习不再自动暂停 | PASS | 连续 10 次进出练习，每次新会话逻辑帧推进 `0→50` |
| E0-10 训练重置跳过开场演出 | PASS | 重置后逻辑帧 `10→50` 连续推进，无开场暂停 |
| E0-11 快速 268/248 影跳 | PASS | 真实按键 + Vulkan：268 `vx=+5.25`、248 `vx=-5.25`，垂直跳 `vx=0` |

## 2. E0-4 键位界面

布局：P1 左列、P2 右列，十行按 上/下/左/右、A 轻拳、B 轻脚、C 重拳、D 重脚、
AB 紧急回避、CD 吹飞攻击对齐；MENU 确认/返回/暂停独立在下方；底部“恢复默认”“返回”
为两个独立按钮，不属于可绑定动作。

导航（真实按键序列，起点索引 0）：

| 操作 | 期望 | 实测 |
| --- | --- | --- |
| P1 列下×9 | P1 CD（9） | 9 |
| → | P2 CD（19） | 19 |
| ↓ | MENU 确认（20） | 20 |
| ↓ | MENU 返回（21） | 21 |
| ↓ | MENU 暂停（22） | 22 |
| ↓ | 恢复默认（23） | 23 |
| → | 返回（24） | 24 |

- 键盘键位界面：`[MvpBindNav] target=keyconfig final=24 expected=24 pass=True`
- 手柄键位界面：`[MvpBindNav] target=padconfig final=24 expected=24 pass=True`
- 截图：`docs/mvp-e/screenshots/e0-keyconfig/`、`e0-padconfig/`

> 本机无真实手柄，手柄键位界面使用键盘事件驱动菜单光标；手柄按钮重绑路径由
> `--bindings-selftest` 12/12 覆盖（模拟手柄事件）。

## 3. E0-5 输入测试

`--ui-nav=inputtest` 依次按下 P1 的 A/B/C/D/AB/CD 与 P2 的 A/B/C/D/AB/CD（均为各席位
当前绑定键）后：

- 界面仍为 `InputTest`（`[MvpInputTest] screen=InputTest pass=True`）。
- 退出只接受 Esc；若菜单返回键与战斗键复用，则忽略该返回键，只认 Esc，保证战斗键可完整测试。
- 截图：`docs/mvp-e/screenshots/e0-inputtest/08-inputtest-still-open.png`

## 4. E0-6 / E0-7 选人流程

- 角色选择底部大块提示（P1/P2 换人、任意攻击确认、双方就绪、返回）已删除，
  仅保留底部居中的小型“Esc 返回”。
- PvP：P1 确认 → P2 确认 → 直接进入 `StageSelect`，无额外 Enter。
- 练习：只发送 P1 的确认输入（不按 P2 键），P1 确认自己后焦点自动切到假人，
  第二次 P1 确认假人后自动进入 `StageSelect`。
- 3v3：`ConfirmTeamSlot` 双方就绪后同样自动进入选图。
- 输入穿透：`Go()` 提升界面 epoch，下一帧轮询前清空排队边沿；最后一次确认不会确认默认地图。
- 截图：`docs/mvp-e/screenshots/e0-select-training/`、`e0-select-pvp/`

## 5. E0-8 中文化

- `GameHud` 暂停提示由硬编码 `UP/DOWN MOVE / ENTER CONFIRM / ESC RESUME`
  改为 `L10n.T("pause.hint")`：中文“双方 ↑/↓ 移动 · 任意攻击键或 Enter 确认 · Esc 继续”。
- 输入测试标题、死区、键盘分区标题、返回提示改为 L10n；英文环境保留英文。
- 截图：`docs/mvp-e/screenshots/e0-pause/10-pause-zh.png`
- ROUND/FIGHT/KO/SCORE 等拳皇演出术语保持原样。

## 6. E0-9 连续进入练习 10 次

驱动：练习 → 暂停 → 主菜单 → 练习 → …，每轮等待新会话逻辑帧推进。

- `--ui-training-cycles=10`：10/10 `running=True`，每轮新会话 `entry=0 now=50`，
  `trainingStarts=11`（首次 + 10 次重进），`errors=0`。
- 根因：`StartBattle` 未重置 `_introRound`，二次进入时训练开场块被跳过，
  `SetManagedPaused(true)` 无人解除；现在每次新会话重置开场时钟。

## 7. E0-10 训练重置

- 暂停 → 重置状态（索引 2）后：`[MvpReset] logicAfterConfirm=10 now=50 running=True`。
- 重置路径不再调用 `ResetBattlePresentation`，不显示训练/READY 横幅、不暂停 1.55 秒；
  同时清空伤害/连段统计与事件去重集合。
- 普通对战回合开始演出未改动。

## 8. E0-11 快速 268/248

实现：`AdvancedMovementDefinition.jumpDirectionBufferFrames`（可选，0=旧行为；
玩家配置 10）。PreJump 末帧若当前无水平输入，则以 PreJump 进入帧为基准，回退到窗口内
最后一次前/后按下边沿；正常垂直跳与过期输入保持否定。

真实键盘 + Vulkan 轨迹（`[MovementAudit]`，raw = 1/65536）：

| 输入 | JumpKind | vx raw | vx 单位 | 说明 |
| --- | --- | --- | --- | --- |
| 快速 2→6→8 | SuperJump | +344064 | +5.25 | 保留向右影跳 |
| 快速 2→4→8 | SuperJump | -344064 | -5.25 | 保留向左影跳 |
| 快速 2→6→8 短按 8 | HyperHop | +344064 | +5.25 | 小影跳同样保留水平 |
| 仅 8 | HighJump | 0 | 0 | 正常垂直跳否定样本 |
| 6 后停留 18 帧再 8 | HighJump | 0 | 0 | 水平历史过期 |
| 6→8（无下） | HighJump | +229376 | +3.5 | 普通前跳不变 |
| 按住 6 五帧后 8 | HighJump | +229376 | +3.5 | 5 帧水平持续可保留 |
| 奔跑中起跳 | SuperJump | +344064 | +5.25 | Patch2 行为未回退 |

截图：`docs/mvp-e/screenshots/e0-jump-268/`、`e0-jump-248/`、`e0-jump-8/`。

## 9. 回归

| 项 | 结果 |
| --- | --- |
| C# 全量 | 1781/1781 PASS（新增 6 项 E0-11 测试） |
| Patch2 移动 24 场景 | 24/24 PASS（`docs/mvp-d/patch2/evidence.json`，全部 attempts=1） |
| 13C Vulkan 门禁 | PASS：323 角色/实体帧 + 69 取消帧（当前构建新跑） |
| Stage14–17 固定输入 | PASS：139 对 / 13,273 逻辑帧 / 51,586 权威行全部 Matched（当前构建无头复跑，`local-mugen/stage14-17-e0-check`） |
| 快照/状态格式 | 未改 `FighterState`/`MovementInputState` 字段，`CurrentStateVersion` 保持 21；快照测试随 1781 项通过 |
| Patch1 键位自检 | 12/12（`--bindings-selftest`） |
| 历史冻结回放 | 本轮为移动内核改动，按最终 MVP-E 锁定构建统一复跑；E0 阶段先核对 E0-11 相关固定输入 |

## 10. 未完成 / 限制

- E0-9 已跑通两条 10 次循环：“暂停 → 主菜单 → 重新练习”和
  “暂停 → 重新选人 → 再次练习”，均为 `running=True`。
- 未连接真实手柄；手柄相关验收使用模拟事件与键盘驱动。
- E1（MAX 模式）、E2（SuperPause + NotHitBy SCA + 3000/3010）与 E3（Geyser 定点多段实体）
  已完成，见第 12/13/14 节；E4–E11 尚未开始。
- 训练重置的投射物/Helper/投技绑定依赖 `Match.RestartMatch()` 重建权威状态；
  后续 SuperPause 接入时沿用同一重置合同。
- `jumpDirectionBufferFrames=10` 写在本机 `data/characters/**`（被 Git 忽略），
  Git 中保存代码、可选字段契约与测试；恢复开发时需确认该本地配置仍在。

## 11. E0 检查点

| 项 | 值 |
| --- | --- |
| 检查点提交 | `df0e4fd`（`MVP-E E0: verify fixes against 13C and Stage14-17 frozen inputs, record evidence`）；记录提交 `c29daeb` |
| 分支 | `checkpoint/mvp-e-e0` |
| Git bundle | `build/NewKOF-mvp-e-e0-checkpoint.bundle`（complete history 至 `c29daeb`） |
| bundle 大小 | 236,432,498 B |
| bundle SHA-256 | `05D21A5D4A740633D6F72674E9B2C8F6E43EDCF4C3E29C8BB26C11754F835CE8` |
| `git bundle verify` | okay |

检查点之后继续 E1–E11；E0 修复随 MVP-E 最终运行包交付，Patch2 运行包保留不动。

## 12. E1：MAX 模式资源与状态

日期：2026-12-10
原版依据：`docs/MVP_E_DEPENDENCIES.md`（`Terry.cmd:261-269/1290-1300`、
`Terry.cns:1958-2007`、`Terry.air` Action 750）。

### 12.1 数据与状态

- 触发指令：A+B+C（轻拳+轻脚+重拳，原版 `x+a+y`）；原版额外 `c` 键在 NewKOF 无映射，
  未新增键位。
- 招式 `TerryMaxActivate750`：Startup 6 / Active 14 / Recovery 7（合计 27 tick，
  与原版 Action 750 的 4/2/14/3/4 一致）。
- `maxMode { powerCost: 1000, powerCostFrame: 6, durationFrames: 1200 }`。
- 权威字段 `FighterState.MaxModeRemainingFrames`；`CurrentStateVersion`/`CoreVersion`
  21 → 22，旧版本快照携带 MAX 计时会被拒绝。
- 资格：地面、`power >= 1000`、当前无 MAX；条件不满足时输入保留到缓冲过期，不消费。
- 扣除：只在有效 tick 6 原子扣除 1000 并置 1200；此前被中断不扣、不进入 MAX，
  此后被中断保留 MAX（与原版控制器顺序一致）。
- 计时：每个已提交战斗逻辑帧 −1（含 Hitstop 与 ScriptedPause），整场暂停不推进。
- 新回合、重开比赛、训练重置均由新的 `BattleState` 归一化为 0。

实现位置：

- `core/BattleCore/Combat/MaxModeDefinition.cs`
- `core/BattleCore/Combat/MoveDefinition.cs`（可选 `maxMode`）
- `core/BattleCore/State/FighterState.cs`、`State/BattleState.cs`
- `core/BattleCore/Combat/FighterStateMachine.cs`（发动资格）
- `core/BattleCore/Simulation/BattleSimulation.cs`（tick 6 扣除、计时递减）
- `core/BattleCore/Data/FighterDataDtos.cs`、`Data/FighterDataLoader.cs`
- `scripts/Game/GameHud.cs`（MAX 剩余秒数）
- `tools/MvpEValidation/apply_e1_max_mode.py`（可重复数据补丁）

### 12.2 真实 Vulkan 验收

训练模式，P1 默认 Terry、P2 Mode 2，`--power=1000`，用默认键位在同一逻辑帧按下
A+B+C（J/U/K），`--max-mode-audit` 记录：

| logic | move | elapsed | power | max |
| --- | --- | --- | --- | --- |
| 102 | TerryMaxActivate750 | 0 | 1000 | 0 |
| 107 | TerryMaxActivate750 | 5 | 1000 | 0 |
| 108 | TerryMaxActivate750 | 6 | 0 | 1200 |
| 109 | TerryMaxActivate750 | 7 | 0 | 1199 |
| 110 | TerryMaxActivate750 | 8 | 0 | 1198 |

- 精灵审计：`clip=state750 action=750 tick=0..6 frame=0..2`，与原版动画一致。
- HUD：logic 101 时 P1 区域橙色像素 0；logic 120 时 107 个橙色像素，
  包围盒 `(530,120)-(590,131)`，即右对齐的 `MAX 19.x`。
- 截图：`docs/mvp-e/screenshots/e1-max/`（4 张）。
- 日志：`build/mvp-e/e1-max/run.log`。

训练重置清理：

- 发动后 logic 68 为 `power=0, max=1200`；暂停 → 重置状态后新会话 logic 44 为
  `power=1000, max=0`，无需手动重置。
- 驱动 `--ui-max-reset`，截图 `docs/mvp-e/screenshots/e1-max-reset/11-max-reset-after.png`，
  日志 `build/mvp-e/e1-max-reset/run.log`。

### 12.3 回归

| 项 | 结果 |
| --- | --- |
| C# 全量 | 1790/1790 PASS（新增 9 项 E1 测试） |
| MAX 专项 | 9/9 PASS（扣除时机、资格、重复发动、中断前后、Hitstop、快照版本、数据） |
| 历史配置 | 未配置 `maxMode` 的招式逐位不变；旧角色/冻结 profile 不受影响 |
| 13C / Stage14–17 | E1 只新增可选数据字段与权威字段，历史 profile 不变；按 MVP-E 最终锁定构建统一复跑 |

完整证据：`docs/mvp-e/e1/evidence.json`。

## 13. E2：SuperPause 与 NotHitBy SCA（Power Geyser 3000/3010）

日期：2026-12-10
原版依据：`Terry.cmd`（弱/强 Power Geyser 双击 QCF，time 30）；
`Terry-H.cns:7-190`（time=0 扣 1000、清 var(40)、NotHitBy SCA、SuperPause 28/28）；
`Terry.air` Action 3000/3010（98/103 tick，AnimElem 7 在 tick 39/40）。

### 13.1 状态与数据

- `BattleState.SuperPause`（`SuperPauseState`）：发起席、剩余冻结帧、发起方可动帧；
  快照版本 23。
- 对手冻结 28 帧；发起方在 `movetime=28` 内继续推进动作，movetime 用尽后同样冻结。
  对手的识别帧号保持连续（禁止补发暂停输入），视觉时钟同步冻结。
- `MoveDefinition` 新增通用 `powerCost` / `powerCostFrame` / `requiresNoMaxMode`、
  `superPause`、`invulnerabilityWindows`。
- 3000：startup 39 / active 1 / recovery 58，免疫窗口 0..38 All。
- 3010：startup 40 / active 1 / recovery 62，免疫窗口 0..39 All。
- 历史 `InvulnerableFrames` 仍是打击+飞行道具前缀；新窗口可覆盖投技。
- 数据补丁 `tools/MvpEValidation/apply_e2_super_pause.py`，只改本地
  `terry98-mvp-d-default/mode2`，冻结 stage32/33 不动。

### 13.2 真实 Vulkan 验收

训练模式，P1 默认 Terry，`--power=1000`，真实按键双击 QCF + J：

| logic | 事件 |
| --- | --- |
| 100-105 | 输入 ↓、↘、→、↓、↘、→+A |
| 107 | `TerryPowerGeyserWeak3000` 发动，power 1000→0，SuperPause 28/28 |
| 108-135 | 对手 Running 冻结（x 不变、精灵 tick 固定 7），P1 动作 tick 1..28 |
| 136 | 对手恢复（tick 8），SuperPause 结束 |

- 精灵：`clip=state3000 action=3000`；对手 `frozen=True` 共 28 帧。
- 截图：`docs/mvp-e/screenshots/e2-super/`（logic 107/112/140）。
- 日志：`build/mvp-e/e2-super/run.log`；裁剪轨迹 `docs/mvp-e/e2/vulkan_trace.txt`。

### 13.3 回归

| 项 | 结果 |
| --- | --- |
| C# 全量 | 1799/1799 PASS（新增 9 项 E2 测试） |
| E2 专项 | 9/9 PASS（冻结/movetime、能量、打击/投技免疫、数据、真实双击 QCF、重开清零、快照版本） |
| 历史配置 | 未配置 SuperPause/免疫窗口的招式逐位不变 |
| 13C / Stage14–17 | 按 MVP-E 最终锁定构建统一复跑 |

完整证据：`docs/mvp-e/e2/evidence.json`。

## 14. E3：Power Geyser Helper 与定点多段实体

日期：2026-12-10
原版依据：`Terry-H.cns:271-420`（State 3020 无速度、AnimTime=0 销毁、
HitDef AnimElem 3..10、pausetime 0,13、ground.hittime 17、velocity -2,-12.5）；
`Terry.air` Action 3020（24 tick，Clsn1 随元素升高）。

### 14.1 核心与数据

- `ProjectileDefinition.SpeedX` 允许 0（定点 Helper），负值仍拒绝；
  历史投射物速度 >0 的路径不变。
- 3000/3010 在 Active tick 0 生成 `TerryPowerGeyser3020`：
  - 生命 24 tick，`maxAlive=1`，无水平/垂直速度。
  - 命中窗口 age 2..2 / 3..3 / 4..10，局部框 X 28..107/99，Y 1..40/96/136。
  - 动态伤害基数 48，17 帧硬直，击飞 2/12.5，重力 0.55，倒地 20/起身 25。
- binding 新增 `projectile_TerryPowerGeyser3020 → action 3020`。
- `FighterVisual` 在 MAX 期间按原版 PalFX add=60 近似隔帧提亮；表现层只读。

### 14.2 真实 Vulkan 验收

| logic | 事件 |
| --- | --- |
| 107 | `TerryPowerGeyserWeak3000` 发动，power 1000→0，SuperPause 28/28 |
| 146 | 招式进入 Active（tick 39） |
| 147 | 实体 id=1 生成，`clip=projectile_TerryPowerGeyser3020 action=3020` |
| 148 | P2 AirHitstun，health 1000→631，vx/vy 击飞 |
| 151 | 实体 age=4，命中框升至 Y 136 |

- 截图：`docs/mvp-e/screenshots/e3-geyser/`（logic 147/151/175）。
- 日志：`build/mvp-e/e3-geyser/run.log`；裁剪轨迹 `docs/mvp-e/e3/vulkan_trace.txt`。

### 14.3 回归

| 项 | 结果 |
| --- | --- |
| C# 全量 | 1801/1801 PASS（新增 2 项 E3 测试） |
| E3 专项 | 2/2 PASS（定点实体数据、真实命中/击飞） |
| 历史投射物 | `speedX>0` 配置逐位不变；仅新增 `speedX=0` 合法值 |
| 13C / Stage14–17 | 按 MVP-E 最终锁定构建统一复跑 |

完整证据：`docs/mvp-e/e3/evidence.json`。

---

## 15. E4a：3050 MAX Power Geyser（SDM）

日期：2026-12-10
原版依据：`Terry.cmd:595-634`（`~D,B,F,x+y`，`power>=3000 && var(40)=0` 或
MAX 中 `power>=1000 && var(40)>0`；MAX 期间普通 Power Geyser 指令同样进入 3050）、
`Terry-H.cns:426-883`（header `poweradd=-1000`、time=0 额外 `PowerAdd -2000`、
`varset var(40)=0`、NotHitBy 到 AnimElem 7、SuperPause 28/28、AnimElem 7/15/25
在 16/80/144 生成 State 3060 Helper）、`Terry.air` Action 3050（28 元素 / 145 tick，
elem7/15/25 = tick 43/64/89，无 Clsn1）。

### 15.1 核心与数据

- `MoveDefinition` 新增三个可选字段（历史配置逐位不变）：
  - `powerCostInMaxMode`：MAX 期间的实际能量价（3050：非 MAX 3000 / MAX 内 1000）。
  - `clearsMaxMode`：在 `powerCostFrame` 清除 MAX 计时（原版 `varset var(40)=0`）。
  - `requiresMaxMode`：同一指令可挂“仅 MAX 期间”的 SDM 变体（与
    `requiresNoMaxMode` 互斥）。
- 选招按当前模式计算实际能量价；`FighterDefinition` 的距离变体校验先按
  MAX 门禁分组，再要求组内按距离阈值递增，避免把互斥变体误判为歧义。
- 3050 数据：startup 43 / active 101 / recovery 1 = 145 tick，SuperPause 28/28，
  免疫窗口 0..42，`faceOpponentOnStart`。
- 三发定点弹幕：`TerryMaxGeyser3000A/B/3001`，在 active 帧 0/21/46（招式 tick
  43/64/89）生成于前方 16/80/144；生命 24 tick、无速度、命中 age 2..10、
  Clsn1 高度 40/96/136、动态伤害基数 32。
  - A/B（Helper 3000）：击飞 4.5/6.5，重力 0.45。
  - C（Helper 3001）：击飞 6.0/9.0，重力 0.5。
- binding：`state3050 → action 3050`，三个
  `projectile_TerryMaxGeyser* → action 3020`。

### 15.2 真实 Vulkan 验收

| logic | 事件 |
| --- | --- |
| 110/111/113 | 真实物理键 ↓ / ← / →+轻拳+重拳；`MaxPowerGeyser` 识别并发动 |
| 113 | power 3000→0；SuperPause 28/28，发起席 0 |
| 141 | SuperPause 结束 |
| 156 | 招式进入 Active（elapsed=43） |
| 157/178/203 | 三发 Geyser 依次生成（同时存在峰值 2） |
| 158 | P2 AirHitstun，health 1000→754，vx/vy=4.5/6.5，hitstop 13 |
| 179 | P2 754→531（第二发） |
| 205 | P2 531→308，vx/vy=6.0/9.0（Helper 3001） |
| 263/283/308 | 倒地 / 起身 / 站立，合计 692 伤害 |

- 截图：`docs/mvp-e/screenshots/e4-3050/`（01 A 弹、02 B 弹、03 C 弹与击飞、
  04 倒地）。
- 日志：`build/mvp-e/e4-max-super/run.log`；裁剪轨迹
  `docs/mvp-e/e4/vulkan_trace.txt`。
- 驱动：`--ui-max-super`（训练模式暂停 → 训练菜单“恢复能量” → 关闭 →
  ↓←→+轻拳+重拳）。

### 15.3 回归与限制

| 项 | 结果 |
| --- | --- |
| C# 全量 | 1807/1807 PASS（新增 6 项 E4 测试） |
| E4 专项 | 6/6 PASS（数据、3000 气门槛、扣气/SuperPause、三弹命中、MAX 折扣价、非 MAX 回退） |
| 快照版本 | 保持 23（未新增权威字段） |
| 13C / Stage14–17 | 按 MVP-E 最终锁定构建统一复跑 |
| 弹幕外观 | Geyser 精灵当前渲染为黑色剪影（E3 证据已存在同一表现），调色板/ownpal 归 E5 |
| 未完成 | 3150/3250（E4b/E4c）、3300/3350 抓取（E4d）、Explod/音效/震动（E5） |

完整证据：`docs/mvp-e/e4/evidence.json`。

---

## 16. E4b：3150 MAX High Angle Geyser

日期：2026-12-10
原版依据：`Terry.cmd:687-729`（`~D,DF,F,D,DF,F,a+b`，`power>=3000 && var(40)=0` 或
MAX 中 1000）、`Terry-H.cns:1565-2001`（3150 冲刺 + 3151 上升多段 + 3152 五发 Helper）、
`Terry-H.cns:2005-2120`（State 3160 弹幕）、`Terry.air` Action 3150/3101/3152。

### 16.1 单招编码

- 招式 `TerryMaxHighAngleGeyser3150`：startup 35 / active 112 / recovery 1 = 148 tick。
- `airMotion`：takeoff 51、landing 81、前进 3、上升 6、重力 0.4；tick 81 落地后继续
  同一招式直到结束。
- 3150 地面冲刺 `12.5 × 0.86^k` 用 tick 31..47 的 17 个 `positionSteps` 表达。
- 5 个接触组：tick 35（首击，伤害 13，停顿 44/46）、tick 48/51/55/59
  （上升连段，伤害 11，停顿 11/13 与 3/5）。
- 5 发定点弹幕：move tick 81/86/91/96/101，偏移 16/32/48/64/80，
  伤害基数 16、停顿 0/5、命中 age 2..10。
- 视觉 `moveTimelines`：`state3150(0) → state3101(48) → state3152(81)`，
  无需拆分多个权威状态。
- `MaxHitstopFrames` 30 → 60（原版 3150 的 pausetime 44,46）。
- 能量与 3050 相同：非 MAX 3000 / MAX 内 1000、清除 MAX、SuperPause 28/28、
  免疫 0..34。

### 16.2 真实 Vulkan 验收

| logic | 事件 |
| --- | --- |
| 115 | QCFx2 + 轻脚 + 重脚识别，power 3000→0，SuperPause 28/28 |
| 150 | 首击：P2 Hitstun，health 1000→908，防守方停顿 46 |
| 207/221/228/235 | 上升连段四次命中：841→760→686→605，击飞 4.5/6.5 |
| 261..281 | 五发 Geyser 依次生成，同屏峰值 5 |
| 263/268/273 | 弹幕命中：493→374→262 |
| 312/332/357 | 倒地 / 起身 / 站立，合计 738 伤害 |

- 截图：`docs/mvp-e/screenshots/e4-3150/`（首击、上升、弹幕、连锁、击飞）。
- 日志：`build/mvp-e/e4-high-angle/run.log`；裁剪轨迹
  `docs/mvp-e/e4/vulkan_trace_3150.txt`。
- 驱动：`--ui-max-high`（训练模式恢复能量 → 真实 QCFx2+轻脚重脚）。

### 16.3 回归与限制

| 项 | 结果 |
| --- | --- |
| C# 全量 | 1810/1810 PASS（新增 3 项 E4b 测试） |
| E4 专项 | 9/9 PASS |
| 3150 表现 | 单招 + moveTimeline，无新增权威状态/快照字段 |
| 未完成 | 3250（E4c）、3300/3350（E4d）、Explod/音效/震动/调色板（E5） |

完整证据：`docs/mvp-e/e4/evidence.json`。

---

## 17. E4c：3250 MAX Buster Wolf

日期：2026-12-10
原版依据：`Terry.cmd:637-683`（`~D,DF,F,D,DF,F,x+y`）、`Terry-H.cns:2484-2725`
（3250 冲撞）、`Terry-H.cns:2727-2915`（3255 收尾）、`Terry.air` Action 3250/3205。

### 17.1 单招编码

- 招式 `TerryMaxBusterWolf3250`：startup 35 / active 67 / recovery 1 = 103 tick。
- 冲撞：tick 35..46 伤害 42，停顿 32/34，击飞 4.5/6.5，接触组 1。
- 位置：tick 36 单步 15 单位（原版接触后立刻切 3255 并停止冲刺）。
- 追打：tick 44 爆炸伤害 34，停顿 11/32，接触组 2；视觉
  `moveTimelines`：state3250(0) → state3205(38)。
- 能量与 3050/3150 相同；SuperPause 28/28；免疫 0..36（AnimElem 12 前）。
- 已知近似：原版 3255 只在 movecontact 后进入；单招编码使用固定 tick，
  挥空也会播放爆炸姿态并可能命中。

### 17.2 真实 Vulkan 验收

| logic | 事件 |
| --- | --- |
| 115 | QCFx2 + 轻拳 + 重拳识别，power 3000→0，SuperPause 28/28 |
| 150 | 冲撞命中：P2 AirHitstun，health 1000→685，攻方停顿 32 |
| 191 | 爆炸命中：health 685→447 |
| 255/275/300 | 倒地 / 起身 / 站立，合计 553 伤害 |
| 148–260 | 视觉剪辑 state3250（70 行）→ state3205（76 行） |

- 截图：`docs/mvp-e/screenshots/e4-3250/`。
- 日志：`build/mvp-e/e4-buster-wolf/run.log`；裁剪轨迹
  `docs/mvp-e/e4/vulkan_trace_3250.txt`。
- 驱动：`--ui-max-buster`。

### 17.3 回归与限制

| 项 | 结果 |
| --- | --- |
| C# 全量 | 1813/1813 PASS（新增 3 项 E4c 测试） |
| E4 专项 | 12/12 PASS |
| 未完成 | 3300/3350 抓取（E4d）、Explod/音效/震动/调色板（E5） |

完整证据：`docs/mvp-e/e4/evidence.json`。

---

## 18. E4d：3300/3350 的适用边界（不新增指令）

原版 `Terry.cmd:891-922`（3300）与 `Terry.cmd:731-778`（3350）都要求
`var(10) = 1` 且 `Helper(40000),var(3) = 1`；`var(10)` 是同一角色的隐藏风格选择器
（0/1/2），不是距离或输入条件。`docs/MVP_E_DEPENDENCIES.md` 已记录：MVP-E 固定
`var(10) = 0`（本项目的 Terry 为 98 默认风格），因此：

- 本风格的 MAX 超必杀为 3050 / 3150 / 3250（E4a–E4c，均要求 `var(10) = 0`）。
- 3300 Dunk Geyser / 3350 MAX Dunk Geyser 属于 `var(10) = 1` 的另一风格分支，
  不在本角色配置的招式表内；不为它们新增非原版指令。
- 若后续加入风格选择（MOW 样式），3300/3350 需复用本节已实现的
  SuperPause / 能量双价 / TargetState / TargetBind 基础，并补充抓取型 TargetBind
  合同；当前不把该分支计入 MVP-E 验收。

结论：E4（MAX 超必杀）在本角色配置内已全部落地；E4d 记录为风格边界而非延期缺陷。

---

## 19. E5：实机输入、超必杀操作与战斗表现

### 19.1 拳脚键位合同（P0-1）

| 项 | 结果 |
| --- | --- |
| 根因 | 训练历史/出招表把 MUGEN LP/HP/LK/HK 顺序当作 A/B/C/D；空中状态按 600/610/630/640 升序错配为 A/B/C/D |
| 修复 | A=LP、B=LK、C=HP、D=HK 全链路统一；AirB→630、AirC→610；`import_air_moves.py` 同步修正 |
| 真实 Vulkan（远距离） | 站 U/I/J/K → 200/230/210/240；蹲 → 400/430/410/440；空中 → 600/630/610/640 |
| 真实 Vulkan（近身） | 站 U → 205；I/J/K 类型不变 |
| P2 | `E5InputContractTests.Player2_AirKickAndPunchUseTheSameContract` 双配置通过 |
| 证据 | `docs/mvp-e/e5/traces/matrix-far.txt`、`matrix-close.txt`、`docs/mvp-e/e5/evidence.json` |

### 19.2 低空越身（P0-2）

- 新增 `originalPush.airCrossoverClearance=64`（仅正式玩家配置）；脚底低于该高度时，
  空中角色不能从地面角色身体一侧穿到另一侧，使用帧开始/候选身体框扫掠判定。
- 真实 Vulkan 小影跳（HyperHop）正面撞站立假人：x 保持 -393216 raw，顶点 y=4010820 raw
  （≈61.2）< 64，未越过。高跳（y=80）单元测试仍合法越身。
- 历史研究配置无该字段，保持原行为；AB 回避/特殊招式 PlayerPush 关闭逻辑不受影响。

### 19.3 超必杀指令容错（P0-3）

- 新增按命令配置 `neutralGapFrames/neutralGapEntries`；正式玩家超必杀 12 帧/2 段，
  历史配置 0（严格相邻）。
- 真实 Vulkan 实测方向历史含 `113:Neutral`、`119:Neutral` 仍识别
  `MaxHighAngleGeyserB → TerryMaxHighAngleGeyser3150`。
- 反例单元测试：严格命令拒绝 Neutral 间隔；超预算拒绝。

### 19.4 ABC 爆气快捷键（P0-4）

- 新增 `FightAction.MaxActivate`，输入层生成 LP|LK|HP；键盘默认 P1 H / P2 Kp3，
  手柄 LeftStick/RightStick；schema 6 迁移只在默认键空闲时补齐，否则显式未绑定。
- 真实 Vulkan：快捷键 H 与物理 U+I+J 均发动 `TerryMaxActivate750`；
  elapsed=6 时 power 3000→2000、MAX 0→1200。
- 训练面板显示 POWER/MAX/COST/GAIN；MAX! 闪光、音效与剩余时间条截图见
  `docs/mvp-e/e5/screenshots/abc/`。

### 19.5 简化超必杀与优先级（P0-5）

| 输入 | 结果 |
| --- | --- |
| 246+A / 246+C | 3050（非 MAX 3000 气；MAX 1000 气）真实 Vulkan 通过 |
| 236236+B / 236236+D | 3150 真实 Vulkan 通过 |
| 246+AC、236236+B+D、236236+AC | 原入口保留 |
| 236236+A/C | MAX 内优先 MAX Power Geyser；非 MAX 保持普通 Power Geyser |
| MAX Buster Wolf | 保留 236236+AC，不用单键 A/C，避免永久遮蔽 Power Geyser |

### 19.6 表现与 Buster Wolf（P1-6~P1-9）

- Geyser 调色板：原版效果精灵使用高调色板区，act01/02 为黑色；按 act03 只重解码
  黑剪影效果组，真实 Vulkan 截图为白/橙能量。
- Explod：3050/3150/3250 SDM 闪光、3250 冲撞爆发、3255 爆炸（3206/3207），
  纯表现层不产生攻击判定；新增 max-burst/super-flash/explosion 音效。
- Buster Wolf：3250 在 `movecontact` 后进入 3255；真实 Vulkan logic=184 进入 3255；
  挥空单元测试不进入 3255，且 3250 recovery 不再播放 3205 爆炸姿态。
- 伤害：继续使用 DynamicAttackDamage 基数与接触/攻防倍率，没有硬编码动态结算结果。

### 19.7 回归

| 项 | 结果 |
| --- | --- |
| C# 全量 | 1824/1824 PASS，0 跳过 |
| 键位自检 | 13/13 PASS（含 max-shortcut） |
| Python 导入器 | 141/141 PASS，0 跳过（NEWKOF_TERRY_AUDIT=仓库根目录） |
| Stage31 定向 | 8 项中 6 通过、2 错误（外部目录 D:\NewKOF-stage30-delivery-r3-stage29 已清理） |
| Stage32 定向 | 13 跳过（冻结输入/外部路径缺失） |
| 未执行 | 13C 323+69、Stage14–26 完整 542 对、Stage29/33 定向、GPU 像素夹具、30/60FPS 对局、PvP/PvC/3v3 完整结算 |

证据：`docs/mvp-e/e5/evidence.json`、`docs/mvp-e/e5/traces/`、`docs/mvp-e/e5/screenshots/`。

### 19.8 交付

- 提交 `177c226` 已推送 `origin/main`（`fca21f9..177c226`）；`checkpoint/mvp-e-e0` 已推送。
- Windows：`build/windows-mvp-e`，`NewKOF.exe` 109,386,752 B（`3536F30B…`）、
  `NewKOF.pck` 151,937,140 B（`E0DF7FD3…`）；包内冒烟 exit=0，ABC 实测
  `power 3000→2000 / max 0→1200`。
- Bundle：`build/NewKOF-mvp-e-e5.bundle`（`BF335366…`，verify okay）。

### 19.9 实机反馈修正 r2（2026-12-11）

| 反馈 | 根因 | 修正与实测 |
| --- | --- | --- |
| 空中 JB 播成 JC 动作 | E5 重命名 610/630 条目时 `binding.moves` 图集交叉：630 指向 air_heavy_punch（610 图），610 指向 air_light_kick（630 图） | 生成器 `fix_air_moves` 按按键语义显式校正：AirB(630)→air_light_kick、AirC(610)→air_heavy_punch；真实 Vulkan matrix 空中 U/I/J/K = 600/630/610/640，且 `AirKickAndPunchUseTheirOwnSpriteClips` 断言绑定 |
| 跳跃完全不推动对手 X | `airCrossoverClearance` 越界时把空中角色单方面钳在对手身位外，推挤重叠被提前消掉 | clearance 触发改为原版等权推挤分离（空中退回原侧、对手被推向另一侧，墙角剩余由空中承担）；真实 Vulkan HyperHop：P1 未越身，P2 x 从 35.2 被推到 75.5；单元测试断言对手位置变化 |
| 246+C 无效变成普通拳 | 真实 246 会经过 DownBack 过渡方向，序列 `[Down,Back,Forward]` 严格相邻无法匹配；A 与 C 均受影响（A 落到 BackKnuckle300） | 新增按命令 `transitionGapFrames/transitionGapEntries`（正式超必杀 8 帧/2 条，历史 0）；真实 Vulkan 246+C = `TerryMaxPowerGeyser3050`，power 3000→0；单元测试 A/C 双键通过 |
| ABC 快捷键实际出 AB 闪避；物理三键不爆气 | 裸键匹配允许超集（ABC 边沿同时匹配 AB/单键）；MAX 条件不足时状态机回退到 AB 候选；三键跨帧时 A+B 先被消费 | 新增 `exactButtons`（按下集合必须完全一致）、`matchHeldChord`（按住组合跨帧）、`chordWindowFrames`（AB 等 1 帧）与组合独占过滤（ABC 候选存在时丢弃其子集候选）；真实 Vulkan：O 快捷键、U+I+J 同帧、A+B 后下一帧 +C 均发动 750，elapsed=6 时 3000→2000 / MAX 0→1200；0 气/已 MAX 时不再出 AB 或普通技 |
| 小键盘 Enter 无法识别 | 菜单确认只绑定 `Key.Enter` | 默认 Confirm = `Enter/KpEnter`；旧配置仅在 Confirm 含 Enter 时补 KpEnter（不改其它自定义键）；`MenuInputRouter` 将 KpEnter 作为固定确认别名；键位自检 14/14（`kp-enter`） |
| 设置界面按钮不对称 | 恢复默认与返回都排在左侧 | 恢复默认 x=24、返回 x=834（面板宽 1088、按钮宽 230），相对中心对称；真实 Vulkan keyconfig 截图与 24 项导航通过 |

回归：C# 1836/1836（新增 12 项）；Python 141/141；键位自检 14/14；真实 Vulkan 场景
`abc`、`abc-physical`、`abc-chord`、`simple-c`、`matrix`、`lowhop`、`keyconfig` 全部 exit=0。
证据：`docs/mvp-e/e5/r2/screenshots/`、`docs/mvp-e/e5/r2/traces/`。

交付：提交 `4173df7`（代码）与 `528a657`（交付记录）已推送 `6478be7..528a657 main -> main`；
Windows 包覆盖 `build/windows-mvp-e`（`NewKOF.exe` 不变 `3536F30B…`、`NewKOF.pck`
151,940,724 B `6839AD09…`），上一版完整备份 `build/windows-mvp-e-e5-r1`；bundle
`build/NewKOF-mvp-e-e5-r2.bundle`（`8FF0C329…`，complete history，verify okay）。
包内启动可进入训练战斗；导出包内的自动输入驱动未完成，输入/表现验收以开发树
真实 Vulkan 场景为准（未以旧构建结果冒充）。

### 19.10 实机反馈修正 r3（2026-12-11）

| 反馈 | 根因 | 修正与实测 |
| --- | --- | --- |
| AB 快捷键/手动 AB 失效 | AB 的保留占位 `ReservedGroundRecovery` 先消费按键边沿；AB 等待窗口结束时若已松开，`heldAttacks` 检查失败 | `PressRecord` 新增 `Held`（边沿发生时的按住集合）；窗口命令可复用已被占位消费的边沿并按命令去重；AB 窗口 2 帧。真实 Vulkan：按 L 后 logic=111 发动 `TerryDodgeForward700N` |
| 手动 ABC 识别不出 | A 先按会立即出轻拳；A→B→C 的中间边沿被单键/占位消费 | 地面 A/B/C 与 AB 等待 2 帧、空中单键 0 帧；组合窗口使用边沿当时的按住集合。真实 Vulkan：同帧三键与 A+B→+C 跨帧均发动 750（3000→2000 / MAX 0→1200）；单元测试覆盖 A→B→C 每帧一键 |
| 246+C 无响应 | 原序列要求 Down→Back→Forward 严格顺序，玩家常省略 Down 或带过渡方向 | 正式配置 246 系列只要求 `Back → Forward`（Down 为可选前置），按键容差 8 帧、序列窗口 48 帧；真实 Vulkan 246+C 发动 3050，power 3000→0 |
| 推挤时视觉站立不动 | 无输入的被动位移不播放步行；贴墙被挤时位置不再变化 | 被动位移按实际方向播放 walk/walk_back；对手仍朝自己按住前进且贴身时保持 walk_back。真实 Vulkan：P1 前进将 P2 从 x=158 推到墙 160，P2 持续 walk_back，P1 播放 walk |
| 板边拳脚无击退表现 | 击退速度仍指向墙，但权威位置被场地边界钳制，位置不变 | 纯表现层贴墙抖动：Hitstun/Blockstun、击退速度指向墙且已在边界时，节点左右交替 2px；不改变坐标/碰撞框/击退规则 |

回归：C# 1843/1843（新增 7 项）；Python 141/141；键位自检 14/14。
证据：`docs/mvp-e/e5/r3/traces/`（AB、ABC、246C、推挤步态）。

交付：提交 `1cd7771` 已推送 `da6da64..1cd7771 main -> main`；Windows 包覆盖
`build/windows-mvp-e`（`NewKOF.exe` 不变 `3536F30B…`、`NewKOF.pck` 151,940,628 B
`5FCF3B30…`），上一版备份 `build/windows-mvp-e-e5-r2`。包内已确认可启动、加载玩家键位、
进入训练战斗并恢复能量；包内自动输入驱动未完成，输入验证以开发树真实 Vulkan 为准。

### 19.11 超必杀取消（2026-12-11）

- 正式玩家配置：地面拳脚（5A/5B/5C/5D/2C/2D 各近远/蹲姿变体）、特殊技
  （Back Knuckle 300、Rising Upper 310）、普通必杀（Power Wave 1000、Rising Tackle 1200/1210）
  与地面 CD（250）在**命中或防御确认后**可以取消成超必杀：
  普通 3000/3010、MAX 3050/3150/3250，以及 MAX 内的 3050Weak/3050Strong。
- 取消规则：`windowFirstFrame=1`、`windowLastFrame=总帧-1`、`phases=Active,Recovery`、
  `requiresHitConfirm/requiresBlockConfirm=true`、`maximumInputAge=24`；空挥不可取消。
- 取消目标与普通选招共用同一能量/MAX 门禁（新增 `CanStartTarget`）：3000/3010 需 1000 气，
  3050/3150/3250 非 MAX 3000 气、MAX 内 1000 气，MAX 版只在 MAX 内可选；
  能量不足或模式不符时取消失败，不会免费发动。
- 别名命令（246+A/C 等）按目标招式表匹配，因此可以用简化指令取消。
- 超必杀输入命令配置 `bufferPolicy.preserveDuringHitPause`：命中停顿中输入仍保留，
  停顿结束后立即取消；`maximumInputAge=24` 覆盖轻/重攻击停顿。
- 验证：`NormalAttack_CanCancelIntoMaxSuper`、`SpecialMove_CanCancelIntoMaxSuper`
  通过；无命中、无气反例拒绝；C# 1850/1850、Python 141/141。
- 历史 Stage32/33 配置未添加这些取消；只改正式玩家配置与共享内核门禁。
- 最终包（含取消）：`build/windows-mvp-e` 覆盖导出，`NewKOF.pck` 152,021,364 B
  `13B84006…`；上一版 r3 包备份 `build/windows-mvp-e-e5-r3`。
- 提交 `c6d3554` 已推送；完整 bundle `build/NewKOF-mvp-e-e5-r3.bundle`
  （`701D81A0…`，complete history，verify okay）。

### 19.12 实机反馈修正 r4（2026-12-11）

| 反馈 | 根因 | 修正与实测 |
| --- | --- | --- |
| 站 B 无动作但能识别 | 旧命令表按 MUGEN LP/HP/LK/HK 顺序生成：`5B` 绑定重拳、`5C` 与 `2C` 都绑定轻脚。按 B 时 `2C`（蹲轻脚）先匹配并删除按键边沿，站立姿态又拒绝蹲姿招式，最终无招可出 | 生成器 `fix_ground_commands`：`5A=LP、5B=LK、5C=HP、5D=HK`；蹲姿变体并入 `5A–5D`（400/430/410/440），删除会抢占 B 键的 `2C/2D` 命令；`binding.moves` 按 MoveId 不受影响。真实 Vulkan：按 I → `5B` → `TerryStandLightKick230`；九宫格矩阵站/蹲/空全部正确 |
| 手动 ABC 仍无效/识别不出 | ① 上述 B 键边沿被 `2C` 抢走；② 按住 ABC 时 `AB` 仍可从更早的 A+B 子集边沿成立，条件不足时回落成闪避 | `FindChordEdge` 增加当前按住集合检查：仍按住更长组合（ABC）时，子集组合（AB）不得再由旧子集边沿成立；松开后的点按仍由边沿快照容忍。真实 Vulkan：物理三键、A+B 后 +C、O 快捷键均发动 `TerryMaxActivate750`；0 气时按住 ABC 不再出 AB 闪避 |
| 246+C 可以发动 | r3 为了让输入更容易，临时改成只要求 Back→Forward | 按实机要求恢复 **下方向必须输入**：`MaxPowerGeyser*` 方向 `Down → Back → Forward`，保留 Neutral 间隔与过渡方向容错；真实 Vulkan `simple-c` 仍发动 3050 |
| 推挤时双方动作不对 | r3 的“被动位移播放 walk_back”和“贴墙被挤保持 walk_back”会把被推方/互相推挤双方都判断成后退 | 步行/后退动画完全由玩家前后输入驱动；删除被动位移推断与贴墙推断。真实 Vulkan：P1 顶住 P2 时 `clip=walk`，P2 无输入被推时 `clip=idle`；贴墙后 P1 仍 `walk`、P2 仍 `idle` |
| 板边拳脚没有击退 | r3 用纯表现贴墙抖动，理解错误 | 删除贴墙抖动；新增数据开关 `originalPush.wallKnockbackTransfer`（历史配置缺省 false）：地面普通拳脚命中/防御时，受击者被墙钳制掉的位移转给攻击方，攻击方真实后退。真实 Vulkan：P2 在 x=160 被重拳命中，P1 从 x≈130 后退到 x≈66；P2 保持钉在墙边 |

回归：C# 1860/1860（新增站 B、蹲 B、ABC 不回落、板边后退等 6 项）；Python 141/141。
真实 Vulkan：`stand-b`、`abc-physical`、`abc-chord`、`abc`、`ab`、`simple-c`、`matrix`、
`push`、`wall-knockback` 全部 exit=0。
证据：`docs/mvp-e/e5/r4/traces/`。

交付：提交 `8679a7d` 已推送 `9c3415c..8679a7d main -> main`；Windows 包覆盖
`build/windows-mvp-e`（`NewKOF.exe` 109,386,752 B `3536F30B…`、`NewKOF.pck`
152,019,492 B `FC1EB904…`、`data_NewKOF_windows_x86_64/NewKOF.BattleCore.dll`
648,192 B `177F3804…`；包内冒烟 exit=0，并进入训练战斗）；上一版备份
`build/windows-mvp-e-e5-r3-supercancel`，更早备份 `r3`/`r2`；bundle
`build/NewKOF-mvp-e-e5-r4.bundle`（`8A446911…`，complete history，verify okay）。

### 19.13 实机反馈修正 r5（2026-12-11）

| 反馈 | 根因 | 修正与实测 |
| --- | --- | --- |
| 手动 ABC 仍识别不出；练习模式读不到三键 | 真实键盘常无法同时保持三键（按键冲突）：第三键的按下边沿不满足“三键同时按住”的 `Held` 快照，训练输入只显示实际收到的两键。另有少数布局下 Godot 的 `Keycode` 为空，第三键被静默丢弃 | `CommandDefinition` 新增 `rollingChordFrames`：窗口内出现全部所需按键的**按下边沿**即可完成组合，不要求同时按住；`MaxActivate` 用 4 帧滚动窗口，地面 A/B/C 与 AB 也等待 4 帧给第三键让路。`KeyboardInputMap` 在 `Keycode` 为空时回退 `PhysicalKeycode`。真实 Vulkan：A→B→松开 A→C（滚动）发动 `TerryMaxActivate750`；同帧三键与 A+B→+C 仍发动；AB 无第三键时仍发动闪避 |

回归：C# 1864/1864（新增滚动组合、AB 窗口等 4 项）；Python 141/141。
真实 Vulkan：`abc-rolling`、`abc-physical`、`ab` 全部 exit=0。
证据：`docs/mvp-e/e5/r5/traces/`。
说明：如果键盘在硬件层完全不发送第三键（操作系统收不到任何 keydown），软件无法凭该键识别；
此时请使用 A+B→C、A→B→C 快速点按，或 ABC 快捷键（默认 P1 O / P2 小键盘 3）。

交付：Windows 包覆盖 `build/windows-mvp-e`（`NewKOF.exe` `3536F30B…`、`NewKOF.pck`
152,019,556 B `EAD70A…`、`NewKOF.BattleCore.dll` `78D757…`；包内冒烟 exit=0，
进入训练战斗）；上一版备份 `build/windows-mvp-e-e5-r4`，更早备份 `r3-supercancel`/`r3`。
提交 `d8a28ad` 已推送 `72cf99c..d8a28ad main -> main`；bundle
`build/NewKOF-mvp-e-e5-r5.bundle`（`4082004E…`，complete history，verify okay）。

### 19.14 实机反馈修正 r6（2026-12-11）

| 反馈 | 根因 | 修正与实测 |
| --- | --- | --- |
| 输入测试页文字不在框内 | 面板高度 520 不足，11 行键位列表最后几行（CD/ABC）落到圆角框外 | 面板高度 520→560，底部返回提示下移到 688；真实 Vulkan 截图 `r6/inputtest.png` 中所有键位都在框内 |
| KO 后立即冻结画面播报，下一场开始过早 | D89 终局冻结在 KO 帧立刻生效，当前招式/击飞/倒地没有播完 | 新增可选 `playRoundEndOutro`（玩家对局启用，历史配置默认 false）：KO 后回合保持进行中、锁输入并禁用新命中，当前动作/击飞/倒地/实体继续；双方动作停止后才结算 KO 并进入原有胜利播报（时长不变）。真实 PvP：P1 在 KO 后继续 Active/Recovery，随后才进入下一回合 |
| 角色死亡时站立 | 地面受击致死的 KO 仍走 Hitstun 倒计时并站起 | 体力归零且在地面的受击/防御角色强制转入 Knockdown（240 帧），空中击飞落地后自然倒地；真实 PvP：P2 health=0 当帧 `state=Knockdown stun=240` |
| 2626+A/C 没有闪光 | 普通 Power Geyser 3000/3010 的 `binding.effects` 为空 | 为 3000/3010 增加 `sdm_flash_a(tick 0)`/`sdm_flash_b(tick 12)`；所有 SDM 闪光改为 additive，消除黑色底圈。`EffectAudit` 与 `r6/geyser-flash-*.png` 通过 |
| 集气系统似乎没实装 | 实际已按原版 getpower/givepower 在命中/防御时增长，只是单次数值较小 | 真实 PvP 审计：P1 重拳命中 0→93（两个接触组），P2 被击 0→15；证据 `r6/power-audit.txt`。当前没有随时间/空挥自动集气 |

回归：C# 1867/1867（新增终局演出与 KO 倒地 3 项）；Python 141/141。
真实 Vulkan：`inputtest`、`geyser-a`、PvP KO 流程、`power-audit` 全部 exit=0。
证据：`docs/mvp-e/e5/r6/`。
交付：Windows 包覆盖 `build/windows-mvp-e`（`NewKOF.exe` `3536F30B…`、`NewKOF.pck`
152,021,588 B `466A46…`、`NewKOF.BattleCore.dll` `80471E…`；包内冒烟 exit=0）；
上一版备份 `build/windows-mvp-e-e5-r5`，更早 `r4`/`r3-supercancel`。
提交 `53732aa` 已推送 `99db26f..53732aa main -> main`；bundle
`build/NewKOF-mvp-e-e5-r6.bundle`（`3951F1…`，complete history，verify okay）。

### 19.15 实机反馈修正 r7（2026-12-11）

| 反馈 | 根因 | 修正与实测 |
| --- | --- | --- |
| 角色死亡倒地后仍可能起身 | r6 只把地面致死角色强制为 `Knockdown`（240 帧），倒地/起身计时仍按帧递减；长收招或残留实体使终局演出超过「倒地 + 起身」帧数时，死者进入 `Wakeup`，随后又被强制倒地 | 终局演出期间每帧重置倒地计时：`ForceKnockoutFall` 把 `Knockdown/Wakeup/Landing` 等地面状态统一转回 `Knockdown` 并重置 240 帧。真实 PvP（hp=20）：KO 后同一回合内死者始终 `state=Knockdown`、`clip=launch_Lying`，直到回合结算；新增单测 `KnockoutOutro_DeadFighterDoesNotGetUpBeforeRoundEnds`（长收招 120 帧） |
| 倒地/结算时出现红色打击火花 | `Knockout` 事件只在回合真正结算帧发出（终局演出后），其红色 `FeedbackKind.Knockout` 火花被延迟到倒地之后，看起来像一次奇怪的受击火花 | KO 的红色火花不再生成（`CueStyle` 返回透明/0），KO 音效与胜利播报保持不变；真实 PvP 日志中不再出现 `FeedbackAudit kind=Knockout` 视觉火花 |
| PvP 看不到气条变化；练习模式设置气条后需重进菜单才刷新 | HUD `PowerBar` 只更新 `Value`，`_Process` 每帧只对生命条/MAX 条 `QueueRedraw`，能量槽没有重绘，首次绘制后一直显示旧值 | `GameHud._Process` 补上 `_p1Power/_p2Power.QueueRedraw()`。真实 PvP：P1 重拳命中后 `[PowerAudit] 0→93`，截图 `r7/ui-00795-state-00090.png` 中 P1 能量槽左端出现填充；练习模式能量设置同样实时刷新 |
| 对方出飞行道具时拉后，人物定在原地却播放行走动画 | 防御威胁使后退走位被冻结（`HasForwardGuardThreat`），但表现层仍按 `BackHeld` 选择 `walk_back`；普通拳脚与必杀/飞行道具共用同一步态规则 | 新增 `AnimationResolver.ResolveGuardStance`：拉后、站立且本帧未实际位移时，若威胁来自非普通拳脚招式（特殊技/必杀/超必杀/投技/回避/MAX）或前向范围内的飞行道具，播放 `guard`；普通拳脚与仍能实际后退时保持 walk/walk_back。真实 Vulkan `guard-stance`：logic 54 拉后仍在行走，logic 68（Power Wave 威胁）切换为防御姿态 |

回归：C# 1870/1870（新增 KO 不提前起身 1 项、防御姿态 2 项）；Python 141/141。
真实 Vulkan：`guard-stance`、PvP KO 终局、`power-hud`、训练包内冒烟全部 exit=0。
证据：`docs/mvp-e/e5/r7/`（`guard-stance-r7.log`、`ko-outro-r7.log`、
`power-hud-r7.log`、`ui-00718-state-00054.png`、`ui-00721-state-00068.png`、
`ui-00795-state-00090.png`、`ui-00837-state-00110.png`、`package-smoke.log`）。
交付：Windows 包覆盖 `build/windows-mvp-e`（`NewKOF.exe` `3536F30B…`、
`NewKOF.pck` 152,021,588 B `B66A4C04…`、`NewKOF.BattleCore.dll` `6D161A8F…`，
总 342,788,317 B；包内冒烟 exit=0 并进入训练战斗）；上一版备份
`build/windows-mvp-e-e5-r6`，更早 `r5`/`r4`/`r3-supercancel`。

### 19.16 稳定性收口 r8（2026-12-11/12）

| 项目 | 结果 |
| --- | --- |
| 超必杀取消最终合同 | 普通拳脚/特殊技允许；普通必杀（能量波 1000/1050、Rising Tackle 1200/1210）与超必杀来源禁止；地面 CD 保持既有合同。允许来源规则统一为 `window 1..total-1`、`maximumInputAge=24`、命中/防御确认、禁空挥 |
| 生成器清理/幂等 | `patch_super_cancels` 删除旧配置中 21 条非法必杀→超必杀关系（默认模式）并重建允许来源规则；默认/模式2 四份配置连续执行两次 SHA-256 不变；别名首次生成即带 48/8/8/12 容错与 `preserveDuringHitPause` 缓冲 |
| 真实 Vulkan 正/负向 | 5A 命中后 logic 42 输入、logic 43 取消成 `TerryPowerGeyserWeak3000`，power 3000→2000；能量波 Recovery 中输入超必杀不取消、不扣气（`r8/normal-cancel.log`、`r8/special-no-cancel.log`） |
| HitStop 输入年龄 | `BufferedResult.InputAge` 在 `preserveDuringHitPause` 命令的停顿期间冻结；`maximumInputAge` 改用该年龄。单测覆盖长 HitStop、真正过期输入拒绝、无策略历史命令保持全局帧差 |
| 识别消费分离 | 候选识别期间不删除/不提前标记按键；滚动组合与窗口裸键消费索引在仲裁后统一提交。新增候选顺序无关与 AB 等待 ABC 滚动窗口测试 |
| 终局权威状态 | 新增 `BattleState.RoundOutro`（StateVersion 24）：KO 成立帧/结果/原因/最大帧数；年龄由帧号推导。新模拟器实例从 KO 中段快照恢复与连续运行同帧结束、结果一致（`KnockoutOutro_AuthoritativeReplayAcrossSimulatorInstances`）。投技 KO 保留 `ThrowLock` 直到绑定/释放收尾完成，再进入倒地与结算 |
| KO 后残留实体 | 终局阶段停止飞行道具对角色伤害结算；对照单测证明同一枚弹在非终局会扣血，终局中 P1 保持 1000 且结果为 P1Win（`KnockoutOutro_ResidualProjectileDoesNotDamageWinner`） |
| 输入延迟 | ABC 快捷键 `chordWindowFrames: 4→0`（保留 4 帧滚动窗口）：真实 Vulkan logic 20 按 H，logic 21 进入 `TerryMaxActivate750`；普通拳脚仍保留 2 帧让路窗口，AB 保留 4 帧手动组合等待 |
| 回归 | C# 1883/1883（新增 13 项）；Python 141/141；键位自检 14/14；P6 拳脚/推挤/防御姿态专项 70/70 |
| 历史冻结回放 | Stage14：8 对 / 640 帧 / 2,560 行 Matched；Stage15 headless 回放产生完整权威日志后在 Godot Mono 关闭阶段出现 `0xC0000005` GC 终结器崩溃（已知引擎竞态，重试两次均在不同场景关闭时崩溃），未记为战斗不一致；Stage16–26 未完成。详见 `build/stage33-frozen-r8-check.log` 与 `r8-*` 日志 |
| 运行包 | `build/windows-mvp-e`：EXE 109,386,752 B `3536F30B…`、PCK 152,014,740 B `9BC0B6B9…`、`NewKOF.BattleCore.dll` `B0188E9B…`，总 342,787,405 B；包内训练冒烟 exit=0。上一版备份 `build/windows-mvp-e-e5-r7` |
| 磁盘清理 | 删除旧 E4/E5-r3..r6/MVP-D 导出包与 r2..r6、E0、MVP-D bundle，释放约 3.7 GB；保留 r8 包、r7 回退包、最新 bundle、Git 历史、`local-mugen` 冻结归档与 docs 证据；docs 生成 `.import` 不再入库（`.gitignore`） |

证据：`docs/mvp-e/e5/r8/`（`normal-cancel.log`、`special-no-cancel.log`、
`abc-shortcut.log`、`ko-outro.log`）。







## 19.17 R9 战斗细节与超必杀补全

| 项目 | 结果 | 证据 |
| --- | --- | --- |
| 普通拳脚错误爆气音 | PASS | 删除 MoveId 子串回落；5C 真实 Vulkan 无 AudioAudit，CD 播放 `terry-blowback.wav` snd(10,11)；`moveSounds` 数据驱动 |
| MAX 爆气音 | PASS | `TerryMaxActivate750` tick 0 `terry-max-voice.wav` snd(10,13)、tick 8 `terry-max-burst.wav` snd(8,1)；真实 Vulkan `--ui-e5=abc` |
| 5C 非法追地 | PASS | 正式配置全部攻击/投射物 `rejectsLyingTargets=true`；单测 5C 对 Knockdown 无 Hit/Block、无扣血、无连击、无 hitstop；空中受击仍可命中 |
| 能量槽显示 | PASS | 1943 能量像素测量：P1 100%/94.3%/0%，P2 0%/94.3%/100%（镜像）；训练面板 POWER 1943/3000 一致 |
| MAX 时间条 | PASS | 激活后显示 `MAX 19.x` + 橙色条；未激活/结束隐藏，无黑色空槽；P2 同样镜像 |
| 普通 High Angle | PASS | 3100（B）/3110（D）真实 Vulkan 发动，1 发 3120 Geyser；1000 气；与 MAX 3150 的 5 发差异来自原版 |
| 普通 Buster Wolf | PASS | 3200（A/C）真实 Vulkan 发动；movecontact 后进入 3205；挥空不进入爆炸；1000 气 |
| 普通/MAX 独立入口 | PASS | 单键=普通版、AC/BD=MAX；满气单键仍普通版（2000 气余量）；MAX 内单键自动 MAX 变体；全部 14 项单测通过 |
| 能量消费 | PASS | 普通 1000；MAX 非 MAX 3000、MAX 中 1000 并清 MAX；不足不发动、不回落 |
| 取消合同 | PASS | 新普通超必杀均进入允许来源取消目标；普通必杀/超必杀来源仍无超必杀目标；E5R8 测试全通过 |
| 生成器幂等 | PASS | 连续两次 `--write` 后 dry-run `0 changes`；四份配置 SHA-256 不变 |
| 回归 | PASS | C# 1909/1909、Python 141/141、键位自检 14/14 |
| 历史冻结回放 | PASS（542 对） | Stage13C 323 角色/实体帧 + 69 取消帧 Matched。Stage14–26 共 542 对 / 65,069 逻辑帧 / 528,586 权威行全部 Matched：14 8 对、15 28 对（重试 2 次关闭竞态）、16 58、17 45、18 53、19 10、20 41、21 47、22 29、23 47、24 63、25 58、26 55。Stage24–26 归档早于 E4a 新增的 `[CommandAudit] dirs=` 诊断字段；用显式 `--strip-command-audit-dirs` 仅剥离该字段后逐字节一致（direction/before/after/committed/candidates 均比较），归档未修改。日志 `local-mugen/r9-final-stage14..26.log`、`local-mugen/r9-final-normalized.log` |
| 退出竞态 | 已缓解 | headless `_ExitTree` 做 GC/finalizer drain 后，Stage15 仍触发 2 次 finalizer 重试，其余 stage 无重试；重试后全部 Matched，未出现战斗不一致。harness 保留一次有界重试 |

## 19.18 R10 实机反馈修订

| 项目 | 结果 | 证据 |
| --- | --- | --- |
| 模式 2 板边 26A | PASS | `TerryPowerWave1070` timeline 判定后缘延伸到 -76，保留生成点与速度；单测贴墙 170/192 命中，不再是“无判定直接消失” |
| MAX 喷泉板边 | PASS | 定点 timeline 投射物在空间不足时按整组最大偏移等比压缩；单测 3050 在 [-200,200] 墙边全部生成在界内并命中 |
| 板边贴画面 | PASS | `StageCatalog` 改用摄像机停住后的画面边缘计算可走边界，去掉 [Bound] screenLeft/Right 内缩；真实 Vulkan 墙角截图 `docs/mvp-e/e5/r9-feedback/wall-max-geyser/` |
| 246 残留 ← | PASS | 指令匹配视图在 ←+→ 同时存在时接受当帧 →；真实 Vulkan `--ui-e5=simple-a-held-back` 发动 3000，AudioAudit snd(9,0)/10,30/10,31/6,1 |
| High Angle 击飞 | PASS | 真实 Vulkan `--ui-e5=high-b` 命中后对手空中受击并击飞；单测板边喷泉 ProjectileHit 后 AirHitstun、VelocityY=6.5 |
| Buster Wolf 挥空 | PASS | 3200 不再 tick 38 切 3205；挥空仅 snd(9,0)/10,49，无爆炸姿态/语音；单测确认不进入 3205 |
| Buster Wolf 命中 | PASS | movecontact 进入 3205，tick0 s10,50、tick2 s12,10；单测与真实 Vulkan 一致 |
| 固定伤害 | PASS | 正式配置 `damageRules.varianceMaximum=0`；两种模式单测断言；不再随机浮动 |
| 对战 BGM | PASS | 统一循环 `data/audio/bgm/battle-dawn.mp3`；日志 `[Bgm] ... loop=True` |
| 选人 BGM | PASS | `select.mp3` 改为 `loop=False`；日志确认只播一次 |
| 回归 | PASS | C# 1918/1918、Python 141/141、键位自检 14/14；生成器连续两次 0 changes |
| 历史冻结回放 | PASS（542 对） | r10 构建上 Stage14–26 共 542 对 / 65,069 逻辑帧 / 528,586 权威行全部 Matched，零关闭重试；Stage24–26 仍用 `--strip-command-audit-dirs` 兼容 E4a 前归档格式，归档未修改。日志 `local-mugen/r10-final.log` |
| 交付包 | PASS | `build/windows-mvp-e` PCK 154,147,132 B `7938EAE4…`、DLL 662,528 B `FA5A5117…`、总 344,933,117 B；headless exit=0；上一版 `build/windows-mvp-e-e5-r9`；bundle `build/NewKOF-mvp-e-e5-r10.bundle` 252,978,582 B `7FB58A55…`，verify okay；已推送 origin/main |
