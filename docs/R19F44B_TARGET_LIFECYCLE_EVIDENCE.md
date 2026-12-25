# R19-F44-B：独立对象受击与 Target 释放证据

结论：登记可独立取得限定证据；当前对象模型尚不能完整实现源 Target 生命周期。**没有将下表直接变成运行时清理规则。**

## 固定参考与微测范围

Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，沿用仓库既有固定参考：

| 文件 | 必须匹配的 Git blob |
|---|---|
| char.go | `82c17cfd35a9a404979b97f0aa708b10a441e837` |
| bytecode.go | `f8e6981c11a59f191220192473ba185c3e5bb9f1` |
| system.go | `3d1adce48d8ad64babb590fe865af41966612029` |

`tools/R19F/reference_f44_targets.py` 先核对 Git blob，再提取并用 Go 执行原方法及相位片段。原创主机提供可控玩家查找、状态请求记录和最小字段；微测通过 **76/76**。状态请求桩只记录请求的状态号，不运行 common 状态、不计算恢复时长。销毁仅执行原函数中目标关系清理前缀；查找表消失由受控主机模拟。原版整局、原生完整销毁过程、真实通用状态恢复及 GPU 验收均为 0。

取得、保持和退出方法在根及正 helperIndex 上重复测量；输入包括命中/防御、0/5 伤害、重复取得、H/I、暂态、5150、KO、KeepState、HitOverride、反制例外、父/根继承、销毁、消失 ID 和回合初始化。没有将“Helper 与根运行相同方法”扩张成“二者完整状态图相同”。

## 六个问题的答复

1. **是否需要与角色相同的状态机？** 固定参考共用 Char 的受击入口，但真实执行的是各自状态库；普通入口请求 5000/150，KeepState/HitOverride 改变路径，Helper 的 KO 强制状态分支也不同。不能直接复制根的整个状态机。
2. **受击、硬直、恢复、销毁如何区分？** 接受接触、请求受击状态、计时、执行恢复出口及销毁为不同步骤。受击计时归零本身不删除 Target；恢复状态图在本微测中未执行。当前 BattleCore 对象只扣 HP/设置停顿/写入接触账本，仍继续其原对象程序。
3. **关系由谁维护？** 源由攻击者的 targets 和接收者的 targetedBy 双向维护；系统查找按玩家实例 ID 解析。F44-A 只保存取得事实，不冒充其中任一活关系表。
4. **释放必然等于受击结束吗？** 不必然。普通退出会检查 MoveType，但反制、覆盖、KeepState、暂态和 5150 均需分别考虑。单看 HP、硬直余额或攻击者状态不足。
5. **对象类型/接触结果是否不同？** 普通命中/防御共同经过取得段；覆盖可不取得，KeepState 可取得而不进入 H；继承目标与根/父另有条件，不能按席位统一归属。
6. **销毁后如何安全失效？** 活查询必须确认实例仍可解析；关系清理与查找失败是两件事。原 dropTargets 对不存在 ID 并非一律删表，但 targetTrigger 安全返回 nil。F44-A 保存不解引用的历史数值身份；未来活关系管理不能把它直接转换为引用。

## 生命周期状态转换表

表中的“时机”是固定参考相位条件，不是每个对象的固定帧数。

| 原状态/结果 | 触发条件 | 取得/保持/释放 | 观察相位与顺序 | 本轮证明边界 |
|---|---|---|---|---|
| 尚未取得 → 普通命中或防御 | 接触已接受，未选中覆盖槽 | 对准确接收者取得；重复 ID 去重 | 碰撞结算的取得片段；随后 tick 可请求受击状态 | 原片段执行；完整碰撞资格由 BattleCore 测试另验 |
| 普通受击入口 | gethit 且非 KeepState/覆盖保留 | 设置 H，并请求 5000/150 等实际状态 | 碰撞后的 tick；主机只记录请求 | 根/Helper 的入口请求相同；未证明通用恢复状态体 |
| 已取得且接收者 H | 普通攻击者 | 保持 | 下一轮 prepare 的 dropTargets；update 的退出条件也不成立 | 方法微测 |
| 已取得，攻击者换成 I/换状态号 | 接收者仍 H | 不因攻击者自身状态统一释放 | prepare | 自身状态条件不参与被测保持方法；不等同执行完整 ChangeState |
| 已取得，MoveHitReset | 原控制器调用 clearMoveHit | 不以清确认代替释放 | 对应控制器/动作阶段 | 核对调用并执行原 clearMoveHit 方法 |
| H 中硬直计时 | shake 未结束/结束 | 片段分别延后/推进计时；归零仍可保持 Target | actionRun 中受门控的计时片段 | 外层暂停/完整恢复状态不由主机模拟 |
| 已取得，接收者非 H 且非暂态 | 普通攻击者 | dropTargets 删除该目标 | prepare，可早于本拍动作 | 方法微测 |
| 已取得，接收者非 H 且暂态 | stchtmp 为真 | prepare 的删除暂缓；后续 update 仍可 exitTarget | prepare → 动作 → update | 两个相位不能合成一个清空条件 |
| 已取得，接收者非 H 或 5150 | 非反制接收者、非反制攻击者例外 | 从对方 targets 及本人 targetedBy 退出 | update，在当拍碰撞前 | 原谓词与双向退出方法执行 |
| 覆盖结果 | hoverIdx 已选中 | 此取得段不建立 Target | 碰撞取得段 | 未执行全部 HitOverride 状态控制器 |
| KeepState | 不进入 H 的保留状态路径 | 可先取得；非 H 在随后 update 退出 | 碰撞取得 → tick 不进 H → 后续 update | 原片段执行，不把它默认套给现有战斗对象 |
| 反制例外 | reversal_attr 或 hittmp 的相应条件 | 普通删除/退出可能保留关系 | prepare/update | 方法条件已测；完整反制关系尚未移植 |
| HP 为 0、接收者仍 H | 尚未到退出条件 | 不因 HP 归零直接释放 | update | 普通出口方法不读取 HP |
| KO 强制转态 | 非 H、非暂态、根角色 | 根可被要求进入 5030；Helper 不走该强制分支 | actionFinish 的 KO 片段 | 不是 Helper 自动销毁证明 |
| 独立对象销毁 | 对象实际销毁 | 清入射关系及其对目标的反向关系；实例查找随后可失败 | update 列表先销毁，再更新剩余对象 | 清理前缀及受控查找测试，非完整引擎析构 |
| 已存 ID 不再解析 | 查找返回 nil | 查询无有效对象；不等于所有原列表已同步删除 | targetTrigger | 微测明确保留了 stale ID 仍安全返回 nil |
| 新回合 | prepareNextRound | 重置 targets | 回合初始化 | 执行原清空语句；不作为 KO 当拍清空依据 |

## 同帧顺序与源码入口

固定 [system.go](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2902) 的调度顺序是角色动作、charUpdate、碰撞、globalTick，并有 tickFrame/tickNextFrame 门控。微测检查源码顺序；主机并未重建全部引擎调度。CharList 动作先统一 prepare，再执行对象各自 actionRun，最后 actionFinish。update 中已标记销毁的对象先移出，剩余对象再执行退出检查；碰撞取得之后 tick 才处理受击入口。不能把当前对象列表清场当作同拍每个源控制器都已运行。

关键入口： [取得/继承](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12069)、[保持与双向退出](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L10388)、[安全查找](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L5374)、[受击入口](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L13070)、[KO 差异](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12716)。

## BattleCore 的映射缺口及 F44-C 剩余工作

当前链为 `PrepareObjectCombat → ResolveObjectContacts → ApplyCombatSettlement → SourceObjectPlan.Advance/Tick`。根→对象接受后只更新 `SourceObjectCombatBody` 的 HP/停顿/入射账本；Tick 仍执行原对象程序。`SourceObjectsState` 约束 I/A，`SourceObjectHeader` 的中立对象图只接纳 I；没有绑定实际受击状态库、状态归属、恢复出口或 KeepState/HitOverride 分类。HP 归零、源终端、寿命、父对象失效及根 KO 会在既有模型的不同位置退役对象，这些是既有对象合同，不是普通 Target 恢复语义的替代。

因此本轮只提交 F44-A 取得事实与本证据。F44-C 需要先闭合实际对象受击状态及特殊结果的表达/导入/执行，再实现活关系与安全解析，分别验证状态转移、销毁、KO/回合重开、多段和父子归属。不能据本表给所有对象追加固定计时器或一个空 H 状态。完整 F44 及原 8 项仍未通过，不推进 F45。
