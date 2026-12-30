# 单击飞行道具的可消耗优先点

基线为 `7e2c0649645a929988cf1d965d4162ea1e84befc`。只有逐招选择 `ikemenSingleHit` 才会导入 `projpriority`。以一枚 2 点的波连续遇到两枚 1 点的波为例，首次相撞后强波保留一次命中、剩 1 点，第二次相撞双方同时抵消。旧作者等级在胜出后保持不变，因此两种规则不能混合结算。

后续对照见[固定画面内的 P1 单击波](PROJECTILE_P1_FLIGHT.md)。该模式须按控制器另行选择，未选择时以下约束保持不变。

## 五包复审与可用证据

取得授权原包的独立云工作区使用基线的四份精确 Python 文件复审了同五包。全部为 `partial`。脱敏库存和 `2e422827` 的结果逐字节相同，SHA-256 为 `659540caa19d68b6fe6e76b581a47ca4d46c87607899b09a0666118c94c28bbb`。

| 基线分类，允许重叠 | 声明数 |
|---|---:|
| Projectile | 59 |
| `sourcePriority` | 38 |
| `exactOwnerTick` / `unsupportedTrigger` | 13 / 46 |
| `triggerVariable` / `triggerProjectileCount` / `triggerHitContext` | 30 / 26 / 3 |
| `countGateNeedsReview` | 0 |
| `lifetimeMismatch` / `finiteLifetimePrefix` | 33 / 3 |
| 多接触 / 目标转移 / 成对 Clsn2 待审核 | 29 / 19 / 5 |

[上一阶段](PROJECTILE_SOURCE_COUNT.md)的三处数量语法命中没有带来五包新增覆盖。变量与数量的组合另行处理。当前工作区未取得这五包，未重传或用替代包测量本次变化，**38 处只表示含该字段，新增可编译数未知**。

本轮[历史字段回归](../../tools/MugenImporter/tests/test_projectile_priority.py)读取仓库已收录的四份[节选](contracts/)。其中 57 个 Projectile 有 36 个写了 `projpriority`，32 个符合本次范围，里面 25 个同时符合单次接触和移除字段的语法，7 个不符合。范围外 4 个也不符合单次条件。这组节选没有建立源动作、完整 AIR、其他控制器与五包之间的一一对应，不能把 25 当作可导入数。

## 可复核的参考规则

参考对象限于 [Ikemen GO 5dac5caf](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src)。未对闭源 MUGEN、Wing 或所有版本作相同断言。

| 依据 | 对实现的约束 |
|---|---|
| [编译器](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler_functions.go#L2440-L2441)与[创建赋值](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L8779-L8787) | `projpriority` 是整数，初始化 `priority` 和 `priorityPoints`。`projhits` 另写 `hits`。`projreflection` 在[绘制](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L3361-L3373)时控制倒影，不能据此推断改主。 |
| [取消与停顿](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L2928-L2958) | 当前点数较高的一侧减一点，另一侧扣一次命中。相等则双方各扣一次命中。命中次数用完标记取消。存活者采用攻击方停顿，取消者归零。 |
| [候选与逐对处理](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L3010-L3190) | 只用 Clsn2。按中心距离平方、再按源编号排序。外层波命中次数为零时虽已标记取消，仍可能处理后续候选，直到变成负数。同拍内点数连续扣减。对人接触可消耗同一个 `hits`。 |
| [矩形相交](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/common.go#L317-L358)与[碰撞阶段](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2706-L2718) | 平面轴对齐框边缘相触即成立。按[动作与更新后的当拍位置](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2902-L2926)先判波间对撞，再判角色。端点分离的高速穿越不算对撞。 |

[探针](../../tools/MugenImporter/reference_projectile_priority.py)离线核对本地五个完整 Git blob，提取该版的创建赋值、实际碰撞与 tick 方法，在临时目录使用 Go 编译并执行。合成宿主输入两个根角色、整数、AIR 框和位置。未执行完整表达式虚拟机、实际移动、对人碰撞或整局引擎。对人接触通过手动设置接触标记观察 tick。探针不下载源码，也不向仓库写入第三方源码。

Go 1.26.12 共验证 1,000 组预期。972 组两两矩阵中，同级 162 组，首席较高与次席较高各 405 组。另外 28 组覆盖连续胜负、多波次序、几何、队伍、零命中、停顿和命中次数共享。**探针包含反例**。例如多次命中会和对人接触共用次数，活动波在暂停时也可能继续对撞。将多次命中当作独立抵消耐久会给出错误结果。

## 审核和运行边界

按[导入契约](PROJECTILE_IMPORT.md)重新核对源摘要。在 `projectileInteractions.projectiles[]` 的对应选择项使用以下设置。源 `projpriority` 决定点数，作者只选择模式。示例编号来自[手写夹具](../../tests/fixtures/generic-import/interactions/)，完整的合成源变换见[入口测试](../../tests/ProjectileInteractions/import_duel.py)。

```json
{
  "state": 200,
  "projId": 9,
  "projAnim": 300,
  "prioritySource": "ikemenSingleHit",
  "clashBoxSource": "airClsn2",
  "interaction": {
    "clashesWithProjectiles": true,
    "clashHits": 1,
    "reflectable": true,
    "destructibleByStrikes": true,
    "freezeDuringSuperPause": true,
    "maxReflections": 2
  }
}
```

- [审核器](../../tools/MugenImporter/mugen_importer/projectile_interactions.py)需要唯一、正整数的源编号与显式十进制 `projpriority`，范围 1 到 64。该范围由本地快照和策略限定。尽管[参考默认值](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L2727-L2740)为 1，缺项也不补值。拒绝重复、表达式、越界、固定 `interaction.priority`、多次抵消、非成对几何、非零攻击方停顿、普通 HitDef 的 `priority`、`projreflection`、修改控制器与未支持字段。`projhits` 和 `projremove` 均须为 1 或等价缺省值。正常的时钟、载荷、AIR、支付和依赖校验仍须全部通过。
- [审计器](../../tools/MugenImporter/mugen_importer/projectile_audit.py)保留默认白名单与 `sourcePriority`、`unsupportedFields`、`otherUnsupportedFields`，另列 `priorityLiteral`、`priorityDuplicate`、`priorityExpression` 或 `priorityOutOfRange`。`unsupportedBeyondPriorityAndBounds` 表示另有字段阻塞。`priorityPairNeedsReview` 只筛选范围内字面量、正编号、单次移除和成对几何，可能仍有时钟、寿命、编号格式或其他缺口。只有明确选择且整份通过才在链接收据中写入模式与数值，`releaseAccepted` 仍为 false。
- [加载器](../../core/BattleCore/Data/FighterDataLoader.cs)和[作者视图](../../core/BattleCore/Authoring/FighterAuthoringView.cs)在角色 JSON v2 增加可选 `sourcePriorityPoints`，并沿用 `sourceProjectileId`。默认输出省略新字段。[定义](../../core/BattleCore/Combat/ProjectileDefinition.cs)要求单接触、出生可判定、逐段独立框和静态载荷。双方可对撞的波必须统一模式，混用时创建对战即拒绝。非对撞波可以并存。若同一招含数量条件，所有发射槽须在同一阶段执行，避免改变前序控制器的可见性。
- [Core 顺序](../../core/BattleCore/Simulation/BattleSimulation.cs)沿用旧波移动、寿命、边界和冻结，随后生成单击优先点波，已有波处理作者指定的反射或销毁，再按当前归属对撞、对人结算。出生即能对撞，对人的反射窗口从下一拍起生效。旧模式仍在对撞后生成。数量条件读取帧初实体及本拍前序发射，`MaxAlive` 在实际发射时按所有者与类型限额。优先点不改变容量、发招支付、伤害或反射倍率。
- [对撞](../../core/BattleCore/Simulation/BattleSimulation.ProjectileClash.cs)按第一席的创建顺序遍历。单枚 1 点对三枚 1 点，单枚在第一席时抵消两对，交换席位时抵消一对。这是固定参考版本的零命中分支。NewKOF 使用二维定点位置和整数距离平方，距离、源编号全同再按实例号排序。原版浮点近等距离、同号同距排序和底层槽位复用不保证一致。冻结遵守 NewKOF 的超级暂停开关与实体停顿，未复刻原版暂停中继续对撞的行为。
- [快照](../../core/BattleCore/State/ProjectileState.cs)沿用版本 28 起已有的 `RemainingClashHits` 槽位。仅新模式将其解释为已扣减的点数，空值为满点，剩余值必须为正且小于初值。旧模式仍表示耐久。反射保留原始定义、余额及剩余寿命，改变当前所有者和方向。未添加快照字节或网络字段。双方和重演需使用相同版本的 Core 与角色定义，旧严格加载器不能读取新字段。

## 云端验证

与分段本体攻击、数量条件及训练帧表共同运行的测试见[单击优先点联合验收](PROJECTILE_PRIORITY_CONTACT.md)。下方保留本分支原专项记录。

```bash
python3 -B tools/MugenImporter/reference_projectile_priority.py --source "$IKEMEN_SRC" --go "$GO"
PYTHONPATH=tools/MugenImporter:tools/MugenImporter/tests:tools/R19E python3 -B -m unittest \
  test_source_ir test_expressions test_air test_def_state_precedence test_air_equivalent_first_definition \
  test_batch_import_audit test_projectile_interactions test_projectile_audit test_projectile_timing \
  test_projectile_counts test_projectile_count_history test_projectile_priority test_combat test_command_shot_source
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~SourceProjectilePriorityTests'
dotnet test tests/BattleCore.Tests -c Release --logger 'trx;LogFileName=priority.trx'
dotnet run -c Release --project tests/MechanicsRollback
python3 -B tests/ProjectileInteractions/import_duel.py --binary "$GODOT" --project "$BUILT_GAME"
```

`IKEMEN_SRC` 指向上述提交的 `src`，`GO` 和 `GODOT` 指向可执行文件，`BUILT_GAME` 为同版已构建和导入的游戏副本。云端 Linux x64、.NET SDK 8.0.428、Godot 4.7.2 .NET。

- 红测中旧编译器拒绝新策略，8 个 Core 用例和三场对战的六次 CLI 导入均无法进入结算。另测同一招混排两个发射阶段时，导入器和加载器最初均误放行，已同时拒绝。Python 125 项，120 通过，5 项因缺原包跳过。普通、旧审核两套夹具的全部 CLI 输出与基线逐字节相同。另用合成 ZIP 核对 CLI 对表达式、重复、零和超限的拒绝，均以 1 退出，保留诊断，不输出角色或绑定。
- [新增 Core 测试](../../tests/BattleCore.Tests/SourceProjectilePriorityTests.cs)覆盖双席、出生对撞、贴边、穿越、连续扣点、同拍多波次序、冻结、寿命耗尽、反射后再抵消及命中支付。部分用例在真实发射后人为布置对手波、密集位置、暂停或末拍寿命，后续由 Core 执行。迟到的反波输入使原预测命中 40 改为返波命中 60，发射者与反射者最终能量分别为 32 和 50。两种快照重放逐拍核对事件、锚点、接触框与状态字节。MechanicsRollback 通过 16 个场景，768 确认帧、232 重演帧。
- [Godot 无头入口](../../tests/ProjectileInteractions/import_duel.py)完成 48 次 CLI 导入和 24 场从 Boot 到研究对战的按键测试。新增三场均在逻辑帧 19 各加 20 点发招能量。2 对 2 在帧 34 同时抵消。2 对 1 及镜像在帧 34 抵消弱波，胜者保持实例号、归属和寿命，在帧 50 命中 40，胜者另加 30、受击方加 12。帧 34 的对撞本身不结算命中或能量。
- 重跑[历史回放](PROJECTILE_REFLECT_CLASH.md#历史回放)。N 1,466 帧、N2 7,202 帧、K 9 人 162 局 316,087 帧。两路视觉时钟、姿势、检查点和阵容二进制共七份输出与基线逐字节一致。
- 全量 Core 7,135 项，7,009 通过、100 失败、26 跳过。对比基线 TRX，原 7,120 项结果均一致，新增 15 项全部通过。100 个失败名称和缺失的 8 个[历史文件](PROJECTILE_REFLECT_CLASH.md#全量-core-的已知缺口)逐项一致。另以 `FullyQualifiedName~Projectile` 复测 256 项，252 通过，4 项为上述历史失败。

本轮实战仅用公开手写源与现有历史回放。未测授权五包在新模式下的整招、完整参考引擎、实际网络、GPU 或导出包。未提交原包、私有报告、运行日志或上游源码。
