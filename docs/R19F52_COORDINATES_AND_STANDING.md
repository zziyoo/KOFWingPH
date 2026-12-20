# F52：已验证的角色坐标与静止站立物理

## A. DEF 坐标证据

参考固定 Ikemen Go `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`：
[角色默认坐标](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L3496-L3499)、
[加载时重置](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L4142-L4149)、
[有值才覆盖](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/common.go#L1102-L1116)、
[宽度缩放](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L4247-L4252)、
[实际画面高度](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6382-L6398)。
原地址和 DEF 字节哈希不变。单写 `320` 只更新 X，保留引擎默认 Y=240；不是根据宽高比补写 DEF。统一报告 `sourceCoordinates` 区分原始字段、解析尺寸和 Y 来源。配对槽仍写两个整数，核心仍要求双方配对值相同。

严格行为门拒绝缺失、空段、残缺数字、重复 Info/Files、语言覆写（即使未单列坐标也可遮盖基础段）及未证明的 IkemenVersion 方言。中立与自有 A/H 仍要求 MUGEN 1.0 与基准 `320,240`。配对既有双轴范围不变；新增单轴写法仅准入已验证的基准，不新增其他缩放支持。这些统一角色产物的视觉宽度同样读取经证明的 [Info]，不从无关段读取。旧的独立视觉工具和只关心宽度的旧策略不改。
