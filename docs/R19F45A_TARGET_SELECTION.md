# R19-F45-A：目标选择元数据

> 最终规则及扩展验收以 [F45-D](R19F45_TARGET_CONSUMERS_ACCEPTANCE.md) 为准：仅字面 HitDef ID 不自动开消费者域；根 StateType 需有实际姿态来源，缺失则明确拒绝。以下保留本阶段当时的范围和结果。

基线 F44-D `170079e6a07c2da2ae0329d1ead59e4cb691e73f`，树 `17b68e64a25048464ebdea060e76d7d8e9f8c6fc`。新隔离工作区 `build/isolated/r19-f45`；F44 工作区、原 8 RED、停止记录与证据保留。尚未完成 F45-B/C/D，不开放 TargetState/TargetBind。

固定参考 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，沿用 F44 三个 blob 校验。`reference_f45_targets.py` 执行原 addTarget、targetTrigger、numTarget、dropTargets、removeTarget、targetDrop 和受控 ghvset 的原 hitid 赋值：38/38。原创主机只提供实体查找、简单值、状态字段；未执行完整编译器、完整碰撞、随机分支或整局。

证实：HitDef.id 缺省为 Go 结构零值 0；接受时 ghvset 决定接收者 hitid 更新。筛选观察接收者当前 hitid，不是对象 SourceId，也不是每个攻击者私有的历史标签。重复取得不移动目标，新接受可更新 ID；其他取得者观察同一接收者 ID。Target 按取得列表顺序、过滤 ID、跳过无法解析实体后选择索引，缺省 ID=-1、index=0；负 ID 都是通配。NumTarget 缺省 -1，负 ID 数原始保留项，非负 ID 需解析后筛选，未定义参数不等于零。编译器默认参数另经既有固定参考副本源码核查，没有把源码核查计入原生编译器执行数。

prepare 的原生删除为末项补位，update/removeTarget 为稳定删除；重新取得追加。新增 SelectionOrder 独立于确定性快照的身份排序，两向保存相同元数据。HitId 与 SourceTargetIdentity.SourceId 分开。普通已验证关系仍沿用 F44 释放谓词。TargetDrop 参考还显示正 excludeid + keepone 会调用 RNG（唯一匹配也调用），后续受限实现不得假定无需 RNG。

新模式通过显式选择参数或存在字面 HitDef.id 启用，并要求 F44 完整活关系域。关系的 HitId/SelectionOrder 和检查点选择域一起保存；旧 F44 快照保持旧格式及查询合同，不从旧归档推断 ID/顺序。晚期缺选择域快照不能直接运行新模式。源 ID 目前仅支持非负 int32 字面值，未知动态 ID 拒绝。

真实 BattleCore 双席正常/零伤害防御、同源不同实例、两段带 MoveHitReset 的再次接受已运行。第一批 6 项先在缺 id lowering 处 RED；随后确认每个正向取得分支确有结算回执。重复接触测试的配置先暴露既有源 move-level latch，加入源 MoveHitReset 才真正到达第二段，不改运行时接触资格。A 10/10；F44 143/143。包括新检查点逐帧往返、缺元数据拒绝、真实取得后负例删除实体，原始 NumTarget 与可解析选择保持区别。阶段完整回归与最终恢复帧数待 D；本阶段不代表统一源消费者链验收。
