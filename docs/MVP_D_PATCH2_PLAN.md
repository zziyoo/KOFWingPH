# MVP-D-Patch2 实施计划

## 范围

在 Patch1 的输入、菜单、倒地动画成果之上，补齐共享移动内核：

1. 奔跑（66）。
2. 急退（44）。
3. 普通跳 / 小跳 / 小影跳 / 大影跳。
4. 练习假人的移动选项与训练数据/出招表条目。
5. 实机 Vulkan 验收、历史冻结回放回归与 Windows 导出。

不开启 MVP-E，不恢复阶段 34，不实现 MAX、超必杀、新角色/必杀、新地图、
大规模 UI 重构或回滚联机。

## 基线

- 起点：`f768ac8`（`origin/main` 一致）。
- 开发检查点分支：`checkpoint/mvp-d-patch2-f768ac8`。
- 备份 bundle：`build/NewKOF-mvp-d-patch2-checkpoint.bundle`。

## 架构决策

| 决策 | 说明 |
| --- | --- |
| 复用现有状态机 | 不建立第二套运动引擎；Running/RunStop/BackDash/BackDashLanding 进入 `FighterLogicState`，仍由 `FighterStateMachine.Tick` + `BattleSimulation.Step` 推进。 |
| 数据驱动且可选 | `MovementDefinition.AdvancedMovement`（JSON `movement.advancedMovement`）缺失时完全不启用新状态，历史配置逐位保持。 |
| 双击与预输入权威化 | `MovementInputState` 随快照携带最近前/后/下按下边沿与电平；双击窗口 10、下预输入窗口 12。 |
| 跳跃类型显式化 | `JumpKind` 扩展 `HyperHop`/`SuperJump`；`JumpHyper` 只在 PreJump 携带，起跳窗口末帧按 ↑ 电平最终分类。 |
| 急退分阶段物理 | `PositionY > 0` 才计为空中；贴地 3 帧仍按地面受击/投技资格，离地后按空中资格。 |
| 版本升级 | `CurrentStateVersion` / `CoreVersion` 20 → 21；新增字段有默认值，旧配置不会产生非默认快照。 |
| 奔跑取消 | 只允许原版 `stateno = [100,101]` 的路径：普通技/必杀/AB/CD/跳跃；投技与防御不在该表内。 |
| UI 单向投影 | 表现层只根据权威状态/`JumpKind` 选 AIR 动作；不写回、不修改位置。 |

## 实施步骤

1. P0 基线：检查 HEAD/远端、建立检查点与 bundle。
2. P1 审查：读取 `FighterStateMachine`、`FighterState`、`BattleSimulation`、`DirectionResolver`、`InputBuffer`、`SpriteBinding`、`FighterVisual`。
3. P2 取证：解压 `local-mugen/terry.zip`，提取 CMD/CNS/AIR/常量并记录行号。
4. P3 奔跑：数据字段、权威状态、输入边沿、位移/停止、取消表、动画与训练入口。
5. P4 急退：贴地/离地物理、受击资格、落地恢复、版边钳制。
6. P5 跳跃：`JumpKind` 四类、下预输入/奔跑衔接、四种动画、保留 D0 持续跳跃。
7. P6 交互：受击/击飞/倒地归一化、投技资格、能量与防御取消不受影响。
8. P7 玩家可见：出招表、训练数据、假人选项、AI 兼容。
9. P8 验收：真实 Vulkan 输入矩阵 + 原版轨迹对照。
10. P9 回归：C# 全量、Python、13C、Stage14–26、Stage29/31/32/33、D0、MVP-D、Patch1。
11. P10 导出：新目录、文档、提交、bundle、推送。

## 验收门槛

- 所有新增移动状态必须由真实按键事件从正式入口进入，不接受测试接口直接改状态。
- 四种跳跃必须同时核对 JumpKind、初速、轨迹、AIR 动作与落地恢复。
- 旧配置必须保持可选关闭；不得静默修改历史黄金、输入或断言。
- 未完成项必须在验收文档中明确标记，不得以动画出现或位移发生替代完整实现。
