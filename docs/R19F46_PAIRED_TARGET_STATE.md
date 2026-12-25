# R19-F46：受控跨库 TargetState（云端原创配置）

> 本文保留最初候选记录；之后的修正与验收见 [F46 独立审核修正](R19F46_AUDIT_FIXES.md)。

基线：F45 `c1b70a0e86460c6bc8dc9ad14fb069e243107ace`。仅实验分支的私有候选；不改正式角色、名册、包或主线。不是整人物导入或完整 TargetState 兼容。A/B/C 的过程与原生提取边界见 [阶段检查点](R19F46_TARGET_STATE_CHECKPOINT.md)。

## 从源文件到真实对局

1. 在两个**独立生成的原创** DEF/CNS/AIR/SFF 档案中，发送方的攻击状态先产生真实接触。通过同一统一 CLI 的 `sourceObjects.targetStateRuntime: true` 开启受控配对能力。未声明时守住旧拒绝边界，不会把对方状态当成自己的缺失局部编号。
2. 只接纳普通根攻击相位、具名的非负字面 HitID 和索引、源条件中先检查同一筛选的数量，再要求该索引确为 helper。受击方是已关闭按键控制、有实际本地受击程序的实例。两个同源 ID 的对象仍按不同出生身份区分；不以席位、源 ID 或首个对象兜底。
3. 同一个根控制器列表可立即读到目标的新 StateNo，**不会在发送方列表内执行受方状态体**。沿用该实际受体的变量、身份及世界坐标；待处理的 hitstop 不提前运行状态体，不制造新的攻击。后续真实受击可覆盖尚未初始化的请求。已在运行的借库体按证明过的接收方空碰撞 AIR 不产生攻击或受击框，调试位姿也一致。
4. 状态号相同并不说明同属一个库。夹具的发送方 8820/8821 写入 4100/4200，接收方同号体写 9100/9200。`ChangeState` 在借入库内转移；`SelfState 801` 必须回到接收方真实的 2881，不能取发送方的 1881。色图/动画身份仍由接收方保持，未用发送方图像替换。
5. 双方分开生成时，实验状态一律标为 `isolated-generated-requires-pair`。`intraArchiveRootClosed`/`intraArchiveObjectClosed` 仅统计源包内闭合。跨库最终链接、依赖闭合、核心验收、Windows 验收不能提前写入单方计数。局部资源仍须通过原本的完整引用检查才可解码，不能靠降低资源门槛生成产物。
6. 真实运行通过 `SourceObjectPlanLoader.Load(donor, receiver).ForRoster(actualRoster)`。两份 DEF 必须明确 1.0、相同 localcoord；供方受击程序须有可证明、封闭的 S/H/N 状态集及实际 SelfState 返回；收方需具备兼容变量槽、已解析的本体 AIR 编号、相同帧时序及已证明空碰撞。不同实例的 fighter 配置不得仅凭同编号重用已配对方案。快照在生效/待执行时增加格式能力位；旧快照字节与格式不变，伪造或删除新状态时拒绝。

依据：固定 Ikemen-GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的 char.go `getTarget/targetState/stateChange1/stateChange2/changeState/selfState/updateRunOrder` 及 bytecode.go `targetState.Run`、StateDef 动画归属。96 个原生方法级分派条件通过，并非 96 场原生对局。NewKOF 对局测试由独立真实 BattleSimulation 运行，不以该投影替代。

## 可复验入口

- `PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p 'test_r19f46*'`
- `dotnet test tests/BattleCore.Tests --filter FullyQualifiedName~R19F46 --logger "console;verbosity=detailed"`。先统一导入原创双方，然后模拟实际输入。同一结果需比较完整检查点字节、事件、物理接触、对象接触及取得事实。不以重跑初始状态代替中途恢复。
- 主线路两个席位各测命中、零伤防御、非零停顿；额外线路双席均测真实空挥、已等待的目标在初始化前被新的攻击打断。正常返回线路和中断线路使用不同的、同步移动 AIR 判定及 HitDef 的二击时机，未屏蔽合法接触来制造通过。
- 缺配对、坐标冲突、错误/缺失 SelfState 依赖、虚构库内状态、未证明的 AIR、丢失或错配选择门禁、换成同编号角色以及篡改快照的负例必须拒绝。

## 边界

未实现根受方、对象发送方、对象互击、广播式 TargetState、动态 ID/index/value、`redirectID/readplayerid`、不同 localcoord 缩放、任意攻击/运动体、复杂受击 AIR 或完整暂停调度。另有独立负例验证正常相位的缺目标不能触发。没有加入 TargetBind 或后续阶段。无 Windows/Vulkan、无原包复核或角色可玩结论；历史特瑞 0/23 不因本夹具而改变。

## 已核验的专项记录

- F46 核心 **25/25**；其中 4 项为 F46B 实体选择。在上述 6 条正常闭环线路逐帧检查 198 次单帧恢复，并从 20 个不同运行切点续跑至各自尾帧，合计 **468 帧**（4×75 + 2×84），与不间断对局一致。
- F46 Python **8/8**；固定参考引擎闭合方法组合 **96/96**（原生整局 0）。两个原创输入各解析/生成一个根动作、10 个局部对象状态。单方跨库最终链接为 0；核心实测的两种席位排列均成功配对。实际借用两个供方状态，返回一个接收方本地状态。这不等于这 10 个局部状态均作为借入体被实测。
- F46D 先记录“缺配对仍可建局”“同编号替身能重用计划”“单方报告写成已链接”等真实失败，再修复；暂停中能否被另一发真实命中与未受干扰的归还分别验收。未清理、改写或跳过旧失败。
