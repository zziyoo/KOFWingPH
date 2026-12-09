# MVP-D-Patch2 原版移动机制取证

本轮移动规则以仓库内固定原版 **B1.5 泰利（98 版）** 为唯一战斗数据来源。
解压后的源码位于 `local-mugen/terry98-source/B1.5泰利（98版）/`（`local-mugen/terry.zip`）。
拳皇 Wing 只作为玩家操作习惯参考，不把 Wing 的数值写入 Terry 配置。

## 1. 原版文件与行号

| 内容 | 文件 | 关键证据 |
| --- | --- | --- |
| 速度常量 | `Constants.cns` `[Velocity]` | `walk.fwd = 3.16796875`；`run.fwd = 6.14453125, 0`；`run.back = -10,-4.2`；`jump.neu = 0,-10`；`jump.fwd = 3.5`；`jump.back = -3.5` |
| 重力 | `Constants.cns` `[Movement]` | `yaccel = .56` |
| 双击指令 | `Terry.cmd` | `FF = F, F`，`time = 10`；`BB = B, B`，`time = 10` |
| 影跳预输入 | `Terry.cmd` | `jump = D, $U`，`time = 12` |
| 跳跃入口 | `Terry.cmd` State -1 Jump | `command = "holdup"` → State 40 |
| 奔跑入口 | `Terry.cmd` State -1 Dash | `command = "FF"`，`statetype != A`，`ctrl` 或 `stateno = [100,101]` |
| 急退入口 | `Terry.cmd` State -1 Back Step | `command = "BB"`，`statetype != A`，`ctrl` 或 `stateno = [100,101]` |
| 投技入口 | `Terry.cmd` State -1 Throw | 只接受 `ctrl` / AI `var(2)`，**不在** `[100,101]` 奔跑表内 |
| 地面 CD | `Terry.cmd` State -1 Blowback Attack Ground | `ctrl || (stateno = [100,101]) || var(2)` |
| AB 回避 | `Terry.cmd` State -1 前方/后方紧急回避 | `ctrl || (stateno = [100,101]) || var(2)` |
| 奔跑 | `common_kof.cns` `[Statedef 100]` | `anim=100`，`velset=0,0`；`AnimElemTime(2) >= 0` 时 `x = run.fwd`；`NoWalk`、`NoAutoTurn`；`command = "holdup"` → State 40；`time >= 14 && command != "holdfwd"` → State 101 |
| 奔跑停止 | `common_kof.cns` `[Statedef 101]` | `anim=101`，`physics=N`，`velset=0,0`，`AnimTime=0` → State 0 |
| 急退 | `common_kof.cns` `[Statedef 105]` | `anim=105`；`AnimElem = 2` 时 `statetypeset A`、`VelSet(-10,-4.2)`；之后每帧 `VelAdd y=.62`、`VelMul x=.9`；`Vel Y > 0 && Pos Y >= 0` → State 106 |
| 急退落地 | `common_kof.cns` `[Statedef 106]` | `anim=106`，`velset=0,0`，播放完回 State 0 |
| 跳跃准备 | `common_kof.cns` `[Statedef 40]` | `anim=40`（AIR 两元素 2+3=5 tick）；`NotHitBy = , AT`；`sysvar(1)` 记录前/后与影跳；`AnimTime=0` 时 `VelSet`；`command != "holdup"` → State 55，否则 State 50 |
| 小跳 | `common_kof.cns` `[Statedef 55]` | `type=A`，`Time=0` 时 `y=-8`，`ChangeAnim 49` |
| 空中 | `common_kof.cns` `[Statedef 50]` | `ChangeAnim 41/42/43`（按 vx），`Vel y > -2` 时尝试 `anim+3`（本 AIR 不存在 44–46） |
| AIR 时长 | `Terry.air` | Action 40：2+3；Action 55 使用 49；Action 100 首元素 3 后循环；Action 101：3；Action 105 首元素 3 后循环；Action 106：3 |

## 2. 原版推导

### 2.1 跳跃类型

State 40 在 `Time = 0` 写入 `sysvar(1)`：

- `holdfwd`：`(1 + (command = "jump" || prevstateno = [100,101])) × facing`
- `holdback`：`(-1 - (command = "jump" || prevstateno = [100,101])) × facing`
- 中立：0

`AnimTime = 0` 时：

```
x = ifelse(sysvar1 = 0, jump.neu.x,
      ifelse(sysvar1 >= 1, jump.fwd.x, jump.back.x))
    * ifelse(sysvar1 = ±2, 1.5, 1)
y = jump.y = -10
```

因此：

| 类型 | 输入 | 垂直初速（原版 Y 向下） | 水平初速 |
| --- | --- | --- | --- |
| 普通跳 | 通过 5 tick 窗口时仍按住 ↑ | -10 | 0 / ±3.5 |
| 小跳 | 窗口内松开 ↑ → State 55 | -8 | 0 / ±3.5 |
| 小影跳 | `jump` 预输入（↓，12 帧内）或 `prevstateno=[100,101]`，且窗口内松开 ↑ | -8 | 0 / ±5.25 |
| 大影跳 | 同上，但窗口内仍按住 ↑ | -10 | 0 / ±5.25 |

**注意**：固定原版的“大影跳”与普通跳垂直初速相同（都是 -10），仅水平速度 ×1.5；
这与部分拳皇作品“影跳更高”的手感不同。本轮忠于固定原版，不使用倍率猜测垂直差异。

### 2.2 奔跑

- 双击前窗口 10 帧；第二下必须是新的按下边沿，单纯长按不构成 `F, F`。
- State 100 首元素 3 tick，之后 `x = 6.14453125`。
- 不自动转身、不步行、不可防御；`time >= 14` 且不再按住前方向 → State 101。
- State 101 固定 3 tick 原地，然后回待机。
- State -1 中标注 `stateno = [100,101]` 的攻击/跳跃/AB/CD 可以在奔跑中直接发动；
  投技只接受 `ctrl`，因此奔跑中不能抓投。

### 2.3 急退

- 双击后窗口 10 帧。
- State 105 首元素 3 tick 贴地；第 2 元素起 `statetype A`、`VelSet(-10,-4.2)`。
- 之后每帧 `vy += .62`、`vx *= .9`，`Pos Y >= 0 && Vel Y > 0` → State 106。
- State 106 固定 3 tick 落地恢复。
- 全程没有 `NotHitBy`，所以不是无敌；贴地阶段按地面资格，离地后按空中资格。
- 原版没有“急退中攻击”或“急退取消”入口。

## 3. NewKOF 映射

| 原版 | NewKOF |
| --- | --- |
| State 100 | `FighterLogicState.Running` + `MovementTicks` |
| State 101 | `FighterLogicState.RunStop`（`StunRemainingFrames = 3`） |
| State 105 | `FighterLogicState.BackDash`（`PositionY > 0` 时 `FighterState.IsAirborne = true`） |
| State 106 | `FighterLogicState.BackDashLanding`（`StunRemainingFrames = 3`） |
| State 40/50/55 | 现有 `PreJump` / `Airborne`，`JumpKind` 扩展 `HyperHop`、`SuperJump` |
| `jump = D,$U` | `MovementInputState.DownPrefix`（12 帧窗口）+ 起跳窗口末帧 ↑ 电平 |
| `prevstateno = [100,101]` 影跳资格 | 从 `Running` 进入 `PreJump` 时置 `JumpHyper = true` |

坐标转换：原版 Y 向下为正，NewKOF Y 向上为正。急退取 `|run.back.y| = 4.2` 为向上初速，
重力 `0.62` 向下；落地条件改为 `Y <= 0 && Vy < 0`。

## 4. 与拳皇 Wing 的差异

- Wing 作为玩家操作参考：66/44、下预输入影跳、奔跑衔接跳跃的输入习惯一致。
- 本轮没有把 Wing 的速度、重力、跳跃高度写入 Terry 配置；所有数值均来自固定原版
  `Constants.cns` / `common_kof.cns`。
- 固定原版的大影跳与普通跳等高（仅水平 ×1.5）。如果后续要以 Wing 手感为准，
  应通过新增独立配置字段实现，不得直接改写本轮的固定原版合同。

## 5. 历史配置兼容

`movement.advancedMovement` 是**可选对象**：

- 缺失 = 不启用 Running/BackDash/影跳，保持 Patch1 的步行 + 小跳/大跳行为；
  Stage13C–33 的历史配置、冻结回放与黄金记录不受影响。
- 仅 `data/characters/terry98-mvp-d-default` 与 `terry98-mvp-d-mode2` 显式启用。
- 快照格式新增 `MovementInput`、`MovementTicks`、`JumpHyper`；
  `BattleState.CurrentStateVersion` 与 `BattleCoreInfo.CoreVersion` 从 20 升到 21。
  旧配置运行时不产生非默认值，旧快照语义不变。
