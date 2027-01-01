# Q357 — 原包普通投技捕获与双方状态移交
固定源引擎的 HitDef 编译顺序：priority 后 p1stateno、p2stateno；p1sprpriority 优先，旧 sprpriority 是别名。保留表达式及实际求值顺序。普通投技 S,NT 的有限 ifelse/cond 两分支所引用的 H 状态纳入借用状态可达性，仍不执行未知状态；其他 HitDef 若带 p1stateno，普通攻击结算拒绝，不能吞掉自状态移交。
启动输入经实际源 CMD、负状态、状态选择、正状态、独立投技/投受框及 HitBy/hitflag。首轮、双方地面、无其他实际碰撞、优先级 MISS、numhits=0、无初始伤害/加气/停顿且 p1/p2 状态可核对的普通投技，生成独立捕获凭证，不伪造普通攻击或空中受击账单。双方切至各自源定义要求的待执行状态，防守方 H 状态借用攻击者银行，控制关闭，保留实际位置、朝向及动画直到下一条状态入口执行。凭证保存实际攻击/受击姿态、独立框索引及原始根游标；恢复后重新核对源激活、时钟、几何、命中资格和双方准备状态。缺失凭证或篡改碰撞被拒绝。
目前**后续帧明确停止**，尚未接通 TargetBind、TargetLifeAdd、借用动画、落地和最终恢复；也不支持攻击/投技同时争夺、带命中停顿的普通投技或计量器模式。无空中防御。
私有真实原包编译及回归：
```
PYTHONPATH=tools/MugenImporter python tools/Q357/compile.py <private-data-root>
dotnet run --project tools/Q357/Check -- <private-data-root>
SOURCE_ACTION_ENGINE=<pinned-root> PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p test_action_bank.py
```
原克隆零前+Y 两席实际投捕 810/820；草薙京前+Y 与前+B 两席动态分支捕获 810/820、830/840。真实输入第二帧捕获，六条路径无初始支付，独立保存和回滚；另有双席受控 NT HitBy 排除，验证未捕获。古利查力度原包编译 p1/p2 及 820/822 借用入口成功，但原包防守方3帧命中停顿仍未纳入捕获域。无新原生二进制逐帧对照或 Godot 实机声明。

最终捕获专项16帧、Q356 414帧、Q354 1458帧、Python 42项均通过；完整历史 BattleCore 测试未运行。
