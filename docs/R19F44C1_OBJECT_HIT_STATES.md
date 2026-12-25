# R19-F44-C1：可选的对象本地受击状态库

C1 为限定受击能力；不代表 C2/C3 或完整 F44 验收。基于 F44-A `81b4eafa75546b11d746735a7c6f1f28edd5ba20`。原 8 RED、停止记录及旧证据原样保留，另存 `build/validation/f44-c/original/`。

显式同时声明 combat、Persistent、header 和闭合 states 的对象接入已有 `RunMachine`，不能借根状态库。必须具备本地 S/C/A 的 5000/5010/5020 和 150/152/154 六个入口，所有状态共享该实例自己的变量银行。状态号相同不表示根或另一实例的程序相同。未声明状态库的旧对象保持此前按 combat phases、HP 和有限寿命执行的合同。

真实接受根打击后，在碰撞提交处安装该接收者自己的入口，H/状态号/出生身份/变量/朝向一起进入检查点。下一动作相位执行自己的控制器及状态时钟；同一局部闭合执行器处理 ChangeState/SelfState，明确的 terminal 才销毁。只容纳本地变量、转态、终端及有限空间控制；父写入、借库、自定义攻击者状态、任意效果及未证实作用域拒绝。空间坐标只有 combat body 一份权威存储。

固定源证据要求区分受击震动与 hitpause。`GetHit` 保存接受帧、hittime、guarded、hitshaketime；body 的原停顿值仍供碰撞/姿态冻结使用，H 图在受击震动期间运行，hittime 在震动结束后才递减。hittime 可到 -1，但零或 -1 本身不产生恢复或 Target 释放。非 H 的真实对象攻击停顿仍冻结动作时钟。源码相位为 prepare → 本地状态图/运动 → update → 碰撞接受 → 受击入口；没有添加按固定帧数清空或空 H 状态。

原创图明确写出退出条件 `hittime <= 0 && time >= 10 → SelfState 81`，状态 81 自己执行变量控制器。另一个图没有退出控制器，60 帧后仍 H；致命打击保持 0 HP 的真实 H 对象，直到其自身 terminal 条件执行。根角色仍使用现有 FighterStateMachine 的硬直、防御、空中及恢复路径，没有用对象图替换它。

## 新参考证据：实际执行闭合图

`tools/R19F/reference_f44_state_graph.py` 验证与 B 相同的三个 Git blob，执行原 StateBlock.Run、StateBytecode.init/run、ChangeState/SelfState 控制器、stateChange2 及 changeStateEx 转态泵；状态库选择执行 stateChange1 的原查找片段。32 个原创闭合图、704 个观察帧：双方席位、根/Helper、地面/空中、命中/防御、有/无恢复出口。控制器确实运行并改变接收者变量，恢复出口确实改变状态，而非只记录请求。

范围限制：表达式操作数由原创主机提供，未执行原表达式 VM/编译器；StateDef 附带指令、图形、音效为空，坐标缩放及 Mugen 旧 persistence 分支未执行。不是原版 common1 状态库导入，原版整局 0。已有 76 方法/相位微测不替代这 32 图，也不重复计入图数。

## 验证

12 项首先在缺少 H 头能力处 RED。原生执行进一步发现震动/停顿区别，新双席测试在状态时钟错误冻结处 RED，再按证据修复。最终 C1 **14/14**；其中双席地面/空中×命中/零伤害防御，共 **320 帧**逐帧检查点、对象回执一致。

BattleCore 工作区全量 **4666 通过、108 失败、0 跳过**；保留 100 历史失败及原 8 RED。证据：`build/validation/f44-c/c1-red.trx`、`c1-shake-red.trx`、`c1-final.trx`、`c1-full-final.trx`、`reference-graphs.json`。完整 F44 尚未通过。未改变私有素材、正式包、玩家设置、隐藏名册或 main；不推进 F45，不恢复性能专项。

未支持：对象→对象、借用/自定义受击库、任意物理/击飞落地状态图、KeepState/HitOverride/反制等特殊接触结果；后续须分别证明并显式限定，不能自动套用普通受击入口。
