# Q299：原生角色 ID、目标库存、残影重置、局部战斗标志

- 固定引擎 OC_id 读取角色实际 c.id。统一游标采用宿主显式分配的根 ID，并验证当前根和双方的 ID 一致、非负且不重复。负状态与正状态读取相同 ID；不把席位编号当作原生 ID。旧游标无 ID 仍允许未达到 ID 的源路径继续运行。
- 固定原生 numTarget 对非负筛选值按目标条目的命中 ID 计数，对负值统计所有目标条目。来源是宿主已完整确认的目标 hit ID 列表；保留重复 ID，不把它当集合，不猜缺失的目标库存。正负阶段使用相同事实。尚未接入正式匹配的动态目标创建与释放。
- 受控 AfterImage(time=1)（缺省本地参数、没有 hitpause 历史及重定向）按照原生创建新 AfterImage 对象并重置历史的语义输出显式动作效果请求。保留原动作状态、定格、其他效果及 RNG。更复杂残影参数及时间仍明确拒绝；通用呈现消费尚未接线。
- NoAirGuard、NoJuggleCheck 是根角色本帧局部 AssertSpecial，不是全局标志。按固定 compiler_functions.go 与 char.go，后者同时影响出招角色的碰撞资格及消耗受方的追击点；前者影响自身空中防御。统一游标提交两种显式本帧标志，提供碰撞宿主的空防、追击条件及扣点决策；普通下一帧若未断言则清除。更复杂断言、全局断言、未证实 legacy hitpause 保留机制拒绝，不假装已经连接正式碰撞宿主。五原包实际有五条新增局部标志控制器。
- 五包 CMD 编译一致，正状态原 519 个仍保持，Terry 新增 14 处合法残影重置请求；公开仓库不包含原包和编译产物。实际首帧控制与失败回退验证不等同于完整角色或原生对局通过。

验证命令：

```sh
python tools/Q297/fixtures.py "$PRIVATE/ids" "$PINNED_ENGINE" --ids
dotnet run --project tools/Q296/UnifiedCheck -- "$PRIVATE/ids/products" ids
```

复跑：自建 ID/目标/标志/残影 fixture，三份历史统一 fixture 与 Q295 原门禁通过；实际源受控起始根，Krizalid 保持七条输入，Rugal 推进到 VarRandom、Zero 推进到 DefenceMulSet、Terry 首个正状态入口输出一次残影重置并推进至 -3 重定向读；Kyo 仍 Explod 阻塞。拒绝路径序列化恢复一致，未宣称新增完整可玩角色。
