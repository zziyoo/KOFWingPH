# Q314 — 通用来源首次命中/防御支付回执与受击时钟接续
五个原包重新编译：保留579个正状态及所有CMD/正负指令语义。在动作银行 profile 中生成摘要绑定的原生普通/超杀命中加气常量（固定 `data/common.const` SHA256 bc05f649e5403c28754ad06880c2cae18ba7354063e02f3d1e2b1234c48b5081，角色 CNS 的明确覆盖优先）。缺失或不可信常量不猜值；显式 getpower/givepower 仍可计算。五个原包各只有动作银行的 contactPower 字段及对应统一清单的摘要变化。
`SourceImportedRoundProgram.StepCombat` 从 Q313 两真实来源根的候选接触生成第一击的原生判定与回执：受击方姿态、HitDef hitflag、原生 HitBy/NotHitBy 槽、实际 Guard 姿态及 guardflag、攻防倍率、伤害、加气、有限体力/气槽、地面 HitShakeTime、HitTime、SlideTime、CtrlTime、X/Y 速度和加速度、Fall / AnimType、Mugen 版本攻击停顿。普通受击给出自有状态入口 5000/5010/5070，防御给出自有状态150/152；明确的 p2stateno 转移保留攻击方或受击方的状态库归属与受击者当前动画库，不把防御也转移。已证明的 HitBy/hitflag miss 可继续原子提交非接触帧；相互攻击优先级、未接入的硬编码守势入口、墙/投/绑定、KO 等保守停止。实际命中/防御生成**待支付回执**，未接通的受击主体仍停止，不能用回执冒充正式伤害或已提交整帧。
新增 `SourceImportedBorrowedReceiverPhase` 把真实接触回执连接到既有摘要认证的通用借身来源解释器及常用受击者起身库。确认独立银行、原包归属、原始状态230→借身231，受击者仍使用自有动画进入；以攻击动作相对时钟而非对局绝对帧号核对来源（六帧中立延迟后实际世界帧14、动作时钟8验证通过）；首先保存待支付体力与双方气槽，下一次经过验证的受击者 update 才支付，接续81个受击者独立步进至自有站立。故意污染支付快照拒绝，每步序列化恢复一致。这个有原生实际见证的消费者目前仅接通精确 Zero/Kriz 借身路线；没有同时执行攻击者后续指令、全局/Helper/特效、追加接触或完整双人战斗。普通命中和防御的通用受击主体尚未接入。
## 复跑
```
dotnet run --project tools/Q314/Check -- "$PRIVATE/products-q314" matrix left
dotnet run --project tools/Q314/Check -- "$PRIVATE/products-q314" matrix right
python tools/Q314/fixtures.py "$PRIVATE/fixture-314-release" "$PINNED_ENGINE"
dotnet run --project tools/Q314/Check -- "$PRIVATE/products-q314" fixture "$PRIVATE/fixture-314-release/products"
dotnet run --project tools/Q314/Check -- "$PRIVATE/products-q314" nativeguard "$PRIVATE/fixture-314-release/products"
dotnet run --project tools/Q314/Check -- "$PRIVATE/products-q314" receiver "$PRIVATE/borrow.json" "$PRIVATE/receiver.json" "$PRIVATE/body.json"
dotnet run --project tools/Q314/Check -- "$PRIVATE/products-q314" delayed "$PRIVATE/borrow.json" "$PRIVATE/receiver.json" "$PRIVATE/body.json"
python tools/Q314/native_receipt.py "$PRIVATE/NewKOF-Q271A-private-resume.zip" "$PRIVATE/end-receiver.log" "$PRIVATE/end-nativeguard.log"
```
原始 Zero/Kriz 68距离双方换位：命中118伤害、125/20加气、停顿10/震动11、受击61；与原生 observer/plain 四条轨迹逐一匹配，包括次帧支付、324个独立恢复步进与自有站立回归（两座位各81步、两个构建）。防御用同一真实来源 Zero HitDef + 自编守势姿态，四条原生高防见证数值一致：零磨血、125/20加气、停顿10/震动9、受击17、自有150；**不是**原生 Kriz 的完整硬编码守势进入。自编源测试正常命中、站/蹲防御、hitflag与HitBy免疫、多方攻击拒绝、无 p2stateno 的 p2getp1state 借用常用受击状态及重放；相同动作银行的双方仍分别记录状态所有者座位和动画所有者座位。五原包25组合双向各7种输入共350组，3454个无接触连续提交帧、70组完整24帧、280个真实来源普通命中待支付回执，0项不明来源拒绝。本矩阵接收者输入中立，不宣称真实防守已运行。古利查力度X的原生默认加气21/18，伤害30；卢卡尔基础防御200下同击15伤害。Q301–Q312 12组专项回归、Q313借身接触与墙边回滚检查、Core SourceActionBankTests 6项、Python56项通过。
下一步：接通通用原生受击主体及真实守势选择。原包 own CNS 150/151、5000 等受击状态仍因 H/L（MoveType/StateType）、HitShakeOver/HitFall/GetHitVar、HitVelSet、部分 SysVar/DefenceMulSet 等拒绝；两个缺少原包 common1 的角色需要 pinned ZSS fallback。使原始逐帧 GHV 和真实源状态由回执驱动，与正在运行的攻击方、对象、命中停顿、后续物理一起提交，才能推进真正可玩的混合对战。
