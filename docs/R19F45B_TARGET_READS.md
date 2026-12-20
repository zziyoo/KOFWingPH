# R19-F45-B：源表达式读取 Target

> 最终规则及扩展验收以 [F45-D](R19F45_TARGET_CONSUMERS_ACCEPTANCE.md) 为准：仅字面 HitDef ID 不自动开消费者域；根 StateType 需有实际姿态来源，缺失则明确拒绝。以下保留本阶段当时的范围和结果。

统一 SourceControllerProgram 执行器新增 NumTarget 字面筛选及 Target(ID,index) 只读属性。Python 同一 lowering 入口产生类型化 numtarget/targetread；不离线常量化目标、不读取历史取得事实。裸 NumTarget/Target 默认参数和负 ID 按 A 证据处理，动态 ID/index、嵌套 Target 域、目标变量和未知属性拒绝。

一拍的 SourceTargetFrame 由本次 Step 独占，不存入模拟器字段或跨帧缓存：prepare 的关系变化先于源动作列表；根源动作依顺序执行，独立对象控制器共享同一关系视图；update 仍在控制器后、碰撞取得前释放；取得在碰撞结算后最终提交。因此当拍取得不可回看给已经执行的源列表，下一拍可见。旧 F44 生命周期谓词不变。边界帧离开旧动作的源列表也绑定相同域。对象的结算后旧合同执行点使用明确的碰撞前 Target 视图，不读取帧末关系或帧末扣血冒认原生 action 相位。

支持对象自己的 StateNo/MoveType/StateType、combat Life，根实际 Life/MoveType/StateType，及可精确表示的地面相对 Pos Y。原生根受击执行器没有源 StateNo，明确 UnsupportedProperty；Target Pos X 尚无镜头/坐标缩放合同，拒绝。非整数 Pos Y 为 UnprovedNumericValue。Target 不存在为 MissingEntity；执行相位没有绑定完整 Target 域为 DomainUnavailable。有效空数量是数值 0，其他情况不返回默认值。字符串状态轴参与原有比较执行器，不映射成整数哨兵。

7 项首先在缺表达式节点处 RED；另 4 项独立对象测试在配置未打开完整域处 RED，再由实际消费者启用有证的普通活关系模式。真实双席根/独立对象、命中/零伤害防御的 11/11 通过；根源列表先读零、下一帧读实际目标并据属性执行 VarSet，独立对象不借根集合。根多目标读取 48 帧从中途检查点恢复后逐帧一致。Python 新专项 3/3，字面默认/索引/字符串和拒绝边界均通过统一表达式 lowering。

F45 A+B 21/21，F44 143/143；BattleCore 全量 4781 通过、100 既有失败、0 跳过、4881 执行，历史名称/结果保留。与 F44 Release 日志比较时，历史缺夹具消息包含 Debug/Release 路径差异，最终 D 使用 Release 同配置逐项复核。Python F 系 128/128（含本轮 3 项），完整导入战斗链、全量 Python 和最终恢复切点仍待 D。本阶段没有开放写目标状态、TargetBind、借库或随机选择。
