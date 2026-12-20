# F51：有序的 -1 自动入口，非按键指令

在 F50 复审树 `cb5a19c` 基础上，整人物入口将无需 command 的 -1 ChangeState 与玩家 CMD 分开。新增机制仅在选定真实根中立并能证明竞争顺序的 E3 域运行，不是所有 -1 控制器的解释器，也不等于整人可用。

## 源规则与适用边界

固定 [Ikemen GO 5dac5caf 的 actionRun](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12443-L12472)：有资格时按 -2、-1、提交状态、当前状态的顺序执行。[StateBlock.Run](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L5180-L5201) 按顺序运行，控制器请求中止时退出；[ChangeState](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L5716-L5747) 处理本体字面跳转默认中止。默认控制器遇到命中暂停不执行；[changeStateEx](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6982-L7006) 的转向检查在更新 ctrl 之前。以上是源码核对，而非新的原版角色实机录像。

- 前驱必须是确实链接的源动作，显式 ctrl=0，目标是真实源中立，ChangeState 显式 ctrl=1。按真实 StateNo 比较；可再指定实际动作时钟的精确 Time。正向范围不涉及原生步行的源状态号，也不允许用其他招式/出生状态冒充。
- 运行数据的守卫由安全表达式求值器读取本席当前 -2 变量。明确来源：在每个可执行拍，须有无条件源 VarSet；后续已证明的有界更新取实时值，不从区间推回常量。支持首个 ChangeState 之前、按源码排列、无条件且无副作用的 -1 VarSet 整数槽直拷，包含多级拷贝；跳转可能跳过的写槽绝不提前运行。条件写入、对象读取、随机值、缺初始化、索引敌人、动态状态或槽的归属不明时仍拒绝。
- 对每条受理自动支路，保留它之前能从本源动作生效的已证明 CMD 取消。选中的较早 CMD 中止 -1；较早自动规则生效则不消费后来 CMD，终止原动作且不多执行旧动作末拍。新中立在本拍执行 Time=0，继承旧 AIR，而非重新启动 Move。入场拍不套原生走路/自动转向；这并不更改后续原生移动或 F50 原有交接语义。
- 全场定格及自身命中停顿不补发自动入口；冻结时不透支 -1 变量，恢复后从当前拍重新判断。不扩展可动 SuperPause 自施招式的语义。非零 movetime、同前驱存在未证明的当前状态自动后继，或 CMD 与源自动路由归属无法分开的数据不发布角色。
- 容量上限为 64 个自动入口／席、16 个前缀拷贝、每入口最多 16 个槽比较，并计入已有全局控制器预算。启用时对象快照指纹包含此域；哪怕已在招式中、不携带中立快照，也不能用顺序不同的计划继续。旧域不引入额外快照数据或指纹差异。

## 原创可复现证据

运行 `PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p 'test_r19f51*'` 和 `dotnet test tests/BattleCore.Tests --filter FullyQualifiedName~R19F51`。夹具封装实际 DEF/CNS/SFF/AIR，走标准整人 CLI；运行数据未经手改。

- 原先整入口拒绝正例；只加入导入后，核心两席的 6 案均未能加载自动配置；补齐后通过。与真实源码顺序对照又发现交叉站位会提早一拍转向，两席先失败再修复。
- 正例有两个可执行源动作、一份真实源中立、一条非按键自动入口；前缀变体含两条实际写槽。验证无按键、同时 CMD 的前后两种源码位置、当拍写槽、两席独立、冻结恢复不补发、切边保持、逐帧保存恢复与跨计划拒绝。F51 核心 15/15，含 F50 的直接回归 38/38；F51 的 3 个导入测试包含多组拒绝情形。
- `automaticRootCoverage` 分开列出被发现的控制器、可生成规则、可证明写入位置、闭合与最终链接；不能将静态成功计作核心／Windows 实测。没有在此阶段发布任何角色资源、正式包或名单。
- 同源真实特瑞：F50 已知为根 228、对象 30、局部对象 1、完整对象图 0/23。本阶段云端原创验收不改变这项基线。需以获授权的同包同策略另行审计：两个未绑定真实步态、不同 ctrl 设置的入口及索引敌人、长期槽的写链不是本夹具；没有凭空给这些输入常量或 StateNo，也没有跳过 AI。
