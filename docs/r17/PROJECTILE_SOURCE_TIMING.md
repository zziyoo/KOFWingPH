# 通用导入器的飞行道具发射时钟与寿命

基线 `f6e29989` 的[五包静态盘点](PROJECTILE_ACTUAL_INVENTORY.md)中，59 处 Projectile 有 44 处触发条件未支持，33 处寿命与动画不一致。类别有重叠。本轮只用仓库已有节选、收据和手写夹具，未重新读取这五份原包，保留原统计。

## 可转换的条件

[通用编译器](../../tools/MugenImporter/mugen_importer/combat.py)沿用[逐招审核](PROJECTILE_IMPORT.md)的源摘要和 `state`、`projId`、`projAnim` 选择。新时钟只用于选中的 Projectile 和同拍的有限提示。未选中的普通波保留旧路径。无需新增策略、角色或绑定字段。

1. [时钟解析](../../tools/MugenImporter/mugen_importer/projectile_timing.py)使用[源表达式树](../../tools/MugenImporter/mugen_importer/expressions.py)。发射者是有限、无循环的地面攻击状态，动画每个元素时长为正，合计最多 3,600 拍，结束时单次回中立。发射前后各保留至少一拍。
2. 接受 `Time = N`、`AnimElem = E`、`AnimElem = E, K`、`AnimElem = E, = K` 和 `AnimElemTime(E) = K`。只接受无符号十进制整数字面量。状态时间从 0 开始，动画元素从 1 开始，省略的 K 为 0。K 必须落在元素内部。发射拍为前 E−1 个元素的时长之和加 K，计算使用发射者 AIR。
3. 同号条件和 `triggerall` 取与，不同编号组取或，从 1 连续编号。保留重复键，允许括号、`&&` 和 `||`。每个叶子必须指向同一拍，包括短路分支。这样即使两组同时满足，控制器也只发射一次。不同拍、多次循环、区间、变量、场上波数、受击状态、赋值和未知表达式均拒绝。最多 128 条触发记录，`persistent` 仅允许 0 或 1，`ignorehitpause` 仅允许 0 或缺省。
4. 多次发射要有独立的源控制器、不同的波编号和分别审核的时钟。每个槽的 `spawnAtActiveFrame` 为发射拍减去招式首个活动拍。审核模式每招最多 31 个槽，对应 [Core](../../core/BattleCore/Simulation/BattleSimulation.cs) 的非负整数 `ProjectileSpawnMask`。尝试生成后消耗该位，停顿期间不重试，动作结束后复位。没有为同一控制器推导循环或补发。
5. 同状态的 PlaySnd 或 Explod 若需要新增表达式支持，必须独立算出同一个已审核发射拍。控制器可排在来波前面。原字段限制保留，输出只涉及绑定。未放宽 HitDef、Helper、ReversalDef 或状态跳转的条件。

例如[手写夹具](../../tests/fixtures/generic-import/interactions/)的发射者前三个元素持续 5、1、11 拍。第 3 个元素内偏移 1 与 `Time = 7` 可以写在一个控制器中。另一控制器在该元素内偏移 4 发射，得到两个发射拍 7 和 10。两组条件写入同一控制器会被拒绝。

## 实体年龄和诊断

原先要求寿命与 AIR 等长。现在选中的来波也可以用明确的 `projremovetime` 在动画结束前到期。缩短时要求 2 至 1,200 的十进制整数字面量，完整实体 AIR 必须有限、各段为正、无循环且总长最多 3,600 拍。完整动画仍须经过字段、负载和碰撞框校验，超出寿命的部分也不能藏有不支持的变换。拒绝延长、末帧无限、推导寿命及动态寿命。

出生拍沿用年龄 1 的几何，因此两拍必须相同。仅输出年龄 1 至寿命减 1 内有效的攻击段和独立抵消框，保留空档及换框，移动时长同步缩短，绑定仍指向完整动画。反射倍率、抵消等级与命中支付沿用[交互规则](PROJECTILE_REFLECT_CLASH.md)。源优先级、多次接触、保留实体、目标改状态等未支持字段仍阻止审核通过。

- 私有导入报告的 `projectileInteractions.linked` 为选中的波新增 `spawnTick`、`airFrames`、`lifetimeFrames`。原始报告可能含路径和脚本，只保存在授权环境。审核失败时不发布半成品。
- [脱敏审计](PROJECTILE_AUDIT.md)把发射条件分为 `exactOwnerTick`、`unresolvedOwnerClock` 和 `unsupportedTrigger`。第二项表示语法可识别但缺少唯一的发射者动画。静态时钟通过仍需检查状态、控制器字段、依赖和策略。`finiteLifetimePrefix` 标记可能缩短的有限动画，和原有 `lifetimeMismatch` 可重叠。
- 对已解析的表达式树，`triggerVariable`、`triggerProjectileCount` 和 `triggerHitContext` 分别标记变量、场上波数和受击上下文。每类每控制器最多计一次。只统计依赖，不替代实际读取。严格校验导入报告或审计分类的下游工具需要容纳新增可选字段。

## 证据与验证

[四份历史记录](contracts/)有 57 处声明，旧式单项等式覆盖 15 处，新增 5 处带元素内偏移的等式，共 20 处符合语法。按状态、波编号和动画编号，唯一匹配[历史发射收据](../r19-root-command-projectile/shot.json)的声明可用记录中的 AIR 前缀独立求出相同发射拍。偏移限制和同拍提示参考[既有专项](../../tools/R19E/literal_dispatch/command_shot_source.py)。未取得配套完整 AIR，不能据此批准整招或从五包的 44 处中直接扣减。

其余 37 处按上述三个依赖分类的组合计数。有 16 处同时读取变量和波数，12 处只命中变量类，5 处只命中波数类，3 处同时读取受击上下文和波数，1 处均未命中。这些声明仍不满足单拍证明。

在仓库根目录可运行下列命令。Godot 使用已完成 .NET 构建和导入的项目目录。

```bash
PYTHONPATH=tools/MugenImporter:tools/MugenImporter/tests:tools/R19E python3 -B -m unittest \
  test_source_ir test_expressions test_air test_def_state_precedence test_air_equivalent_first_definition \
  test_batch_import_audit test_projectile_interactions test_projectile_audit test_projectile_timing \
  test_combat test_command_shot_source
dotnet test tests/BattleCore.Tests -c Release --filter FullyQualifiedName~ProjectileImportContractTests
dotnet run -c Release --project tests/MechanicsRollback
python3 -B tests/ProjectileInteractions/import_duel.py --binary "$GODOT" --project "$BUILT_GAME"
```

云端 Linux x64 实测。初次用旧编译器运行，新增双波在两个席位的 Core 测试和 Godot 前置导入均被拒绝。实现后结果如下。

| 范围 | 结果 |
|---|---|
| [时钟测试](../../tools/MugenImporter/tests/test_projectile_timing.py)与相关 Python 模块 | 112 项，107 通过，5 项因缺原包跳过。覆盖缺失发射者动画、冲突条件、字段拒绝、寿命 2 和 1,200、31 和 32 槽及 ZIP 解析 |
| 默认与既有审核夹具 | 对比基线，默认输出全部逐字节相同。已有审核版的角色和绑定逐字节相同，报告只增加三个时钟字段 |
| [CLI 至 Core](../../tests/BattleCore.Tests/ProjectileImportContractTests.cs) | 相关 143 项通过。两席互换，无停顿、两拍超级暂停、两拍发射者个人停顿各测一次。首波出生后注入暂停，超级暂停冻结发射者和已发波，个人停顿只延后第二次发射。两波均在实体年龄 12 移除，每招只支付一次 |
| 快照与回滚 | 两种快照写法在首波飞行和两枚波各自最后一拍恢复，共 36 段重演。逐帧对照状态字节、事件、锚点和接触。MechanicsRollback 16 场景通过，768 确认帧、232 重演帧 |
| [Godot 4.7.2 .NET 无头入口](../../tests/ProjectileInteractions/import_duel.py) | 38 次 CLI 导入、19 场 Boot 至研究对战。新增两场合成 ZIP 双波在 F19 起招，提交后状态 27 和 30 各出现一枚，状态 39 和 42 各移除一枚，逐拍核对方向、归属、位置和剩余寿命 |
| Godot 反射后到期边界 | 另四场合成 ZIP 互换两席，F41 均改主。寿命 36 时在年龄 35 的 F59 返击 60，反射者加气 30，受击方加气 12。寿命 35 时同一拍已到期，无命中、扣血或接触支付。发招者均仅在 F19 获得一次发招加气 20 |
| 全量 Core | 7,108 项中 6,982 通过、100 失败、26 跳过。对照父版同代码的 7,106 项 TRX，新增两项通过，旧结果、失败名和缺失的 8 个[历史夹具路径](PROJECTILE_REFLECT_CLASH.md#全量-core-的已知缺口)完全一致 |
| [历史回放](PROJECTILE_REFLECT_CLASH.md#历史回放) | N 1,466 帧、N2 7,202 帧、K 9 人 162 局 316,087 帧。两路视觉时钟的 N、N2 轨迹及 N2 姿势、检查点和 K 二进制与基线逐字节一致 |

本次对战均使用合成源。未重跑五个原包或原引擎，未测真实媒体、GPU、实体设备、导出包和联网。未改 Core、回滚格式、正式角色或名单。
