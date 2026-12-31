# Q303：根角色 Explod 私有有序事务

将可证明的本角色 Explod/RemoveExplod 降为根控制器事务。负三、负二、负一共享同一 SourceExplodFrame，使用实际所有者的对象列表，先创建、后查询和移除；正状态同帧 NumExplod 使用更新后的库存。任一后续拒绝都不提交对象、变量、指令或 RNG。创建分配单调实例编号；移除仅作用于本根，对方同 ID 保留。未提供已知库存则拒绝，不把空库存当默认。产物中原本不支持的动态重定向、其他姿态或未证明参数仍在。固定原生编译器中无语义的旧 Explod.name 不参与身份判断；显式 ID 才是匹配依据。

保留实际原生 postype left/p1 的 FP32 偏移、比例、置顶、调色板、来源控制器与原包/状态所有者身份，区分屏幕坐标和 P1 世界坐标。P1 受控投影限于当前证明的坐标比例1、无绘制额外偏移、整数偏移、bindtime=-1；未知/不支持值拒绝。读取有限 AIR 动画长度和循环边界，不假定无限帧。显式 GameWidth/GameHeight 为宿主提供的原生触发器值。尚未核实的顺序依赖 Random 参数拒绝。对象快照是控制器扫描结束、全局时间推进之前的候选域；正式 BattleState 验证明确拒绝新根 Explod（须后续接通完整双根时钟、渲染与检查点），不提前宣布玩法准入。

验证 `python tools/Q297/fixtures.py "$PRIVATE/q303" "$ENGINE" --effects` 后 `dotnet run --project tools/Q296/UnifiedCheck -- "$PRIVATE/q303/products" effects`。屏幕出生位置10/220，P1隐藏对象原生偏移0/-9999，分配ID、同帧计数/移除、正负共享库存、同ID异根隔离、未知库存/尺寸及矛盾快照拒绝、后续正状态失败事务回滚和恢复通过。既有 rootfacts、redirects 通过；构建零错误、一条旧 nullable 警告；Python ordered 17 与 action 16 全部通过（含真实京普通导入）。

五个原包重编，87 条负状态控制器获支持形状（26 创建、61 移除），其余字段含触发器不变；四个负状态产品及其统一 manifest 更新，其余17份 source 产品不变，519个正状态不变。35个受控真实源首帧仍是古利查力度7推进/5选招，其他28拒绝但三人真实分支推进：京从 Explod 第13行到 RoundNo 第518行；卢卡尔从 RemoveExplod 第876行到第941行无限AIR寿命；特瑞从 Explod 第8行到第58行越界 AnimElemTime；克隆零仍等待 Helper 第743行。这里不是独立原生对局差分，不能声称真实角色对象已经在正式对局中渲染或完成持续时钟。
