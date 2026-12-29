# 发射控制器如何读取场上的波

基于 `2e4228270674ad105177d204dcff256952807a71`，仅扩展[通用导入器](PROJECTILE_IMPORT.md)已审核的根角色 Projectile。默认导入、旧入招条件、正式角色名单、快照和联网格式保持原样。

## 五包复审与历史证据

下表来自能取得授权原包的独立云工作区对基线的复审。本轮没有重新传输原包或执行原引擎。五包均为部分可读，各类有重叠。

| 基线分类 | 合计 |
|---|---:|
| Projectile 声明 | 59 |
| `exactOwnerTick` 发射者单拍时钟 | 13 |
| `unsupportedTrigger` 未通过时钟校验 | 46 |
| `triggerVariable` 变量 | 30 |
| `triggerProjectileCount` 场上波数 | 26 |
| `triggerHitContext` 受击上下文 | 3 |
| `finiteLifetimePrefix` 有限时长候选 | 3 |
| 寿命不一致 | 33 |

[上一份盘点](PROJECTILE_ACTUAL_INVENTORY.md)的 44 项使用较宽的纯语法标准。46 项使用[发射者时钟校验](PROJECTILE_SOURCE_TIMING.md)，两者不能直接作覆盖率差值。其他计数保持原值，包括 59 处含未支持字段、38 处原生优先级、29 处多接触、27 处 AIR 条件、19 处目标转移、13 处 Helper 路径、17 处等值固定边界和 5 处独立成对 Clsn2 待审核。

[历史回归](../../tools/MugenImporter/tests/test_projectile_count_history.py)另核对两类已提交材料。

- 四份[控制器节选](contracts/)共 57 处 Projectile，24 处读取数量。3 处符合重复条件的语法，另外 21 处涉及变量、动态受击或其他编号及时钟。没有完整的配套 AIR 和其他字段证明，不能据此批准这 3 处或从五包的 46 项中扣减。
- 12 个历史场景共 1,284 帧。两个根角色记录的 NumProj 与同帧命令前按所有者统计的实体数逐帧一致。前后各错移一拍各有 36 帧不一致。272 次 Helper 自读均为零，其中 260 次可对应父级，24 次对应父级仍有波。该证据仅涉及这些场景的命令前观察，无法证明所有引擎在控制器内部、碰撞或改主时的求值顺序。

[源对象程序](../../core/BattleCore/Combat/SourceControllerProgram.cs)已有 Helper 和 Explod 的计数域。[对象计划](../../core/BattleCore/Combat/SourceObjectPlan.cs)在部分隔离域明确排除普通 Projectile。这里没有用这些对象代替场上波，也没有给未解析的关系读取填零。

## 可选的源条件

核对源摘要、框和交互后，在需要数量审核的 `projectileInteractions.projectiles[]` 项增加 `"countSource": "ownerAtFrameStart"`，确认采用下述 NewKOF 顺序。数量和时钟必须来自源控制器。例子均基于[手写夹具](../../tests/fixtures/generic-import/interactions/)。

| 合成源条件 | `spawnWhenEmpty` | 行为 |
|---|---|---|
| `Time = 7 && !NumProj` | `Owner` | 仅在第 7 拍检查本席全部在场波 |
| `Time = 7 && NumProjID(9) = 0`，本控制器的 projid 为 9 | `SameId` | 仅在第 7 拍检查本席同源编号 |
| `triggerall = NumProjID(9) = 0` 且 `trigger1 = AnimElem = 3, >= 1` | `SameIdUntilExit` | 第 3 个元素须为最后一个。从该元素偏移 1 开始，每个可推进的动作拍重新检查同编号，直到退出 |

[条件解析](../../tools/MugenImporter/mugen_importer/projectile_timing.py)仅接受一个等零或逻辑非数量条件与时钟的合取。保留重复键和编号，拒绝任选分支、跨编号、非零比较、动态编号、重定向、变量、受击读取和赋值。精确时钟仍要求每个时钟叶子指向同一拍。重复条件只允许一个末元素内的非负下界，默认持续或 `persistent=1`，不允许停顿期间执行。发射者仍须正启动、正恢复、有限无循环 AIR 和单一末尾中立出口。未扩展同一状态多控制器共用一个编号、条件音效或 ReversalDef。

## 判定顺序

1. [入招时](../../core/BattleCore/Combat/FighterStateMachine.cs)的旧 `RequiresNoActiveProjectiles` 继续管理命令和取消。发射控制器条件独立，允许先开始招式并支付一次发招资源。
2. [Core 的 StepProjectiles](../../core/BattleCore/Simulation/BattleSimulation.cs)按帧初已提交实体的 `OwnerFighterId` 查询，再加本拍按源顺序已成功生成的前序根控制器实体。旧实体过期、接触移除、抵消、销毁和反射的结果从下一拍改变计数。命中后待移除的实体仍占位。`MaxAlive` 继续在真正生成前按存活实体、当前归属和类型检查容量。
3. 一次性条件不成立仍登记发射槽，未分配新实体 ID，不补发。持续条件只在角色动作时间真正推进时重查，覆盖恢复段。个人停顿期间波可先消失，角色解冻再判定。超级暂停遵守角色与实体冻结配置。退出、打断或重开动作后沿用原复位机制。没有新增运行时计数缓存。
4. 改主仅沿用已明确配置的反射。计数使用当前席位，源编号通过实体原始定义取得，忽略运行时实例号和带角色前缀的类型名。启用数量审核的角色为全部普通 Projectile 保留正整数 `sourceProjectileId`，包括未单独审核交互的其他波。外来或旧波缺少源编号时，同编号缺席无法证实，本拍保守阻止生成。未推断 Helper、替换返波或原作的隐式转移规则。

**集成边界**。角色 JSON v2 新增两个可选字段 `sourceProjectileId` 和 `spawnWhenEmpty`，由[加载器](../../core/BattleCore/Data/FighterDataLoader.cs)验证并在[作者视图](../../core/BattleCore/Authoring/FighterAuthoringView.cs)显示。旧严格加载器无法读取含新字段的角色，导入器与 Core 需一起更新。静态帧表仍给出首次可能发射拍，实际补发取决于场上情况。重演双方须使用相同角色定义。脱敏审计保留动态条件的 `unsupportedTrigger` 分类，另报重叠的 `countGateNeedsReview`，最终仍需整份策略和源校验。

## 验证和复现

在仓库根目录运行。Godot 变量指向 .NET 可执行文件和已构建、已导入的同版游戏目录。

```bash
PYTHONPATH=tools/MugenImporter:tools/MugenImporter/tests:tools/R19E python3 -B -m unittest \
  test_source_ir test_expressions test_air test_def_state_precedence test_air_equivalent_first_definition \
  test_batch_import_audit test_projectile_interactions test_projectile_audit test_projectile_timing \
  test_projectile_counts test_projectile_count_history test_combat test_command_shot_source
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~ProjectileImportContractTests|FullyQualifiedName~ProjectileCountTests'
dotnet test tests/BattleCore.Tests -c Release --logger 'trx;LogFileName=count.trx'
dotnet run -c Release --project tests/MechanicsRollback
python3 -B tests/ProjectileInteractions/import_duel.py --binary "$GODOT" --project "$BUILT_GAME"
```

云端 Linux x64，.NET SDK 8.0.428，Godot 4.7.2 .NET。旧 CLI 拒绝新审核项，两席的 Core 新用例和 Godot 前置导入均在导入阶段失败。实现后结果如下。

- [解析与拒绝测试](../../tools/MugenImporter/tests/test_projectile_counts.py)及相关 Python 测试共 119 项，114 通过，5 项因缺原包跳过。实际合成 ZIP 经过 CLI，变量、受击、重定向和任选分支均返回 1，只产生缺口报告。普通和已有审核两套夹具的所有输出与基线逐字节相同。
- [数量测试](../../tests/BattleCore.Tests/ProjectileCountTests.cs)与[导入测试](../../tests/BattleCore.Tests/ProjectileImportContractTests.cs)共 20 项通过，相关 Core 155 项通过。同拍先生成别的编号会挡住 NumProj 等零条件，同编号查询仍可通过。实测反射、销毁、抵消及接触后移除。旧实体在发射前通过受控快照放入，后续由真实 Core 运算。跨角色测试另构造异名定义和已反射快照，分别核对同编号、异编号、未标记编号和不同所有者。
- 双席重复发射用例将每类上限设为 2，寿命为 3。无暂停时发射拍为 7、11、15。首发后手动注入 4 拍个人停顿，变为 7、12、16、20。改为 4 拍超级暂停则为 7、15、19。每个组合从四个位置用两种快照格式恢复，共 48 段逐拍重演。MechanicsRollback 通过 16 场景，768 确认帧和 232 重演帧。
- [真实 Godot 无头入口](../../tests/ProjectileInteractions/import_duel.py)运行 42 次 CLI 导入和 21 场 Boot 至研究对战。新增两场分别由两席按键起招，提交后状态 27、31、35 各生成一枚，30、34、38 各移除一枚。逐状态核对序号、位置、速度、归属和寿命，发招加气 20 一次，无额外支付。最后收紧时钟诊断后复测了两场和 20 项 Core 导入与计数测试。
- 全量 Core 共 7,120 项，6,994 通过、100 失败、26 跳过。逐项对比父提交 7,108 项 TRX，新增 12 项全部通过。原结果、失败名称和缺失的 8 个[历史夹具路径](PROJECTILE_REFLECT_CLASH.md#全量-core-的已知缺口)相同。
- 使用新编译的 Core 重跑[历史回放](PROJECTILE_REFLECT_CLASH.md#历史回放)。N 1,466 帧、N2 7,202 帧、K 9 人 162 局 316,087 帧，两路视觉时钟轨迹、姿势、检查点和阵容二进制等七份输出与基线逐字节一致。

新增正向对战使用合成源。未测原包整招、原引擎、GPU、实际网络和导出包。未提交原包、原始审计 JSON 或逐帧运行日志。
