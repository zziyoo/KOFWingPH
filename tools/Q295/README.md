# Q295：通用根角色负状态调度与有序写入

在 Q294 的实际根角色事实和 -1 选择器基础上，新增普通导入参数 `--ordered-negative`。必须绑定同一归档、同一 CMD 指纹与固定 Ikemen GO 版本。在 DEF 的实际 executable state member 内保留 -3、-2 的完整有序控制器和原始源行，不删除编译器尚未支持的行。原包唯一来源和两份固定原生 common1 外部回退均可证明，重复同一 legacy 成员按首个定义保留；不同成员竞争同一负状态、无法证明的文件、-4 与不明格式拒绝。

`SourceOrderedNegative.Run` 在一次未提交事务内执行可证明的整数 VarSet / VarAdd / Null，使用上一阶段更新后的同一变量库，以及可选的实际 `SourceRandomState`。任一到达的未支持控制器、状态转移、动态副作用或未提供的读取会拒绝整个事务并恢复原 RNG。根角色 -3 要求本角色状态所有权，-2 不依赖该所有权或按键控制；全局暂停跳过，命中暂停仅在可证明时执行（负状态 ignorehitpause 的独立控制器历史仍未实现）。`SourceRootNegativeSchedule.Phases` 作为通用调度器连接既有 `ActRoot`，在 -1 前重新读取所有权；这是既有认证路径的调度复用，不代表新通用负状态产品已在实际对局宿主执行。

从固定原生编译器证实的旧式 `ProjContactID = 1`、`ProjHitID = 1`、`ProjGuardedID = 1` 对应相关 contact time 等于 0；`=0` 是这个比较的取反，不是“timer 值为 1”。带逗号的附加比较等未证形式不支持。LiveFacts 新增经显式提供的根所有者 Explod 实例库存以及最近飞行道具接触历史；未知库存或历史绝不假定为空。已删除的飞行道具仍可有最近接触时间。根作用对象计数排除 Helper 及别的根的 Explod。

## 验收边界

- 五份授权实际旧版源包共 943 个负状态控制器（-3 / -2），独立编译与普通导出逐字节一致。导出本身不算角色准入。
- 固定既有原生 Q288 测试程序在五份实际原包上比对未插桩与只读插桩轨迹，五组共 4,005 帧完全相同。其余原包仍有真实读取/副作用拒绝，不能假设全局执行闭合。
- 对实际 Krizalid 原包，补充双席站立与前向 X 命中后收招的只读插桩验证，四组共 3,204 帧原生战斗轨迹保持完全一致。346 个可证明的实际负状态前后文通过，2 个到达 PlaySnd 的上下文明确拒绝；比较每个成功 -3 和 -2 的 60 个整数槽位，发现并正确执行两个真实 `var(5): 1 -> 0` 的收招重置。48 次指令时钟序列化恢复一致，338 个仅消费一次 Random 的真实上下文，每个遍历全部 1,000 个合法首抽值；这 338,000 个独立验证仅证明输出不受首抽随机值影响，非实际原生每阶段种子一致性。另 8 个多抽上下文使用确定初始值，未穷尽多抽组合。使用原生观测作为私有验证输入及输出，不将观测结果作为正式游戏输入；未绑定实际通用宿主的共享 RNG 阶段边界。
- 既有实际双方原生历史回归：34 组 12,872 帧，44/44 选招，4,784 上下文、432 恢复与 192 错归属拒绝保持一致（既有 specialized host，非新通用产品的对局准入）。

## 复跑

私有原始包、原生二进制、编译产品、观测输出不得提交仓库。源码脚本 `fixtures.py` 生成仅供验证的产品和小型控制，`observe_negative.py` 使用 Q293 既有固定原生入口、保持原本物理输入并只读观测负状态前后。实际对照 `ActualCheck` 接收对应私有动作银行、负状态产品和观测文件：

```sh
python tools/Q295/fixtures.py "$PRIVATE/synthetic"
dotnet run --project tools/Q295/NegativeCheck -- "$PRIVATE/synthetic/negative-bank.json" "$PRIVATE/synthetic/negative.json"
dotnet run --project tools/Q295/ActualCheck -- "$PRIVATE/role.bank.json" "$PRIVATE/role.negative.json" "$PRIVATE/observed.json" --all-first-draw --until=740
```

`--all-first-draw` 是专门用于单次 RNG 消费的验证，不表示多次 RNG 消费或完整匹配已覆盖。若控制器尚未支持，产物保持 `stateExecutionLinked=false`、`battleAdmitted=false`；不改正式资源或角色表。
