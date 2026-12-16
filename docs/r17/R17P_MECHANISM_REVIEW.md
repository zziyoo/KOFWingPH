# R17-P 公共机制与输入回归

**范围：候选，不是发版结论。** 对照 GitHub `main` 的 `f52489922907ed675cab017601d733910fff84ab`。在独立 Linux 云端工作区用 .NET SDK 8.0.428 / Debug 执行纯 C# 测试；没有使用玩家机器、正式运行包或玩家设置。本页不替代 Godot 对局、性能或导出验收。

## 确认并修复：一次受身按键被再次解释

[机制合同](MECHANISM_DESIGN.md)要求空中、地面受身消费触发输入。[BattleSimulation.Step](../../core/BattleCore/Simulation/BattleSimulation.cs) 原来在切入 `AirTech` / `Tech` 时仅清空识别结果。`RecognitionState` 还保留着物理按键边沿；等待组合键的 `FindChordEdge`、`FindPressIndex` 和滚动组合的 `TryMatchRollingChord` 可以在之后的 tick 再次使用这些边沿。关闭已识别动作的缓存并不会关闭组合识别，因此不能靠设置 0 解决。

- 合成 v2 例：受身持续 2 tick，AB 等待 2 tick，ABC 滚动窗口 4 tick。F0 按 AB 成功受身，随后松开，无新输入也会在恢复控制时出闪避；另一条路径 F3 只按 C，却触发了 ABC。这里的 ABC 是测试用组合动作，不代表已在正式特瑞身上复现爆气。
- 修复只在**确实进入受身阶段**时调用 [`WithTechInputConsumed`](../../core/BattleCore/Commands/RecognitionState.cs)。沿用原本清空识别结果的逻辑，并把与对应受身按钮相交的 v2 历史边沿标为已消费、已用于动作、不可再拼组合。保留按住态、方向/蓄力历史和其他边沿；没有清空整个识别器，没有修改全局优先级、动作窗口、角色平衡或快照格式。v1 边沿不增加标记。
- 红绿验证：在未改核心上先增加 10 例，其中 7 例复现重复消费，3 例独立新输入对照通过。改后这 10 例均通过；再补 4 例自定义 CD、朝向、冻结及首次可操作 tick，以及 7 例反射、冻结和恢复快照。见 [受身测试](../../tests/BattleCore.Tests/R17RecoveryTests.cs) 与 [道具测试](../../tests/BattleCore.Tests/R17ProjectileInteractionTests.cs)。

## 规则与界限

| 项目 | 核对结果 |
|---|---|
| 统一指令、换边 | [设置](../../scripts/Game/GameSettings.cs)由 [BattleScene](../../scripts/BattleScene.cs)传给 [FightRoster](../../core/BattleCore/Combat/FightRoster.cs)。v2 普通指令默认保留识别后 11 个逻辑帧，1–12 可调，0 只允许当帧、不禁方向/蓄力/组合识别；角色专有预留不因正值被延长。自有动作自然收招另用 [单槽](../../core/BattleCore/State/RecoveryBufferedInput.cs)，最后一个完成且可入槽的动作生效，黑名单只排除预输入。66 要持续按住同一朝向的前，44、AB/CD 可松手。方向按采样帧朝向解释；已识别的指令不会因随后换边重译。 |
| 空中、地面受身 | [ScriptedLaunchLanding](../../core/BattleCore/Simulation/ScriptedLaunchLanding.cs) 使用同一逐帧输入与按住态，**不是把受击恢复当成自有动作的收招槽**。空中要求初次飞行授权、高度、时间、可选下降及新边沿。HitStop / SuperPause 期间采样按键但不推进受身，按住不重造边沿，未擅加独立空中受身缓存。地面使用招式自己的 `inputBufferFrames`，Shake / Fall 中计数，不追溯套用玩家普通指令 11 帧或关闭开关；已有计数未归零时新按不刷新。要改成可刷新、与 0 联动或额外冻结预存，需先确认规则。 |
| 受身保护 | 地面 `protectionFrames=null` 沿用整段及退出 tick 保护，显式 0 可受打击；`postRecoveryProtectionFrames` 从恢复后下一非冻结世界 tick 起算，涵盖打击、道具及普通投。空中保护独立配置，结束后受击可打断。未将合成数值设为正式规则。 |
| 反射、普通攻击消波 | 反射招经普通识别和动作资格检查，再由 [StepProjectiles](../../core/BattleCore/Simulation/BattleSimulation.cs) 检查真实响应窗口及 `reflectable`。反射改变归属、翻转水平速度，保留原定义、纵速和已锁存伤害。未锁存的动态载荷按原定义席位求值。现有 [interaction](../../core/BattleCore/Combat/ProjectileInteractionProfile.cs) 没有独立反射伤害倍率字段；保留源载荷，未假设倍率或给正式角色启用。普通攻击仅在自身有效攻击框和道具明确允许时消波，不额外视作命中。 |
| 相杀、耐久和优先级 | 双方都允许相杀才参与。新策略检查生效框；高优先级不扣，低者减一，同级各减一，归零移除。消波次数不等于角色命中次数。未指定策略沿用旧路径，不给道具猜等级。 |
| SuperPause、MAX | SuperPause 按发起席可动时间决定各席是否冻结，已有道具按 `freezeDuringSuperPause` 选择冻结，缺省仍走旧时钟。MAX 的 v2 默认 9 tick 走全局冻结分支，既有实体不动、角色输入仍采样。双席测试使用真实 `FrameInput` 触发反射动作：模拟 SuperPause 15 tick 或 MAX 9 tick，正窗口保留有效响应，0 不保留但解冻当帧可新按；重建模拟器和快照后，角色、道具及事件相等。 |

四名隐藏预览角色没有在本轮开启新策略。受身许可、冻结时如何额外缓存、反射倍率、等级和最终保护时长仍待确认。没有把合成角色或镜像场景当成正式特瑞两模式验证。

## 本次测试记录

| 运行 | xUnit 报告通过 / 总数 | 失败 / 跳过 |
|---|---:|---:|
| 基线未过滤全量 | 2110 / 2751 | 641 / 0 |
| 修后 R17（含本轮 21 例） | 69 / 69 | 0 / 0 |
| 修后输入、冻结、快照、道具等定向集（含 R17） | 444 / 444 | 0 / 0 |
| 修后未过滤全量 | 2131 / 2772 | 641 / 0 |

**全量未通过。** 对比基线与修后 TRX 的测试名、结果、报错缺失路径（保留重复次数），原有记录没有变化，仅新增 21 条通过。641 条均因 Git 忽略的特瑞生成数据缺失，其中 600 条路径异常，41 条是已有的缺配置断言。缺失分布：

- `data/characters/`：`terry98-mvp-d-default/default.fighter.json` 311，`terry98-mvp-d-mode2/mode2.fighter.json` 270，二者的 `binding.json` 各 1；`terry98-stage32-default/default.fighter.json` 8。
- `data/imported-characters/`：`terry98-stage32-tackle-r1` 的 default / mode2 分别 21 / 2，`terry98-stage33-wave-r1` 的 default / mode2 分别 1 / 11，`terry98-mvp-d-throws-r1/default.fighter.json` 15。
- 另有至少 **30 条**历史测试会在缺文件时提前返回或跳过循环，仍被 xUnit 记为通过：MaxSuper 12、TerryAirImport 8、RecoveryInputBuffer 3、MaxMode 2、SuperPause 2、GeyserProjectile 2、JsonForwardLightPunchProbe 1。定向集含其中 9 条，R17 的 69 条不含这些条件返回。未删除或修改历史断言。不能拿本次发现的用例数替代原 R17 的 3614 项；补齐同源生成配置及绑定后须重新跑完整套件。

复查（仓库根目录）：

```sh
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Debug --filter 'FullyQualifiedName~NewKOF.BattleCore.Tests.R17'
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Debug --logger 'trx;LogFileName=all.trx' --results-directory build/r17p-core
```

核验失败集合：按测试全名、制表符、首条错误消息中 `/data/` 之后的相对路径（去引号及句号）拼行，字典序排序，保留重复项及末尾 LF，UTF-8 SHA-256。两次均为 `ae4c0bd3a15211e99834ebc389ca9e44b0a1f35267824ae8561adfdfba840e43`。
