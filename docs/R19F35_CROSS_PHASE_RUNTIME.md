# R19-F35：按对象声明的跨阶段执行

新增 `[NewKOF.ObjectPhases.v1]`，按源 ID 声明 Battle、RoundOutro、WinnerOutro 的执行资格。它不是某个胜利对象的专用适配器。当前开放闭合、非输入、非战斗、直接根所有、显式独立时钟的持久对象；所有后继、父槽、资源和控制器仍须通过统一门禁。没有新增战斗碰撞阶段或未证明的嵌套出生。

同一个状态机在战斗与裁决后继续运行，保留实例、创建位点、变量和状态年龄；状态切换重置本地 Time 和动画，实例槽不清零。RoundState、WinKO、WinTime 来自已提交的真实裁决。后续阶段禁止再扫描普通全局创建或根战斗输入。准入检查等待上一拍真正提交的退场；不使用固定等待帧。F33 原静默两态合同及其拒绝门禁仍完整保留。

BindToRoot 使用真实根世界位置、面向、源偏移与对象时钟的绑定时间，跨状态保留未结束绑定；0 解除、-1 保持。NumHelper 仍按本席统计，后执行对象能看见先前对象的实际销毁，根/全局在此前观察已提交集合。NumExplod 按精确创建者而非席位。ParentVarSet/Add 复用原精确父槽；跨阶段保留根银行。导入器在公布任何读区间之前，纳入所有声明阶段的已证明写入；ParentVarAdd 仍要求同条件、同执行资格的紧邻支配赋值，不能通过扩张任意区间绕过累加证明。

受控 PlaySnd 生成逐逻辑帧事件，包含实例、源状态、控制器及通道。发声后同帧释放对象不会丢事件；下一帧不会重发。表现层从逐帧 PresentationFrame 消费事件，用生成绑定和既有声音回调播放。统一资源出口校验原 SND 中的准确 PCM 样本并导出到隔离目录，缺失声音否决最终配置。其他未支持表现控制器保持拒绝。

快照 v42/format13 保存声明阶段、绑定和已提交表现事件。恢复校验计划、创建位点、实际控制器与声音身份。普通 Explod 在创建者释放或 KO 后继续独立推进，在权威 RoundEnded 清场；不会因为清理战斗 Helper 而提前冒充回合结束。没有新字段的历史路径继续原格式。

参考为固定 Ikemen GO `5dac5caf` 的 [BindToRoot](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L12161-L12204)、[绑定与朝向](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L10197-L10311)、F33 已核实的对象顺序与精确父槽规则。只在等比例、无 target bind、无相互绑定的根所有域使用；未声明更广等价。

本地验证：新增核心 **8/8**，与 F31–F34 相关矩阵 **54/54**；Python 新专项 **2/2**，含未闭合后继、无初始化父槽、无界累加、错误阶段和缺声音等反例。原创完整 CLI 配置实际双席 **2/2**、中途恢复 **58/58** 帧：KO 提交 F11、原对象进入 761 为 F12、真实效果结束后对象 F20 退场、下一拍 F21 放行胜利根。两席各父槽得到 3，合计两个原实例、两个效果、两个声音事件；结算一次，下一回合清空。精确 Godot SDK 构建成功，0 错误/警告；构建不算 Windows/Vulkan 行为验收。云端呈现与全量在最终集成记录。

```sh
python tools/R19F/runtime_acceptance.py --out "$EVIDENCE/f35"
dotnet run --project tools/R19F/RuntimeReplay -c Release -- "$EVIDENCE/f35/generated"
```

真实原包的 23 图尚未重算；该原创完整链的成绩不填入真实图覆盖。main、正式包、用户设置和名册未改。
