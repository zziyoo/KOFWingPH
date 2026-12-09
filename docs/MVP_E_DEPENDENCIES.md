# MVP-E 依赖研究：MAX 模式与超必杀（只研究，不实现）

本文件只记录原版取证与对现有 BattleCore 的依赖，不在 D8 实现任何 MAX/超必杀。
所有结论来自固定原版 Terry（98 版）数据，未修改原文件。

## 1. 取证材料

- 原版目录（只读）：
  `local-mugen/stage26-native-engine/engine/chars/terry/B1.5泰利（98版）/`
- `Terry.cmd`（Shift-JIS）：命令表与 `[Statedef -1]` 状态入口。
- `Terry.cns`、`Terry-2-3.cns`、`Terry-H.cns`（Shift-JIS）：模式、资源、
  MAX 发动与超必杀状态。
- 行号与原文件一致（分析时仅在内存中按 CP932 解码，未改写原文件）。
- 现有相关实现：D3 能量（`FighterState.Power`、`DynamicDamageRules` fvar7/fvar8）、
  D5 投技时间线（`ThrowTimeline`/`ThrowLock`）、D6 防御取消（`GuardCancelDefinition`）。

## 2. 模式与资源

| 项 | 原版事实 | 位置 |
| --- | --- | --- |
| ADV/EX 模式 | `var(9)=0` 为 ADV，`var(9)=1` 为 EX；由调色板（PalNo 1–3、7–9）决定 | `Terry-2-3.cns:205-215` |
| EX 蓄力 | EX 下 `fvar(9)` 自动蓄力；满 1000 时自动 `var(40)=1000/1800` | `Terry-2-3.cns:336-353` |
| MAX 计时 | `var(40)` 每帧 -1；发动时置 1200；归零后清除 | `Terry-2-3.cns:359-370` |
| MAX 发动 | 状态 750；`AnimElem=3` 时 `PowerAdd=-1000` 且 `var(40)=1200` | `Terry.cns:1958-2007` |
| 能量上限 | 3000（3 格）；D3 已实现 | `Terry-N.cns` 资源段、`FighterState.MaxPower` |

## 3. 指令与入口（已确认）

| 动作 | 输入 | 状态 | 条件 |
| --- | --- | --- | --- |
| MAX 发动 | `x+a+y`（轻拳+轻脚+重拳）或 `c` | 750 | `power>=1000 && var(40)=0`，地面，ctrl |
| 弱/强 Power Geyser | `↓↘→↓↘→ + x / y`（各 30 帧） | 3000 / 3010 | `power>=1000 && var(40)=0`（ADV） |
| 弱/强 High Angle Geyser | 同指令 `+ a / b` | 3100 / 3110 | 同上；`var(10)=0` 选择本分支 |
| Dunk Geyser | 同 High Angle 指令 | 3300 | `var(10)=1` 且 `Helper(40000),var(3)=1` |
| Buster Wolf | 同 High Angle 指令 | 3200 | `var(10)=2` 且 `Helper(40000),var(3)=1` |
| MAX Power Geyser | `↓←→ + x+y`（21 帧） | 3050 | `power>=3000 && var(40)=0`（ADV） |
| MAX High Angle Geyser | `↓↘→↓↘→ + a+b` | 3150 | 同上 |
| MAX Buster Wolf | `↓↘→↓↘→ + x+y` | 3250 | 同上 |
| MAX Dunk Geyser | 同 High Angle 指令 | 3350 | 同上且 `var(10)=1` |

- 命令定义：`Terry.cmd:87-98`（MAX 三条）、`Terry.cmd:105-132`（普通三条）。
- 状态入口：`Terry.cmd:595-816`（MAX 超必杀）、`Terry.cmd:830-949`（普通超必杀）。
- `var(10)` 是同指令分支选择器（0/1/2），不是距离判断；`var(9)=1` 时改用 EX 低血量条件。
- EX 下 `(1000*Life/LifeMax)<=250` 也可进入 MAX 超必杀；ADV 必须 3000 气。

## 4. 状态行为契约

| 状态 | 扣除 | MAX 计时 | 超必杀停顿 | 无敌 | 附注 |
| --- | --- | --- | --- | --- | --- |
| 3000/3010 | `-1000`（仅 `var(40)=0`） | 置 0 | 28/28 帧 | `NotHitBy SCA` 起手 | 弹幕 Helper `Proj` id 3000 |
| 3050 | `poweradd=-1000` + `-2000` | 置 0 | 28/28 | SCA | SDM Helper 7010 + 多弹 id 3000/3001/3002 |
| 3100/3110 | `-1000` | 置 0 | 28/28 | SCA | HitDef 在 AnimElem 6 |
| 3150 | 同 3050 | 置 0 | 28/28 | SCA | SDM 7010 |
| 3200 | `-1000` | 置 0 | 28/28 | SCA（起手 8 帧） | 突进 + HitDef，`var(12/13)` 控制重复命中 |
| 3250 | 同 3050 | 置 0 | 28/28 | SCA | SDM 7010 |
| 3300 | `-1000` | 置 0 | 28/28 | 全程 SCA | 抓取型：`TargetState 3310/3311` |
| 3350 | 同 3050 | 置 0 | 28/28 | SCA | MAX 抓取型 |

- 证据：`Terry-H.cns:7-60`（3000）、`140-190`（3010）、`426-500`（3050）、
  `889-940`（3100）、`1041-1090`（3110）、`1565-1615`（3150）、
  `2149-2210`（3200）、`2484-2545`（3250）、`2921-2970`（3300）、
  `3361-3410`（3350）。
- 所有超必杀 `SuperPause: time=28, movetime=28, darken=0, p2defmul=1.0`。
- 伤害表达式沿用 `fvar(7)`/`fvar(8)`、`var(21)`、`var(6)`，与 D5 投技同一动态伤害管线。

## 5. 投技/抓取型超必杀（与 D5 的关系）

- 3300 Dunk Geyser：`Statedef 3305` 在 `time=0` 对目标 `TargetState 3310`，
  每帧 `TargetBind pos=42,-40`；落地后进入 3306，`TargetState 3311`、
  `TargetBind pos=64,0`，再生成 Helper 弹 `id=3000` 后回待机。
  （`Terry-H.cns:3165-3312`）
- 3350 MAX 版本结构相同（`Terry-H.cns:3605-3790`）。
- 该抓取不是地面普通投：目标被带到空中并绑定，直到落地/爆炸；与 D5
  `ThrowTimeline` 的逐段 Bind/释放模型接近，但需要空中绑定、宽度调整（`Width 64`）、
  全程 `NotHitBy SCA`、超必杀停顿与 Helper 弹幕，当前 `ThrowLock` 不覆盖这些。

## 6. 与现有 BattleCore 的差距

| 依赖 | 现状 | MVP-E 需要 |
| --- | --- | --- |
| MAX 模式计时 `var(40)` | 无 | 新增权威字段（倒计时）与 HUD 状态；进入/退出/回合清理 |
| MAX 发动状态 750 | 无 | 专用状态/动画、1000 气原子扣除、20 秒计时 |
| EX 模式（palette 选择） | 无 | 角色模式数据（ADV/EX）+ `fvar9` 蓄力 |
| 超必杀停顿 | 无 | 全局 hitstop 之外的 `SuperPause`（28 帧、双方冻结、表现层变暗关闭） |
| `NotHitBy SCA` | 无 | 状态级无敌窗口（打击/投/飞行道具） |
| Helper/Explod 弹幕 | 仅角色投射物与数据驱动 projectile | 多实例 Helper（7000/7010/3000/3001/3002）、生命周期与快照 |
| 空中目标绑定 | `ThrowLock` 仅地面 Bind | 空中 TargetBind（3305/3306）+ 目标状态切换 |
| 多动画分支 | 每状态单剪辑 | `var(10)`/Anim 分支（3000→3001/3002 等） |
| 同指令分支 | 命令→固定招式 | 隐藏选择器 `var(10)` 与 `Helper(40000),var(3)` |
| 超必杀伤害 | `DynamicDamageRules` 已有 fvar7/8、var21 | 扩展到 HitDef/多段与 `var(6)` 缩放 |
| 能量消耗 | 单次 PowerCost | `poweradd` 进入即扣 + 时间点扣（3050 系列共 3000） |
| AI/输入 Helper 99999 | 无 | 命令识别 Helper 的等价实现或明确不支持 |
| HUD | 3 格能量 | MAX 倒计时、EX 蓄力、超必杀闪光提示 |
| 回归 | D3/D5/D6 冻结 | SuperPause 会影响所有现有帧断言，需要独立开关与场景 |

## 7. 建议的 MVP-E 拆分（不执行）

1. E1：权威 MAX 计时/模式字段 + 750 发动 + 1000 气原子消耗 + HUD。
2. E2：SuperPause 与 NotHitBy SCA 的通用状态窗口，先只接 3000/3010 弹幕。
3. E3：Helper/Explod 多实例与快照，接 3050/3150/3250 的 SDM 表现与多弹。
4. E4：抓取型超必杀（3300/3350）复用 `ThrowTimeline` 思路扩展空中 Bind。
5. E5：EX 模式与 palette 选择，最后接 AI/命令 Helper 的替代方案。
6. 每个阶段都需要独立证据脚本、Vulkan 场景与 D9 全量回归开关。

## 8. 未决问题

- `Helper(40000),var(3)` 与 `var(10)` 的具体来源（Config 样式切换）需进一步读
  `Config.cns` 与选人界面映射；MVP-E 若不做 MOW 样式，可固定 `var(10)=0` 并记录限制。
- `poweradd` 与 `PowerAdd` 的叠加语义需用原版审计引擎做一次动态验证，
  本文件只按数据字面记录（3050 系列共 3000）。
- SuperPause 与现有 UiCapture 逻辑帧的关系需要在 E2 设计时明确（是否暂停逻辑计时）。
