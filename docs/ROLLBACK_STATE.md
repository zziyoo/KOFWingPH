# 回滚快照与确定性审计

基线为 `28363a10e8f2c4ada817bf06c8a4b8b26b5dbd2e`。范围为固定配置的双人单角色对局。该提交已有不可变的 `BattleState`，没有名为 `BattleCheckpoint` 的类型。此次在 [BattleCheckpoint.cs](../core/BattleCore/State/BattleCheckpoint.cs) 增加回合内检查点和校验值，保留原有战斗转换及离线路径。

## 恢复边界

`BattleState.Frame = N` 表示接下来消费第 N 帧的双方输入。环形缓冲区保留该帧**之前**的不可变状态引用。发现第 N 帧预测错误时，取回这个引用，用原配置调用 `BattleSimulation.Step`，依次重算 N 及后续已采样帧。确认输入 N 时校验的是处理该输入**之后**的状态，即 `State.Frame = N + 1`。同一进程内无需复制整个对象图或从字节还原。线上只接受输入及校验值等协议字段，检查点不能来自对端。

| 审计项 | 结论 |
| --- | --- |
| [BattleSimulation](../core/BattleCore/Simulation/BattleSimulation.cs) | 构造时冻结角色、场地、推挤与板边转移、训练规则、KO 演出等配置。候选角色、碰撞和本帧事件在单次调用中计算。没有独立于快照的逐帧随机源或世界时钟。相同快照重演的前提是这些配置保持一致。 |
| [BattleState](../core/BattleCore/State/BattleState.cs) | 包含回合时钟和结果、KO 演出、待拆投与锁定投技时间线、脚本暂停、SuperPause、投射物及其下一个 ID。角色与投射物数组在构造时复制并只读包装。投技时间线的绑定、伤害和位移序列也经过复制。 |
| [FighterState](../core/BattleCore/State/FighterState.cs) | 包含定点坐标和速度、朝向、移动输入、动作及经过帧、HitPause、气与 MAX、受击与起身、连段、反制、命中组、取消确认、派生输入、保留的 HitDef、投射物生成掩码及动态伤害状态。定点数以原始整数参与校验，保留小于一个世界单位的差异。 |
| [RecognitionState](../core/BattleCore/Commands/RecognitionState.cs) | 保存实体方向、相对方向、键盘边沿、按键及消耗、蓄力、指令候选、预留方向与主时钟和辅助时钟。只序列化公开属性会遗漏私有字段，包括冻结信用与解冻标志。识别使用快照中的朝向，重演换边时沿用原始绝对方向输入。 |
| [随机数](../core/BattleCore/Combat/DynamicDamageRules.cs) | 动态伤害脚本由每席的 `DamageScriptState` 持有随机状态、浮动值、反击年龄、暂停、接触除数和待处理标记。默认种子为 1337，按席位派生，推进使用整数运算。恢复时直接使用已保存状态。AI 的策略随机数与队伍生成器不参与双人输入模拟。 |
| [MatchSession](../core/BattleCore/Match/MatchSession.cs) | 比赛层另有比分、已打回合数、规则和选人。每回合独立建立回滚窗口，只在回合终局被确认后结算。回合号须参与消息路由和事件标识。不能用单回合检查点恢复整场比赛或跨越已结算边界。 |

## 时间、采样与回放

- [FixedStepScheduler](../core/BattleCore/Simulation/FixedStepScheduler.cs) 按 1/60 秒计算预算，暂停不累计时间，超出单次预算上限时单独统计丢弃的时间预算。离线 `BattleSession.Advance` 和 `StepExact` 均执行逐帧提交。网络回滚层直接使用 `Step`，等待输入时不改变逻辑帧号。墙钟、渲染增量和调度器余量不进入模拟。
- [InputBuffer](../core/BattleCore/Input/InputBuffer.cs) 保存采样设备的保持位与待消费边沿，`Prepare` 后成功 `Commit` 才清除边沿。其历史默认只保留 600 帧，`InputTrace` 也是有限容量诊断记录。回滚使用已经封存的双方 `FrameInput`，不重读设备、重复提交本地按键或把诊断日志当作完整回放。
- 离线已有从旧状态重新 `Step` 的测试，例如 [RisingUpperTests](../tests/BattleCore.Tests/RisingUpperTests.cs)。[BattleScene](../scripts/BattleScene.cs) 对历史研究回放参数单独处理 KO 演出和玩家恢复规则，正式开局还有角色形态、输入缓冲、空中受身动画帧数、出生位置、初始资源、地图逻辑及可选开场输入。建立离线对照时须逐项匹配这些值。若使用 `SampleOpeningInput`，必须保留开场采样并同步相同初态。
- `BattleStepResult` 的事件和锚点可以重新计算。回滚过程重写推测帧缓存，表现层只从按序发布的确认结果消费一次性事件。渲染、音频、震动和观察者的副作用不参与哈希。

## 校验协议 1

Core 版本为 23，战斗状态版本为 29，检查点协议独立编号。任一字段布局、排序或编码变化均需检查兼容性并更新协议和测试向量。

1. 先写检查点协议号，再从 `BattleState` 根对象开始。按本地 Core 类型的所有实例字段名用 `Ordinal` 排序递归访问，包括编译器生成的属性后备字段和非公开字段。排除静态字段、计算属性和对象地址。访问器仅从本地固定类型生成并缓存，未知类型会报错。对端不能指定类型或代码。
2. 基本单元为 64 位小端整数。布尔为 0 或 1，负数按补码扩展。引用和可空值先写存在标记，再写非空内容。字符串先写 UTF-16 单元数，每个单元占一个基本单元。有序列表先写元素数，再按索引写元素。
3. 计算 SHA-256，取摘要前 8 字节按小端读为无符号整数，用于定位不同步。它不承担身份认证或防作弊。未引用到的外部配置由开局协议单独核对。默认 `BattleState.CreateDefault()` 的参考值为 `EA6D6AE3B4FEBE02`。

在仓库根目录执行 `dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj --filter FullyQualifiedName~RollbackSnapshotTests`。四个测试覆盖参考值、隐藏时钟、定点最小单位、种子、暂停、投射物和分配器、计时，以及从 SuperPause 内的快照在独立模拟器重放 120 帧。测试无需本地私有素材。协议依据 .NET 8 桌面进程的字段布局，尚未验证跨平台、裁剪或 AOT 构建。
