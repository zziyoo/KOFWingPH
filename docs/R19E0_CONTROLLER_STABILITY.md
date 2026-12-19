# R19-E0.1–4：源动作运行契约

基线 `fd6f6d7`。这里验证的是 BattleCore；不替代 Windows/Vulkan 行为矩阵。

- 同一席本帧先决定哪一个动作实际运行，再执行该动作的源控制器。两席读取同一份动作预览，依照源文件顺序各自执行一次；后方控制器立即可见前方写入的变量、状态类型、命中确认。速度、PosAdd 在程序求值后统一交给原有场地、推挤与接触流程。
- `FiredTicks`、`attackOwners`、音效绑定仍使用非运动控制器槽位；`MotionFiredTicks` 使用独立运动槽位。执行顺序不能由这两组槽位推断。快照结构未改变。
- 同帧从源动作取消到另一个源动作时，缺少入口速度则继承，明确的零则覆盖。进入原生动作、动作自然退出或结算中被打断时，源速度与终止请求在当帧退役，跨动作角色变量保留。终止指令之后不再执行同状态后续控制器。
- `MoveHitReset` 在源代码所在行即时清除 `movehit/moveguarded/movecontact`，但不抹去已消费的载荷组。普通攻击与反制使用同一份接触组/纪元判定：旧组在新纪元也不能再用；新组在同纪元已发生接触时也不能用；新组在重置后可以接触。
- 触发条件中的变量写入也遵守上述顺序。击停只运行明确允许的指令，不积累待补发位移。ChangeState 的出界时钟可提交变量但不会额外产生位移。
- 封装位置：`SourceControllerProgram.Advance`、`BattleSimulation.AdvanceSourceTicks`、`RetireSource`、`ContactHistory`。验证入口：`dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release --filter FullyQualifiedName~R19E0StabilityTests`。

## 证据

修复前首次 10 个新用例中 8 个如预期失败，2 个为正常对照：终止、受击打断、切招显式零、同帧混排、命中/防御重置和两类失效接触反制。最终新增 11 个用例（另有混排后 HitDef 所有者索引不变的兼容用例），R19 核心定向 90/90。例子均为仓库自有 fixture，不能据此认定真实人物的任意状态已通过 Windows 行为验收。
