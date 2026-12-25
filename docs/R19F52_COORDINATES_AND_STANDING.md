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

## B. 只支持可证明静止的源站立 S

- 保留实际 `physics=S`。来源器仅允许原有非攻击站立入口，且仍严格要求一次 `Time=0` 明确双轴零速，禁止额外运动、空间绑定和未经证明的停顿覆盖。未声明的 `movetype` 按源引擎的 I 初始化；显式 U 不在此域内。
- 摩擦来自 DEF 唯一指定的实际 CNS `[Movement]`，无字面量才采用固定引擎默认值 0.85。有限 `[0,1]` 的精确有理数和来源仅用于静止证明，不作为普通移动的近似摩擦。核心读回校验包含零速声明、物理类型和摩擦证据；脱离站姿或拥有非零速度时，站立时钟不继续。合法推挤移动位置不等同于本体速度。待拆的普通投窗口可冻结原姿；实际投中后清除，拆投时暂停期间不补跑。含真实碰撞、普通/自动返回和取消的双席快照均有独立用例。
- 固定实现[先位移后站立摩擦](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L10081-L10143)、[非受击站立摩擦选取](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L9972-L9977)、[默认系数](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L531-L544)。`v=0` 在有限摩擦下不产生自己的位移；对非零 v，先位移再可能把下一拍速度截为零，不能用后验零速证明没有移动。
- 不把源动作提前返回、动态模式动画和源 `AnimTime`、Alive→5050、AfterImage、Turn 或会引起位移的 S 说成支持；已有的自动路由、对象与接触门禁继续生效。没有链接或实际运行整位特瑞。实机验收不与云端核心测试、资源描述校验或 Windows 静态审计混算。

```sh
PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p 'test_r19f52*.py'
dotnet test tests/BattleCore.Tests --filter 'FullyQualifiedName~R19F52'
```

云端已用实际生成的资源描述校验 DEF 与视觉宽度一致，Godot.NET.Sdk 4.7.2 C# 项目编译通过。未用 Godot 画面或 Windows 实机替代尚未完成的角色验收。
