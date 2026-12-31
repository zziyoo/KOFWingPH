# Q297：统一根角色浮点寄存器与队伍轮次条件

旧式 VarSet/VarAdd 的 fv + value 及 fvar(i) = value 形式按照固定原生 compiler_functions.go 的 varSetOlderSub、varSetNewerSub 归属至独立浮点寄存器。有限单精度值，已知槽位读写顺序延续至 -3、-2、-1 与正状态；未知浮点读、越界、无法证明的转换及非有限结果拒绝整帧，不提交部分整数/浮点写入或共享 RNG。sysfvar/scope redirect 等不假装支持。原生对未建立槽位有默认值，本阶段未知宿主槽位仍严格拒绝。

RoundsExisted 与 TeamMode 条件来自可选的实际根角色所属比赛方轮次事实，而不是由帧号推算。固定 native char.go roundsExisted 读当前 side 的 roundsExisted；compiler.go/bytecode.go 将 TeamMode 的 single/simul/turns/tag 编译为枚举比较。仅支持可证明的本根比较及已知敌方轮次重定向；未提供团队模式与轮次时拒绝，绝不默认为零。

## 验收边界

- 五个授权原包的重新编译：CMD 与正状态产品逐字节一致；有序负状态新增 117 处 fvar 编译（Kyo 3、Rugal 51、Zero 2、Terry 61、Krizalid 0），其余行及触发器不变。
- 浮点顺序自建 fixture 经过四阶段得到 2.375；检查逐阶段写入、未知轮次拒绝、不同队伍模式、既有 RNG/失败回滚及序列化恢复。
- 实际源驱动的受控首轮单人双方，Krizalid 原七条输入仍可执行；Rugal 从旧 fvarset 失败推进到敌方重定向事实缺失，Zero 从 roundsexisted 推进到 AssertSpecial。Kyo DisplayToClipboard 与 Terry AfterImage 仍明确阻塞；不声称后续副作用已实现或原生完整对局一致。
- Q295 原负状态验证、Q296 原统一事务验证及针对性 Python 通过。此阶段没有修改正式 BattleSimulation、角色表和 main。

```sh
python tools/Q297/fixtures.py "$PRIVATE/float" "$PINNED_ENGINE"
dotnet run --project tools/Q296/UnifiedCheck -- "$PRIVATE/float/products" floats
```
