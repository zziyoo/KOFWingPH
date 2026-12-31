# R17 通用机制接口及待确认规则

本页记录可运行的公共接口和仍待确认的正式角色规则。示例数值只用于合成测试。四名新角色及特瑞的正式配置均未启用本轮新增受身、反射或耐久参数。

## 已有实现与本轮补充

| 机制 | 基线行为 | R17 接口 |
|---|---|---|
| 地面受身 | `launchReaction.groundTech` 允许初次击飞落地前缓冲 AB，按固定运动恢复；整个 Tech 阶段及退出 tick 保护 | 增加 `buttons`、`requireAllButtonEdges`、`protectionFrames` 和 `postRecoveryProtectionFrames` |
| 空中受身 | 未实现 | `launchReaction.airTech` 明确允许该次受击恢复，配置输入、最早时机、高度、下降条件、运动及保护 |
| Helper 反制 | `MoveReversal` 标记 `Reversed` 并冻结 Helper，自身所有权和速度不变 | 保留 `LegacyReversal`；独立 `projectileResponse` 可选 `Reflect`、`Destroy` |
| 普通攻击消波 | 未实现 | 道具 `interaction.destructibleByStrikes` 明确许可，使用仍在当前动作中的真实生效攻击框 |
| 道具相杀 | 普通 Projectile 碰撞后双方消失；timeline 要 `projectileClash` | `interaction` 配置是否相杀、耐久及优先级，逐实体保存已消耗次数 |
| 不可反射／不可抵消 | timeline 只有相杀开关 | `reflectable`、`destructibleByStrikes`、`clashesWithProjectiles` 相互独立 |
| SuperPause | 角色冻结，既有道具时钟继续 | `freezeDuringSuperPause` 可明确冻结道具时钟和接触。缺省 false 延续原合同 |
| MAX 爆气停顿 | 已有整段世界冻结、输入采样和保护 | 复用原实现。新增计数器随整段停顿保持 |

`MoveReversal` 的非 Legacy 响应窗口只针对飞行道具，不会自动变成近战反击。普通攻击消波不提供角色无敌，也不建立角色命中确认、回气或取消确认。命中/防御/资源/KO 仍由现有结算执行。

## 兼容默认值

- 省略 `airTech` 表示该次受击不能空中受身。它挂在允许恢复的受击合同上，不能强制解除不允许恢复的投技、硬直或所有击飞。
- `groundTech.buttons` 缺省 AB，`requireAllButtonEdges` 缺省 true，保留原来的同时新按下合同。可选 false 允许先按住一个逻辑按钮，再按另一个完成组合。
- `groundTech.protectionFrames` 缺省 null，保留旧版整段及退出 tick 保护。显式整数是 Tech 阶段保护 tick 数，0 关闭该阶段的打击/道具保护。Tech 仍处于不可操作的 Wakeup，普通投技目标状态合同继续适用。
- `postRecoveryProtectionFrames` 缺省 0。设正值时从恢复控制后的下一 tick 开始保护对应数量的非冻结世界 tick，覆盖打击、道具和普通投技。计数期间可按现有规则行动。角色实际处于 HitStop、SuperPause 冻结或 MAX 世界冻结时不消耗该计数。
- 省略 `projectiles[].interaction` 逐项保留旧道具的相杀与 Helper 合同。对象内部 `reflectable=false`、`destructibleByStrikes=false`、`clashesWithProjectiles=true`、`clashHits=1`、`priority=0`、`freezeDuringSuperPause=false`。
- 空中受身的条件、持续时间、保护、初速度和重力均须明确填写。`descendingOnly` 缺省 false。受身输入需要该逻辑组合处于按住状态且至少一个按钮有新边沿；HitStop 中的按钮不会在解除时凭保持电平重新触发。当前没有独立的空中受身输入缓冲窗口。

## 已实现的结算语义

空中受身只允许在初次 Shake/Lift/Rise/Fall 飞行阶段发动，不在落地冲击、落地反弹、躺地、起身或投技捕获阶段发动。逻辑帧从非冻结恢复开始计数。发动时清除该次倒地计划并消费触发指令，按选定世界水平方向设置水平速度，按配置设置向上速度和重力。恢复动画锁定结束后回到普通 Airborne，提前落地则站起。失去保护后再受击会打断受身。它不重置既有的空中攻击次数合同。

地面受身也消费自己的触发输入，避免短受身配置结束后补发旧普通技。旧版本较长 Tech 的时长和运动没有改变。

反射保留 ProjectileId、来源 MoveId、TypeId、寿命、实体年龄和未消耗耐久。缺省反转水平速度并翻转实体朝向，也可显式指定沿反波者当时的朝向。垂直速度保持。命中归属转移到反射者，原始定义所属席位单独保存，因此异角色反射不会去反射者角色表中错误查找原招式。贴图、调试框、AI 威胁检测和训练假人使用原定义，伤害及连段归属使用当前所有者。动态伤害若尚未锁存，会在反射时使用原所属角色对当前有效段求值并保存。缺省保留原载荷，可按响应窗口选配命中倍率或固定伤害。独立反射框、抵消框、同招多次发射及回滚规则见[反射与抵消配置和验收](PROJECTILE_REFLECT_CLASH.md)。

响应窗口先处理道具，再处理道具相杀及道具对角色的接触。一个实体每个 tick 最多反射一次，避免双方窗口同帧来回反射。实体 HitStop、明确的 SuperPause 冻结、演员自身 HitStop/SuperPause、投技捕获和终局均不产生新的反射或消波。普通攻击必须仍处于有效动作，不能用受击打断后的旧框消波。

相杀参数的当前接口语义为高优先级实体保持本次耐久，低优先级实体减 1；同级双方各减 1，归零移除。一次对撞只对应一对实体，多段道具可依次抵消多个敌方实体。timeline 缺省仅在真实有效 HitSpan 中参与相杀。显式写入 `clashSpans` 或 `reflectionSpans` 后，各自按实体年龄独立生效，空档不补框。耐久是抵消次数，尚不表示同一实体可以多次命中角色；原有 HasContact 规则保留。

## 正式角色规则待确认

| 需要确认的设计 | 可选择的规则及现状 |
|---|---|
| 空中受身许可 | 哪些普通/必杀/超杀命中允许恢复，是否要求硬直结束或只允许下降。当前按来源明确许可，正式角色均未启用 |
| 受身输入 | 单键、AB 或其它组合，地面是否要求两键同帧，是否在 HitStop 内额外缓冲。现有接口已支持组合选择，独立空中缓冲尚未实现 |
| 受身保护 | 动画内保护帧数、恢复控制后保护帧数，保护期间是否允许立刻攻击。测试数值不作为正式默认 |
| 反射运动和伤害 | 支持原速水平反向、沿反波者朝向、保留原载荷、倍率或固定伤害。具体角色数值仍待确认。全向返回和斜向瞄准未实现 |
| 抵消优先级 | 当前接口提供优先级与耐久，最终哪些道具不可消、普通攻击能消哪类波、多段消耗规则及具体等级尚未设定 |
| 受身演出 | `launch_AirTech` 与既有 `launch_Tech` 可绑定自己的动画。不得以其它角色资源补缺 |

## 权威状态和编辑器

R17 当时将 BattleState 版本提升到 28。当时新增的权威数据包括道具定义所属席位、已消耗耐久、反射次数、空中受身阶段及计时、恢复控制后的保护计数。旧版本快照拒绝携带这些新增状态；省略新配置时旧模拟行为保留。当前通用反射扩展使用 v30 可选字段。快照仍是不可变 BattleState，回滚使用同一输入和配置，无系统时间、渲染尺寸或 Godot 逻辑参与。

`FighterDataLoader` 负责严格加载，`FighterAuthoring.Load` 返回编辑器诊断，`FighterAuthoringView` 暴露受身、反射、道具阶段与策略。完整合成配置位于 [`../examples/R17EditorExample.fighter.json`](../examples/R17EditorExample.fighter.json)，由 `tools/R17/audit_contracts.py` 重建。其所有数值均为接口测试示例。
