# Q296：统一根角色执行入口

把同一份 DEF 的 CMD、-3/-2、-1 选择、正状态四类产品绑定为 `source-unified-root.json`。普通导入同时启用四个产品时生成清单，固定源引擎、归档、选中 DEF 路径和内容、CMD 以及各四份产品的 SHA256；不同归档、同字节的不同 DEF 路径、不同 CMD/产品内容均不能混用。

`SourceUnifiedRootProgram` 接收已建立的 own-root 正状态游标和对应 CMD 游标，逐帧对照当时根角色的实际位置、朝向、控制、寄存器、AIR 与双方边界后，执行：

1. 逻辑输入识别，生成新的 CMD 游标。
2. -3、-2 有序写入，同一尚未提交的整数库与 RNG。
3. -1 读入前两阶段写入并按源顺序选择招式，继续同一 RNG；无选招时也保留通过的整数写入。
4. 执行选中或延续的正状态，将先前写入应用给正状态；共享 RNG 与输入时钟随正状态结果提交。

若任一阶段到达未支持的源机制，整帧退回原状态（包括输入时钟、寄存器、随机数），不回传部分副作用。输入矛盾或错误的来源/游标则拒绝。本阶段是根角色事务，不包含 BattleSimulation 真实双方调度、命中结算、对象/Helper、全局暂停、借用状态、或跨坐标尺度投影的闭合。角色可读不代表可游玩；导入报告继续保留 `stateExecutionLinked=false`、`battleAdmitted=false`。

## 复跑

```sh
python tools/Q296/fixtures.py "$PRIVATE/synthetic" "$PINNED_ENGINE"
dotnet run --project tools/Q296/UnifiedCheck -- "$PRIVATE/synthetic/products"
dotnet run --project tools/Q296/UnifiedCheck -- "$PRIVATE/actual/products" parse
dotnet run --project tools/Q296/UnifiedCheck -- "$PRIVATE/actual/products" actual
```

自建 fixture 验证无选招写入、-3/-2/-1/正状态相继读写和同源 RNG、到达未支持正状态后的完整回滚、序列化恢复、矛盾根边界和篡改产品拒绝。actual 是从受控首次 own-state 0 游标起独立尝试七种输入，并非原生逐帧差分或完整对局。原包、编译产物及原生二进制/证据均为私有，不进入源码仓库。
